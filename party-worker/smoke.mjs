import assert from "node:assert/strict";

const base = process.argv[2] ?? "ws://127.0.0.1:8787";
const timeout = setTimeout(() => { throw Error("Party handshake timed out"); }, 20000);
const sockets = [];
async function join(path) {
    const ws = new WebSocket(base + "/" + path);
    sockets.push(ws);
    const queue = [];
    const waiters = new Map();
    ws.onmessage = ({ data }) => {
        const msg = JSON.parse(data);
        if (waiters.has(msg.type)) {
            waiters.get(msg.type)(msg);
            waiters.delete(msg.type);
        } else queue.push(msg);
    };
    ws.next = type => new Promise(resolve => {
        const i = queue.findIndex(m => m.type === type);
        if (i >= 0) resolve(queue.splice(i, 1)[0]);
        else waiters.set(type, resolve);
    });
    await new Promise((resolve, reject) => {
        ws.onopen = resolve;
        ws.onerror = () => reject(Error("WebSocket upgrade failed"));
    });
    ws.publish = value => ws.send(JSON.stringify(value));
    ws.publish({ type: "join", displayName: "Smoke " + sockets.length, appVersion: "test" });
    ws.member = await ws.next("joined");
    return ws;
}

try {
    const host = await join("create");
    const selection = { type: "state_update", gameId: "cs2", blockedClusterIds: ["sea"], revision: 1 };
    host.publish({ ...selection, clusterIds: ["sea", "tyo"] });
    assert.deepEqual(await host.next("state_update"), selection);
    const peer = await join(host.member.code);
    assert.deepEqual(await peer.next("state_update"), selection);
    peer.publish(selection);
    assert.match((await peer.next("error")).message, /host/);
    await peer.next("roster_update");
    await peer.next("refresh_pings");
    peer.publish({ type: "ping_update", gameId: "cs2", pings: { sea: 89, tyo: null, unknown: 13 }, routed: ["sea", "tyo", "unknown"] });
    async function expectReport(ws, id) {
        while (true) {
            const frame = await ws.next("party_pings_update");
            if (frame.pings[id]) { assert.deepEqual(frame.routed[id], ["sea"]); return frame.pings[id]; }
        }
    }
    assert.deepEqual(await expectReport(host, peer.member.id), { sea: 89, tyo: null });
    peer.publish({ type: "refresh_pings" });
    await peer.next("refresh_pings");
    peer.publish({ type: "refresh_pings" });
    assert.match((await peer.next("error")).message, /Wait/);
    peer.publish({ type: "kick_all" });
    assert.match((await peer.next("error")).message, /host/);
    host.publish({ type: "transfer_host", targetMemberId: peer.member.id });
    assert.equal((await peer.next("roster_update")).hostId, peer.member.id);
    const kicked = ws => new Promise(resolve => { ws.onclose = ev => resolve([ev.code, ev.reason]); });
    const hostClose = kicked(host);
    peer.publish({ type: "kick", targetMemberId: host.member.id });
    assert.deepEqual(await hostClose, [4003, "Kicked by host"]);
    const extra = await join(peer.member.code);
    const extraClose = kicked(extra);
    peer.publish({ type: "kick_all" });
    assert.deepEqual(await extraClose, [4003, "Kicked by host"]);
    console.log("Party sync, ping reports, cooldown, host transfer, kick and kick all passed");
} finally {
    clearTimeout(timeout);
    for (const ws of sockets) ws.close();
}
