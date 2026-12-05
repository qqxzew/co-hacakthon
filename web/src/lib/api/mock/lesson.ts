/**
 * Replays contracts/fixtures/mock-lesson.json as a live lesson.
 *
 * - Virtual time V = ms since lesson start. Events fire when V ≥ atMs.
 * - Gates hold the lesson where a human acts: the host's StartVideo / StartQuiz, or (player-only tab)
 *   the end of onboarding. Host commands (SkipRound, RevealNow, …) jump V forward; skipped events are
 *   dispatched immediately, so the stores end in the same state a real resync would produce.
 * - Pause freezes V; resume re-sends current state with shifted deadlines (contract resync rule).
 * - A host tab and a player tab in the same browser share one clock over BroadcastChannel, so a
 *   projector tab and a phone tab play the same lesson. Player emoji reach the host; Kick reaches the player.
 * - `speed` (?speed=4 on any game URL) compresses all durations for tests.
 */
import { fixture, materialize, resolveRefs } from './fixtures';

export type Role = 'host' | 'player';
interface Entry {
	atMs: number;
	to: 'host' | 'player' | 'both';
	event: string;
	payload: unknown;
}
interface Lesson {
	responses: Record<string, unknown>;
	timeline: Entry[];
}

type Listener = (event: string, payload: unknown) => void;

const CHANNEL = 'hacek-mock';
const STORE_KEY = (role: Role) => `hacek.mock.${role}`;

interface ClockMsg {
	type: 'clock';
	anchorReal: number;
	anchorV: number;
	frozen: boolean;
	open: string[];
	speed: number;
}
type BusMsg =
	ClockMsg | { type: 'react'; emoji: string } | { type: 'kick'; playerId: string } | { type: 'hello' };

function readSpeed(): number {
	try {
		const fromUrl = new URLSearchParams(location.search).get('speed');
		if (fromUrl) sessionStorage.setItem('hacek.mock.speed', fromUrl);
		const v = Number(fromUrl ?? sessionStorage.getItem('hacek.mock.speed') ?? '1');
		return Number.isFinite(v) && v > 0 ? Math.min(v, 50) : 1;
	} catch {
		return 1;
	}
}

/**
 * The backend ships no intro video by default (GameOptions.VideoUrl = null), so the projector plays
 * its built-in cinematic. The fixture's "/media/intro.mp4" isn't in web/static: drop it like the
 * server does instead of logging a 404 on every mock lesson.
 */
function dropVideoUrl(lesson: Lesson) {
	for (const e of lesson.timeline) {
		if (e.event === 'PhaseChanged' && e.payload && typeof e.payload === 'object') {
			delete (e.payload as { videoUrl?: string }).videoUrl;
		}
	}
	for (const r of Object.values(lesson.responses)) {
		if (r && typeof r === 'object' && 'videoUrl' in r) (r as { videoUrl: string | null }).videoUrl = null;
	}
}

export class MockLesson {
	readonly role: Role;
	readonly lesson: Lesson;
	private entries: Entry[];
	private cursor = 0;
	private listeners = new Set<Listener>();
	private timer: ReturnType<typeof setInterval> | null = null;
	private bus: BroadcastChannel | null = null;
	private followingHost = false;

	speed = readSpeed();
	private anchorReal = Date.now();
	private anchorV = 0;
	private frozen = true; // until started
	private userPaused = false;
	private pauseStartedReal = 0;
	private open = new Set<string>();
	private started = false;

	/** Last dispatched raw entries that define "current state", for resync after a pause. */
	private lastBase = new Map<string, { entry: Entry; baseReal: number }>();
	private openProbes = new Map<string, { entry: Entry; baseReal: number }>();

	/** Gates: atMs of the PhaseChanged that waits for a human. */
	readonly gates: { id: string; atMs: number }[];
	readonly marks: { label: string; atMs: number }[];

	constructor(role: Role) {
		this.role = role;
		this.lesson = fixture<Lesson>('mock-lesson');
		dropVideoUrl(this.lesson);
		this.entries = this.lesson.timeline
			.filter((e) => e.to === 'both' || e.to === role)
			.map((e) => ({ ...e, payload: resolveRefs(e.payload) }))
			.sort((a, b) => a.atMs - b.atMs);
		const phaseAt = (phase: string) =>
			this.entries.find((e) => e.event === 'PhaseChanged' && (e.payload as { phase: string }).phase === phase)
				?.atMs ?? Infinity;
		this.gates =
			role === 'host'
				? [
						{ id: 'video', atMs: phaseAt('video') },
						{ id: 'quiz', atMs: phaseAt('quiz') }
					]
				: [{ id: 'video', atMs: phaseAt('video') }];
		this.marks = [
			{ label: 'lobby', atMs: 0 },
			{ label: 'video', atMs: phaseAt('video') },
			{ label: 'quiz', atMs: phaseAt('quiz') },
			...this.entries
				.filter((e) => e.event === (role === 'host' ? 'RoundStartedHost' : 'RoundStartedPlayer'))
				.filter(
					(e, i, all) =>
						all.findIndex(
							(x) => (x.payload as { roundId: string }).roundId === (e.payload as { roundId: string }).roundId
						) === i
				)
				.map((e) => ({ label: `kolo ${(e.payload as { index: number }).index}`, atMs: e.atMs })),
			{ label: 'reveal', atMs: phaseAt('reveal') },
			{ label: 'warm', atMs: phaseAt('warm') },
			{ label: 'ended', atMs: phaseAt('ended') }
		];
		this.connectBus();
	}

