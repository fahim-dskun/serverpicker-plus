import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import { test } from "node:test";

// Use Node's native TypeScript loader and replace only the Workers runtime.
const hooks = registerHooks({
    resolve(specifier, context, next) {
        if (specifier === "cloudflare:workers") return {
            shortCircuit: true,
            url: "data:text/javascript,export class DurableObject { constructor(ctx) { this.ctx = ctx; } }"
        };
        return next(specifier, context);
    }
});
const { PartyRoom, default: router } = await import("./worker.ts");
hooks.deregister();

function fixture(t) {
    let now = 0, writes = 0;
    const storage = { kv: new class extends Map { put(k, v) { writes++; this.set(k, structuredClone(v)); } }(), setAlarm() {}, deleteAlarm() {} };
    const sockets = [];
    class Socket {
        readyState = 1;
        messages = [];
        send(msg) { this.messages.push(JSON.parse(msg)); }
        last(type) { return this.messages.findLast(m => m.type === type); }
        close(...args) { this.closed = args; this.readyState = 3; }
        serializeAttachment(value) { this.value = structuredClone(value); }
        deserializeAttachment() { return structuredClone(this.value); }
    }
    t.mock.method(Date, "now", () => now);
    const { Response, WebSocketPair } = globalThis;
    t.after(() => {
        globalThis.Response = Response;
        if (WebSocketPair) globalThis.WebSocketPair = WebSocketPair;
        else delete globalThis.WebSocketPair;
    });
    globalThis.WebSocketPair = class {
        constructor() { this[0] = {}; this[1] = new Socket(); sockets.push(this[1]); }
    };
    globalThis.Response = class {
        constructor(_, init) { Object.assign(this, init); }
        static json(body, init) { return { ...body, ...init }; }
    };
    let room;
    let code;
    const wake = () => room = new PartyRoom({ storage, acceptWebSocket() {}, getWebSockets: () => sockets.filter(s => s.readyState === 1) });
    wake();
    const send = (socket, msg) => room.webSocketMessage(socket, JSON.stringify(msg));
    async function join(name, token) {
        const headers = { Upgrade: "websocket", Authorization: "Bearer " + token };
        const result = await router.fetch(new Request("https://test/" + (code ?? "create"), { headers }), {
            ROOMS: { getByName: key => {
                code = key;
                return { fetch: (url, init) => room.fetch(new Request(url, init)) };
            } }
        });
        if (result.status !== 101) return result;
        const ws = sockets.at(-1);
        send(ws, { type: "join", displayName: name, appVersion: "1" });
        return ws;
    }
    return { join, send, wake, writes: () => writes, disconnect: ws => { ws.close(); room.webSocketClose(ws); },
        tick: ms => { now += ms; room.alarm(); } };
}

const state = { type: "state_update", revision: 1, gameId: "cs2", blockedClusterIds: ["sea"] };
const host = ws => ws.last("roster_update").members.find(m => m.isHost)?.displayName;

test("reserve slots at upgrade and reject member 13", async t => {
    const { join } = fixture(t);
    const first = await join("first");
    assert.match(first.last("joined").code, /^[A-HJKMNP-Z2-9]{6}$/);
    for (let n = 1; n < 12; n++) await join(String(n));
    assert.equal(first.last("roster_update").members.length, 12);
    assert.equal((await join("extra")).status, 409);
});

test("only the host can publish, including after hibernation and transfer", async t => {
    const { join, send, wake } = fixture(t);
    const a = await join("A"), b = await join("B");
    send(b, state);
    assert.match(b.last("error").message, /host/);
    send(a, { ...state, blockedClusterIds: ["1.2.3.4"] });
    assert.equal(b.last("state_update"), undefined);
    send(a, state);
    wake();
    const c = await join("C");
    assert.deepEqual(c.last("state_update"), state);
    send(a, { type: "transfer_host", targetMemberId: b.last("joined").id });
    assert.equal(host(c), "B");
    send(a, state);
    assert.match(a.last("error").message, /host/);
    send(b, { ...state, blockedClusterIds: [] });
    assert.equal(c.last("state_update").revision, 2);
    send(b, { type: "leave" });
    assert.equal(host(c), "A");
});

test("resume with a private token or promote the oldest peer after 15 seconds", async t => {
    const { join, send, disconnect, tick, wake } = fixture(t);
    const a = await join("A"), b = await join("B");
    const token = a.last("joined").hostToken;
    assert.ok(!JSON.stringify(b.messages).includes(token));
    disconnect(a);
    tick(14000);
    assert.equal(host(b), undefined);
    const back = await join("A", token);
    assert.equal(host(b), "A");
    disconnect(back);
    wake();
    await join("C");
    tick(15000);
    assert.equal(host(b), "B");
    send(b, { type: "pause_status", syncPaused: true });
    tick(91000);
    assert.equal((await join("late")).status, 404);
});

