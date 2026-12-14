import { DurableObject } from "cloudflare:workers";

type Member = {
    id: string;
    token: string;
    order: number;
    expires: number;
    displayName?: string;
    syncPaused: boolean;
};

type Selection = {
    type: "state_update";
    revision: number;
    gameId: string;
    blockedClusterIds: string[];
};

type Room = {
    code: string;
    sequence: number;
    hostId: string;
    grace?: Member;
    state?: Selection;
};

const alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
const validId = (id: unknown) => typeof id === "string" && /^[a-z][a-z0-9_-]{0,47}$/.test(id);
const reject = (status: number, error: string) => Response.json({ error }, { status });

export default {
    fetch(request: Request, env: { ROOMS: DurableObjectNamespace<PartyRoom> }) {
        if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket")
            return reject(426, "WebSocket required");
        const path = new URL(request.url).pathname;
        const create = path === "/create";
        const code = create
            ? Array.from(crypto.getRandomValues(new Uint32Array(6)), n => alphabet[n % alphabet.length]).join("")
            : path.slice(1);
        if (code.length !== 6 || [...code].some(c => !alphabet.includes(c)))
            return reject(400, "Invalid party code");

        return env.ROOMS.getByName(code).fetch("https://room/" + code + (create ? "/create" : ""), {
            headers: { Upgrade: "websocket", Authorization: request.headers.get("Authorization") ?? "" }
        });
    }
};

export class PartyRoom extends DurableObject {
    private room = this.ctx.storage.kv.get<Room>("room");
    private peers = new Map<WebSocket, Member>();

    constructor(ctx: DurableObjectState, env: unknown) {
        super(ctx, env);
        for (const ws of ctx.getWebSockets()) {
            const member = ws.deserializeAttachment();
            if (member) this.peers.set(ws, member);
        }
    }

    async fetch(request: Request) {
        const [, code, create] = new URL(request.url).pathname.split("/");
        this.expire();
        if (create && this.room) return reject(409, "Code in use. Try again.");
        if (!create && !this.room) return reject(404, "Party has ended");
        const grace = this.room?.grace;
        const resume = grace && request.headers.get("Authorization") === "Bearer " + grace.token;
        if (this.peers.size + (grace && !resume ? 1 : 0) >= 12)
            return reject(409, "Party full (12/12)");

        const [client, ws] = Object.values(new WebSocketPair());
        const id = crypto.randomUUID();
        this.room ??= { code, hostId: id, sequence: 0 };
        const member: Member = resume ? grace : {
            id, order: ++this.room.sequence, token: crypto.randomUUID(), syncPaused: false, expires: 0
        };
        if (resume) delete this.room.grace;
        delete member.displayName;
        member.expires = Date.now() + 10_000;
        this.ctx.acceptWebSocket(ws);
        this.peers.set(ws, member);
        ws.serializeAttachment(member);
        this.save();
        return new Response(null, { status: 101, webSocket: client });
    }