	// ───────────── clock ─────────────
	get V(): number {
		if (this.frozen || this.userPaused) return this.anchorV;
		return this.anchorV + (Date.now() - this.anchorReal) * this.speed;
	}
	/** Wall-clock ms at which virtual time v happens (may be in the past). */
	private realAt(v: number): number {
		return this.anchorReal + (v - this.anchorV) / this.speed;
	}
	private reanchor(v = this.V) {
		this.anchorV = v;
		this.anchorReal = Date.now();
	}

	on(cb: Listener): () => void {
		this.listeners.add(cb);
		return () => this.listeners.delete(cb);
	}

	response<T>(key: string, callReal = Date.now()): T {
		return materialize(structuredClone(this.lesson.responses[key]) as T, callReal, this.speed);
	}

	start() {
		if (this.started) return;
		this.started = true;
		const saved = this.restore();
		if (!saved) {
			this.reanchor(0);
			this.frozen = false;
		}
		this.timer = setInterval(() => this.tick(), 50);
		this.tick();
		this.broadcastClock();
	}

	stop() {
		if (this.timer) clearInterval(this.timer);
		this.timer = null;
		this.bus?.close();
		this.bus = null;
	}

	/** True when the lesson already moved past the lobby (used for Join.resumed). */
	get pastLobby(): boolean {
		return this.V >= (this.gates[0]?.atMs ?? Infinity) && this.open.has('video');
	}

	private nextGate(): { id: string; atMs: number } | undefined {
		return this.gates.find((g) => !this.open.has(g.id) && g.atMs <= this.V);
	}

	private tick() {
		if (!this.started) return;
		const gate = this.nextGate();
		if (gate && !this.frozen) {
			this.reanchor(gate.atMs - 1);
			this.frozen = true;
			this.broadcastClock();
		}
		const limit = gate ? gate.atMs - 1 : this.V;
		while (this.cursor < this.entries.length && this.entries[this.cursor].atMs <= limit) {
			const entry = this.entries[this.cursor++];
			this.dispatch(entry, this.realAt(entry.atMs));
		}
		this.persist();
	}

	private dispatch(entry: Entry, baseReal: number) {
		const payload = materialize(structuredClone(entry.payload), baseReal, this.speed);
		this.track(entry, baseReal);
		this.emit(entry.event, payload);
	}

	emit(event: string, payload: unknown) {
		for (const cb of this.listeners) {
			try {
				cb(event, payload);
			} catch (e) {
				console.error('[mock] listener failed', event, e);
			}
		}
	}

	private track(entry: Entry, baseReal: number) {
		const ev = entry.event;
		const rec = { entry, baseReal };
		if (ev === 'PhaseChanged') this.lastBase.set('phase', rec);
		if (ev === 'RoundStartedHost' || ev === 'RoundStartedPlayer') this.lastBase.set('round', rec);
		if (ev === 'RoundEndedHost' || ev === 'RoundEndedPlayer') this.lastBase.delete('round');
		if (ev === 'Leaderboard') this.lastBase.set('leaderboard', rec);
		if (ev === 'ShopOpened') this.lastBase.set('shop', rec);
		if (ev === 'ShopClosed') this.lastBase.delete('shop');
		if (ev === 'Inventory') this.lastBase.set('inventory', rec);
		if (ev === 'Probe') this.openProbes.set((entry.payload as { probeId: string }).probeId, rec);
		if (ev === 'ProbeClosed') this.openProbes.delete((entry.payload as { probeId: string }).probeId);
	}

	forgetProbe(probeId: string) {
		this.openProbes.delete(probeId);
	}

	// ───────────── controls ─────────────
	openGate(id: string) {
		if (this.open.has(id)) return;
		this.open.add(id);
		const gate = this.gates.find((g) => g.id === id);
		if (gate && this.V < gate.atMs) {
			this.jump(gate.atMs);
		} else if (this.frozen) {
			this.reanchor();
			this.frozen = false;
		}
		this.tick();
		this.broadcastClock();
	}

	/** Moves virtual time to v (forward only), opening every gate on the way. */
	jump(v: number) {
		for (const g of this.gates) if (g.atMs <= v) this.open.add(g.id);
		if (v > this.V) this.reanchor(v);
		this.frozen = false;
		this.tick();
		this.broadcastClock();
	}

	seekLabel(label: string) {
		const mark = this.marks.find((m) => m.label === label);
		if (mark) this.jump(Math.max(mark.atMs, 0));
	}

	/** Dev only: freeze the timeline where it is, without a Paused event (to inspect one state). */
	hold() {
		this.reanchor();
		this.frozen = true;
		this.broadcastClock();
	}