test("display names must contain visible text and are trimmed", async t => {
    const { join } = fixture(t);
    const a = await join("  Host  ");
    assert.equal(host(a), "Host");
    for (const name of ["", "    ", "\t", "a\nb", "x".repeat(33), null]) {
        const bad = await join(name);
        assert.equal(bad.readyState, 3);
        assert.equal(bad.last("joined"), undefined);
    }
    assert.equal(a.last("roster_update").members.length, 1);
});

const report = { type: "ping_update", gameId: "cs2", pings: { sea: 90, tyo: null } };
test("route labels are optional and scoped to valid samples across hibernation", async t => {
    const { join, send, wake } = fixture(t);
    const a = await join("A"), b = await join("B");
    send(a, state);
    send(a, { ...report, routed: ["sea", "sea", "tyo", "bogus"] });
    wake();
    send(b, report);
    const msg = b.last("party_pings_update");
    assert.deepEqual(msg.routed, { [a.last("joined").id]: ["sea"] });
    assert.deepEqual(msg.pings[b.last("joined").id], report.pings);
});

test("host-only kicks remove reports and sockets, including after transfer", async t => {
    const { join, send, wake } = fixture(t);
    const a = await join("A"), b = await join("B"), c = await join("C");
    send(a, state);
    const aid = a.last("joined").id;
    const bid = b.last("joined").id;
    for (const ws of [a, b, c]) send(ws, report);
    for (const msg of [{ type: "kick", targetMemberId: aid }, { type: "kick_all" }]) {
        send(b, msg);
        assert.match(b.last("error").message, /host/);
    }
    for (const msg of [{ type: "kick", targetMemberId: aid }, { type: "kick_all", targetMemberId: bid }, { type: "kick" }]) {
        send(a, msg);
        assert.match(a.last("error").message, /Invalid/);
    }
    send(a, { type: "transfer_host", targetMemberId: bid });
    send(a, { type: "kick_all" });
    assert.match(a.last("error").message, /host/);
    wake();
    send(b, { type: "kick", targetMemberId: aid });
    assert.deepEqual(a.closed, [4003, "Kicked by host"]);
    assert.equal(a.value, null);
    assert.equal(c.last("roster_update").members.length, 2);
    assert.equal(c.last("party_pings_update").pings[aid], undefined);
    send(b, { type: "kick_all" });
    assert.deepEqual(c.closed, [4003, "Kicked by host"]);
    assert.equal(host(b), "B");
    assert.equal(b.last("roster_update").members.length, 1);
    assert.deepEqual(Object.keys(b.last("party_pings_update").pings), [bid]);
});

test("bounded reports survive hibernation without room writes and expire on leave", async t => {
    const { join, send, wake, writes, tick } = fixture(t);
    const a = await join("A"), b = await join("B");
    send(a, { ...state, clusterIds: ["sea", "tyo", "fra", "lax", "ams", "ord"] });
    const id = b.last("joined").id;
    const before = writes();
    send(b, { ...report, pings: { ...report.pings, junk: 1, "0.0": 1, fra: -1, lax: 1.3, ams: 5001, ord: "90" } });
    assert.deepEqual(a.last("party_pings_update").pings, { [id]: report.pings });
    assert.equal(writes(), before);
    wake();
    send(b, { ...report, gameId: "deadlock" });
    assert.match(b.last("error").message, /Invalid/);
    send(b, { ...report, pings: Object.fromEntries(Array.from({ length: 97 }, (_, i) => ["s" + i, i])) });
    assert.match(b.last("error").message, /Invalid/);
    const c = await join("C");
    assert.deepEqual(c.messages.find(m => m.type === "party_pings_update").pings[id], report.pings);
    assert.equal(c.last("refresh_pings").round, a.last("refresh_pings").round);
    send(b, report);
    send(b, { type: "leave" });
    assert.deepEqual(a.last("party_pings_update").pings, {});
    tick(91000);
    assert.equal((await join("late")).status, 404);
});

test("join and game changes refresh everyone, manual refresh has a room cooldown", async t => {
    const { join, send, wake, tick } = fixture(t);
    const a = await join("A");
    send(a, state);
    const b = await join("B");
    const current = b.last("refresh_pings").round;
    assert.equal(current, 2);
    send(a, state);
    assert.equal(a.last("refresh_pings").round, current);
    send(b, { type: "refresh_pings" });
    assert.equal(a.last("refresh_pings").round, current + 1);
    wake();
    send(a, { type: "refresh_pings" });
    assert.match(a.last("error").message, /Wait/);
    send(b, { ...report, round: current });
    assert.match(b.last("error").message, /Invalid/);
    tick(7000);
    send(a, { type: "refresh_pings" });
    assert.equal(b.last("refresh_pings").round, current + 2);
    send(b, report);
    send(a, { ...state, gameId: "deadlock" });
    assert.equal(b.last("refresh_pings").gameId, "deadlock");
    assert.deepEqual(b.last("party_pings_update").pings, {});
});
