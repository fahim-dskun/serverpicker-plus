import { DurableObject } from "cloudflare:workers";

type Member = {
    id: string;
    token: string;
    order: number;
    expires: number;
    displayName?: string;
    syncPaused: boolean;
    report?: { via?: string; round: number; at: number; pings: Record<string, number | null> };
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
    clusters?: string[];
    round?: number;
    lastRequest?: number;
};

const alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
const validId = (id: unknown) => typeof id === "string" && /^[a-z][a-z0-9_-]{0,47}$/.test(id);
const validCluster = (id: unknown) => validId(id) && (id as string).length <= 12 && id !== "constructor";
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
        delete member.report;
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
                !msg.displayName.trim() || msg.displayName.trim().length > 32 || /[\x00-\x1f\x7f]/.test(msg.displayName) ||
                typeof msg.appVersion !== "string" || msg.appVersion.length > 64)
                return this.drop(ws, true);
            member.displayName = msg.displayName.trim();
            this.send(ws, { type: "joined", id: member.id, hostToken: member.token, code: room.code });
            this.roster();
            if (room.state) {
                this.send(ws, room.state);
                this.send(ws, this.snapshot());
                this.refresh();
                this.save();
            }
        } else if (msg.type === "leave") {
            return this.drop(ws, true);
        } else if (msg.type === "ping") {
            this.send(ws, { type: "pong" });
        } else if (msg.type === "pause_status" && typeof msg.syncPaused === "boolean" && room.hostId !== member.id) {
            member.syncPaused = msg.syncPaused;
            this.roster();
        } else if (msg.type === "refresh_pings") {
            if (!room.state || Object.keys(msg).length !== 1) return error("Invalid refresh");
            if (room.lastRequest !== undefined && Date.now() - room.lastRequest < 7000)
                return error("Wait a few seconds before refreshing pings again.");
            room.lastRequest = Date.now();
            this.refresh();
            this.save();
        } else if (msg.type === "ping_update") {
            if (!room.state || msg.gameId !== room.state.gameId ||
                (msg.round !== undefined && msg.round !== room.round) ||
                !msg.pings || typeof msg.pings !== "object" || Array.isArray(msg.pings) ||
                data.length > 4096 || Object.keys(msg.pings).length > 96)
                return error("Invalid ping report");
            if (member.report && member.report.round === room.round && Date.now() - member.report.at < 1000)
                return error("Too many reports");
            const pings: Record<string, number | null> = Object.create(null);
            for (const [id, ms] of Object.entries(msg.pings)) {
                if (!validCluster(id) || (room.clusters && !room.clusters.includes(id))) continue;
                if (ms === null || (typeof ms === "number" && Number.isInteger(ms) && ms >= 0 && ms <= 5000))
                    pings[id] = ms;
            }
            // Keep each hibernation attachment under 2 KiB, including the member and token.
            if (JSON.stringify(pings).length > 1400) return error("Ping report too large");
            // At most 96 extra bytes in the hibernation attachment. Never trust a
            // client to supply another member's route or arbitrary display text.
            const ids = new Set(Array.isArray(msg.routed) ? msg.routed.slice(0, 96) : []);
            const via = Object.keys(pings).map(id => ids.has(id) && pings[id] != null ? "1" : "0").join("");
            member.report = { round: room.round ?? 0, at: Date.now(), pings, via };
            this.broadcast(this.snapshot());
        } else if (room.hostId !== member.id) {
            return error("Only the host can do that");
        } else if (msg.type === "kick" || msg.type === "kick_all") {
            const all = msg.type === "kick_all";
            if (Object.keys(msg).length !== (all ? 1 : 2) ||
                (!all && (typeof msg.targetMemberId !== "string" || msg.targetMemberId === room.hostId)))
                return error("Invalid kick target");
            const targets = [...this.peers].filter(([, m]) =>
                m.displayName && m.id !== room.hostId && (all || m.id === msg.targetMemberId));
            if (!targets.length) return error("Member has left");
            for (const [peer] of targets) {
                this.peers.delete(peer);
                peer.serializeAttachment(null);
                if (peer.readyState < 2) peer.close(4003, "Kicked by host");
            }
            this.roster();
            this.broadcast(this.snapshot());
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
                Object.keys(msg).length !== (msg.clusterIds === undefined ? 4 : 5) ||
                (msg.clusterIds !== undefined && (!Array.isArray(msg.clusterIds) ||
                    msg.clusterIds.length > 96 || !msg.clusterIds.every(validCluster))))
                return error("Invalid selection");
            // Keep the optional host catalog out of state_update frames for older clients.
            const changed = room.state?.gameId !== msg.gameId;
            if (changed || msg.clusterIds) room.clusters = msg.clusterIds;
            room.state = {
                type: "state_update", revision: (room.state?.revision ?? 0) + 1,
                gameId: msg.gameId, blockedClusterIds: ids
            };
            this.broadcast(room.state);
            if (changed) this.refresh();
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

    private snapshot() {
        const room = this.room!;
        const round = room.round ?? 0;
        const pings = Object.fromEntries([...this.peers.values()]
            .filter(m => m.displayName && m.report?.round === round)
            .map(m => [m.id, m.report!.pings]));
        const routed: Record<string, string[]> = Object.create(null);
        for (const m of this.peers.values()) {
            if (pings[m.id] && m.report?.via?.includes("1"))
                routed[m.id] = Object.keys(pings[m.id]).filter((_, i) => m.report!.via![i] === "1");
        }
        return { type: "party_pings_update", gameId: room.state?.gameId, round, pings,
            ...(Object.keys(routed).length ? { routed } : {}) };
    }

    private refresh() {
        const room = this.room!;
        room.round = (room.round ?? 0) + 1;
        this.broadcast({ type: "refresh_pings", gameId: room.state!.gameId, round: room.round });
        this.broadcast(this.snapshot());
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
        delete m.report;
        ws.serializeAttachment(null);
        if (ws.readyState < 2) ws.close(1000, "Left party");
        if (m.id === this.room.hostId && this.peers.size) {
            this.room.grace = { ...m, expires: Date.now() + (explicit ? 0 : 15_000) };
        }
        this.expire();
        if (this.room) {
            this.roster();
            this.broadcast(this.snapshot());
        }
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