	nextAfter(event: string): number | undefined {
		return this.entries.find((e, i) => i >= this.cursor && e.event === event)?.atMs;
	}

	phaseAt(phase: string): number | undefined {
		return this.entries.find(
			(e) => e.event === 'PhaseChanged' && (e.payload as { phase: string }).phase === phase
		)?.atMs;
	}

	setSpeed(speed: number) {
		this.reanchor();
		this.speed = speed;
		try {
			sessionStorage.setItem('hacek.mock.speed', String(speed));
		} catch {
			/* ignore */
		}
		this.broadcastClock();
	}

	get paused() {
		return this.userPaused;
	}

	pause() {
		if (this.userPaused) return;
		this.reanchor();
		this.userPaused = true;
		this.pauseStartedReal = Date.now();
		this.emit('Paused', { paused: true });
		this.broadcastClock();
	}

	resume() {
		if (!this.userPaused) return;
		const shift = Date.now() - this.pauseStartedReal;
		this.userPaused = false;
		this.anchorReal = Date.now();
		this.emit('Paused', { paused: false });
		// Resync: same events, deadlines shifted by the pause length.
		for (const key of ['phase', 'round', 'leaderboard', 'shop', 'inventory']) {
			const rec = this.lastBase.get(key);
			if (rec) {
				rec.baseReal += shift;
				this.emit(rec.entry.event, materialize(structuredClone(rec.entry.payload), rec.baseReal, this.speed));
			}
		}
		for (const rec of this.openProbes.values()) {
			rec.baseReal += shift;
			this.emit('Probe', materialize(structuredClone(rec.entry.payload), rec.baseReal, this.speed));
		}
		this.broadcastClock();
	}

	// ───────────── cross-tab bus ─────────────
	private connectBus() {
		if (typeof BroadcastChannel === 'undefined') return;
		this.bus = new BroadcastChannel(CHANNEL);
		this.bus.onmessage = (ev: MessageEvent<BusMsg>) => {
			const msg = ev.data;
			if (msg.type === 'hello' && this.role === 'host') this.broadcastClock();
			if (msg.type === 'clock' && this.role === 'player') this.followClock(msg);
			if (msg.type === 'react' && this.role === 'host')
				this.emit('EmojiBurst', { emoji: msg.emoji, count: 1 });
			if (msg.type === 'kick' && this.role === 'player' && msg.playerId === 'me') this.emit('Kicked', null);
		};
		this.bus.postMessage({ type: 'hello' } satisfies BusMsg);
	}

	post(msg: BusMsg) {
		this.bus?.postMessage(msg);
	}

	private broadcastClock() {
		if (this.role !== 'host' || !this.started) return;
		this.post({
			type: 'clock',
			anchorReal: this.anchorReal,
			anchorV: this.anchorV,
			frozen: this.frozen || this.userPaused,
			open: [...this.open],
			speed: this.speed
		});
	}

	private followClock(msg: ClockMsg) {
		if (!this.started) return;
		this.followingHost = true;
		this.speed = msg.speed;
		const hostV = msg.frozen ? msg.anchorV : msg.anchorV + (Date.now() - msg.anchorReal) * msg.speed;
		for (const id of msg.open) this.open.add(id);
		if (hostV > this.V) this.reanchor(hostV);
		else this.reanchor();
		this.frozen = msg.frozen;
		this.tick();
	}

	get synced() {
		return this.followingHost;
	}

	// ───────────── reload survival (sessionStorage only) ─────────────
	private lastPersist = 0;
	private persist() {
		const now = Date.now();
		if (now - this.lastPersist < 500) return;
		this.lastPersist = now;
		try {
			sessionStorage.setItem(
				STORE_KEY(this.role),
				JSON.stringify({ V: this.V, open: [...this.open], frozen: this.frozen || this.userPaused })
			);
		} catch {
			/* ignore */
		}
	}

	private restore(): boolean {
		try {
			const raw = sessionStorage.getItem(STORE_KEY(this.role));
			if (!raw) return false;
			const s = JSON.parse(raw) as { V: number; open: string[]; frozen: boolean };
			if (!(s.V > 0)) return false;
			for (const id of s.open) this.open.add(id);
			this.reanchor(s.V);
			this.frozen = s.frozen;
			return true;
		} catch {
			return false;
		}
	}

	/** A reload in the middle of a lesson: sessionStorage still holds a position past the lobby. */
	get willResume(): boolean {
		try {
			const raw = sessionStorage.getItem(STORE_KEY(this.role));
			if (!raw) return false;
			const s = JSON.parse(raw) as { V: number };
			return s.V >= (this.gates[0]?.atMs ?? Infinity);
		} catch {
			return false;
		}
	}

	reset() {
		try {
			sessionStorage.removeItem(STORE_KEY(this.role));
		} catch {
			/* ignore */
		}
	}
}

const instances = new Map<Role, MockLesson>();
export function mockLesson(role: Role): MockLesson {
	let m = instances.get(role);
	if (!m) {
		m = new MockLesson(role);
		instances.set(role, m);
	}
	return m;
}
export function existingMockLesson(role: Role): MockLesson | undefined {
	return instances.get(role);
}
