import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { stripTypeScriptTypes } from "node:module";
import { test } from "node:test";
import { runInNewContext } from "node:vm";

function fixture() {
    let now = 0;
    const storage = { kv: new class extends Map { put(k, v) { this.set(k, structuredClone(v)); } }(), setAlarm() {}, deleteAlarm() {} };
    const sockets = [];
    class Socket {
        readyState = 1;
        messages = [];
        send(msg) { this.messages.push(JSON.parse(msg)); }
        last(type) { return this.messages.findLast(m => m.type === type); }
        close() { this.readyState = 3; }
        serializeAttachment(value) { this.value = structuredClone(value); }
        deserializeAttachment() { return structuredClone(this.value); }
    }
    const source = stripTypeScriptTypes(readFileSync(new URL("worker.ts", import.meta.url), "utf8"))
        .replace(/^import .*$/m, "").replace("export default", "const router =").replace("export class", "class");
    const { PartyRoom, router } = runInNewContext(source + "\n;({PartyRoom,router})", {
        DurableObject: class { constructor(ctx) { this.ctx = ctx; } },
        Date: { now: () => now }, crypto, URL,
        WebSocketPair: class { constructor() { this[0] = {}; this[1] = new Socket(); sockets.push(this[1]); } },
        Response: class {
            constructor(_, init) { Object.assign(this, init); }
            static json(body, init) { return { ...body, ...init }; }
        }
    });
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
    return { join, send, wake, disconnect: ws => { ws.close(); room.webSocketClose(ws); },
        tick: ms => { now += ms; room.alarm(); } };
}

const state = { type: "state_update", revision: 1, gameId: "cs2", blockedClusterIds: ["sea"] };
const host = ws => ws.last("roster_update").members.find(m => m.isHost)?.displayName;

test("reserve slots at upgrade and reject member 13", async () => {
    const { join } = fixture();
    const first = await join("first");
    assert.match(first.last("joined").code, /^[A-HJKMNP-Z2-9]{6}$/);
    for (let n = 1; n < 12; n++) await join(String(n));
    assert.equal(first.last("roster_update").members.length, 12);
    assert.equal((await join("extra")).status, 409);
});

test("only the host can publish, including after hibernation and transfer", async () => {
    const { join, send, wake } = fixture();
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

test("resume with a private token or promote the oldest peer after 15 seconds", async () => {
    const { join, send, disconnect, tick, wake } = fixture();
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