    webSocketMessage(ws: WebSocket, data: string | ArrayBuffer) {
        const member = this.peers.get(ws);
        const room = this.room;
        if (!member || !room) return;
        const error = (message: string) => this.send(ws, { type: "error", message });
        if (typeof data !== "string" || data.length > 16384) return this.drop(ws, true);
        let msg;
        try { msg = JSON.parse(data); } catch { return error("Invalid JSON"); }
        if (!msg || typeof msg.type !== "string") return error("Invalid message");
        if (!member.displayName) {
            if (msg.type !== "join" || typeof msg.displayName !== "string" ||
                !msg.displayName.trim() || msg.displayName.length > 32 || /[\x00-\x1f\x7f]/.test(msg.displayName) ||
                typeof msg.appVersion !== "string" || msg.appVersion.length > 64)
                return this.drop(ws, true);
            member.displayName = msg.displayName.trim();
            this.send(ws, { type: "joined", id: member.id, hostToken: member.token, code: room.code });
            this.roster();
            if (room.state) this.send(ws, room.state);
        } else if (msg.type === "leave") {
            return this.drop(ws, true);
        } else if (msg.type === "ping") {
            this.send(ws, { type: "pong" });
        } else if (msg.type === "pause_status" && typeof msg.syncPaused === "boolean" && room.hostId !== member.id) {
            member.syncPaused = msg.syncPaused;
            this.roster();
        } else if (room.hostId !== member.id) {
            return error("Only the host can do that");
        } else if (msg.type === "transfer_host") {
            const next = [...this.peers.values()].find(m => m.displayName && m.id === msg.targetMemberId);
            if (!next) return error("Member has left");
            this.promote(next);
            this.save();
        } else if (msg.type === "state_update") {
            const ids = msg.blockedClusterIds;
            if (!validId(msg.gameId) || !Array.isArray(ids) || ids.length > 256 ||
                !ids.every(validId) || new Set(ids).size !== ids.length ||
                !Number.isSafeInteger(msg.revision) || msg.revision < 1 ||
                Object.keys(msg).length !== 4) return error("Invalid selection");
            room.state = {
                type: "state_update", revision: (room.state?.revision ?? 0) + 1,
                gameId: msg.gameId, blockedClusterIds: ids
            };
            this.broadcast(room.state);
            this.save();
        } else return error("Unsupported message");
        member.expires = Date.now() + 90_000;
        ws.serializeAttachment(member);
    }

    private send(ws: WebSocket, value: object) {
        if (ws.readyState === 1) ws.send(JSON.stringify(value));
    }

    private broadcast(value: object) {
        for (const [ws, m] of this.peers) if (m.displayName) this.send(ws, value);
    }

    private roster() {
        const hostId = this.room!.hostId;
        const members = [...this.peers.values()].filter(m => m.displayName)
            .sort((a, b) => a.order - b.order)
            .map(({ id, displayName, syncPaused }) => ({ id, displayName, isHost: id === hostId, syncPaused }));
        this.broadcast({ type: "roster_update", hostId, members });
    }

    private promote(next: Member) {
        this.room!.hostId = next.id;
        delete this.room!.grace;
        next.syncPaused = false;
        for (const [ws, m] of this.peers) if (m === next) ws.serializeAttachment(m);
        this.roster();
    }

    private drop(ws: WebSocket, explicit: boolean) {
        const m = this.peers.get(ws);
        if (!m || !this.room) return;
        this.peers.delete(ws);
        ws.serializeAttachment(null);
        if (ws.readyState < 2) ws.close(1000, "Left party");
        if (m.id === this.room.hostId && this.peers.size) {
            this.room.grace = { ...m, expires: Date.now() + (explicit ? 0 : 15_000) };
        }
        this.expire();
        if (this.room) this.roster();
    }

    private expire() {
        if (!this.room) return;
        if (!this.peers.size) {
            this.room = undefined;
            this.ctx.storage.kv.delete("room");
            void this.ctx.storage.deleteAlarm();
            return;
        }
        if (this.room.grace && this.room.grace.expires <= Date.now()) {
            const next = [...this.peers.values()].sort((a, b) => a.order - b.order)[0];
            this.promote(next);
        }
        this.save();
    }

    private save() {
        if (!this.room) return;
        this.ctx.storage.kv.put("room", this.room);
        const deadline = Math.min(this.room.grace?.expires ?? Infinity, ...[...this.peers.values()].map(m => m.expires));
        void this.ctx.storage.setAlarm(deadline);
    }

    alarm() {
        for (const [ws, m] of this.peers) if (m.expires <= Date.now()) this.drop(ws, true);
        this.expire();
    }

    webSocketClose(ws: WebSocket) { this.drop(ws, false); }
    webSocketError(ws: WebSocket) { this.drop(ws, false); }
}
