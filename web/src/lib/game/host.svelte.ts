/**
 * Host (projector) state. Same idempotency rule as the player: events with a known id update in place.
 *
 * Besides mirroring the hub, the store keeps the projector's own "stage" inside the quiz phase
 * (round → results → leaderboard → shop), the reveal step the teacher is on (sessionStorage, so a
 * reload doesn't restart the reveal) and the local mute.
 */
import { PUBLIC_MOCK } from '$app/env/public';
import { getGameClient, type ConnectionStatus, type HostClient } from '$lib/api/game-client';
import { toHubError } from '$lib/api/errors';
import type {
	Emoji,
	HostState,
	HubErrorCode,
	Id,
	Leaderboard,
	Phase,
	PlayerPublic,
	RevealHost,
	RoundEndedHost,
	RoundStartedHost
} from '$lib/api/types';
import { host as t } from '$lib/i18n/cs/host';
import { clock } from './clock.svelte';
import { hostToken, teacherToken, uiState } from './session';
import { sound } from './sound';

export type HostFatal =
	Extract<HubErrorCode, 'roomNotFound' | 'roomEnded' | 'badToken'> | 'noToken' | 'error';

export type QuizStage = 'idle' | 'round' | 'results' | 'leaderboard' | 'shop';

export type RevealStep =
	'black' | 'messages' | 'counters' | 'stats' | 'teacher' | 'points' | 'podium' | 'heroes' | 'brand';

export type HostCommand =
	'StartVideo' | 'StartQuiz' | 'Pause' | 'Resume' | 'SkipRound' | 'RevealNow' | 'StartWarm' | 'EndLesson';

export interface Burst {
	id: number;
	emoji: Emoji;
	count: number;
	x: number;
	drift: number;
}

/**
 * Mock mode only: a projector opened straight from a URL (no /start) gets fixture tokens, so
 * /host/ABCDEF works without creating a room. `?mocktoken=0` skips it (tests the no-token screen).
 */
export function seedMockTokens(code: string, params: { get(name: string): string | null }) {
	if (!PUBLIC_MOCK || params.get('mocktoken') === '0') return;
	if (!hostToken.get(code)) hostToken.set(code, 'oqso2zvjqa6M3pCm05CMUA');
	if (!teacherToken.get(code)) teacherToken.set(code, 'hYvXjgDW4wI_MpxHRBO9oA');
}

export function revealSteps(r: RevealHost | null): RevealStep[] {
	if (!r) return ['black'];
	const steps: RevealStep[] = ['black', 'messages'];
	if (r.counters.length) steps.push('counters');
	if (r.stats.length) steps.push('stats');
	if (r.teacherCaught && r.teacherCaught.fell > 0) steps.push('teacher');
	steps.push('points', 'podium');
	if (r.heroes.length) steps.push('heroes');
	steps.push('brand');
	return steps;
}

export class HostGame {
	readonly code: string;
	private client: HostClient | null = null;
	private offs: (() => void)[] = [];
	private burstSeq = 0;
	private errorTimer: ReturnType<typeof setTimeout> | null = null;
	private token: string | null = null;

	status = $state<ConnectionStatus>('idle');
	fatal = $state<HostFatal | null>(null);
	joined = $state(false);
	busy = $state(false);
	error = $state<string | null>(null);
	/** 'hint' explains why a key did nothing; 'error' is a failed command. */
	errorTone = $state<'hint' | 'error'>('error');

	settings = $state<HostState['settings'] | null>(null);
	phase = $state<Phase>('lobby');
	phaseEndsAt = $state<string | null>(null);
	paused = $state(false);
	videoUrl = $state<string | null>(null);
	players = $state<PlayerPublic[]>([]);

	round = $state<RoundStartedHost | null>(null);
	answerCount = $state<{ answered: number; players: number } | null>(null);
	private classSize = 0;
	roundEnded = $state<RoundEndedHost | null>(null);
	leaderboard = $state<Leaderboard | null>(null);
	/** The leaderboard before the current one, for rank arrows. */
	prevLeaderboard = $state<Leaderboard | null>(null);
	/** Modifiers of the round the current leaderboard follows (flip renders the board bottom-up). */
	leaderboardModifiers = $state<string[]>([]);
	shopEndsAt = $state<string | null>(null);
	stage = $state<QuizStage>('idle');
	bursts = $state<Burst[]>([]);
	reveal = $state<RevealHost | null>(null);
	revealIndex = $state(0);
	muted = $state(false);

	constructor(code: string) {
		this.code = code;
		const saved = Number(uiState.get(code, 'revealStep'));
		if (Number.isInteger(saved) && saved > 0) this.revealIndex = saved;
	}

	get steps(): RevealStep[] {
		return revealSteps(this.reveal);
	}
	get revealStep(): RevealStep {
		const s = this.steps;
		return s[Math.min(this.revealIndex, s.length - 1)];
	}

	async connect() {
		const token = hostToken.get(this.code);
		if (!token) {
			this.fatal = 'noToken';
			return;
		}
		this.token = token;
		this.fatal = null;
		this.status = 'connecting';
		const gc = await getGameClient();
		const c = gc.host(this.code);
		this.client = c;
		this.offs.push(
			c.onStatus((s, reconnected) => {
				this.status = s;
				if (s === 'connected' && reconnected && !this.fatal) void this.join(token);
			}),
			c.on('PlayerJoined', (p) => this.upsertPlayer(p)),
			c.on('PlayerUpdated', (p) => this.upsertPlayer(p)),
			c.on('PlayerLeft', (e) => (this.players = this.players.filter((p) => p.playerId !== e.playerId))),
			c.on('PhaseChanged', (e) => {
				const changed = e.phase !== this.phase;
				this.phase = e.phase;
				this.phaseEndsAt = e.endsAt;
				if (e.videoUrl !== undefined) this.videoUrl = e.videoUrl;
				if (changed && e.phase !== 'quiz') {
					this.round = null;
					this.roundEnded = null;
					this.answerCount = null;
					this.shopEndsAt = null;
					this.stage = 'idle';
				}
				if (changed && e.phase === 'reveal') sound.play('reveal');
			}),
			c.on('RoundStartedHost', (e) => {
				if (this.round?.roundId !== e.roundId) {
					this.roundEnded = null;
					// The roster may be partial (mock); keep the last class size the server reported.
					const known = this.answerCount?.players ?? this.classSize;
					this.answerCount = { answered: 0, players: Math.max(known, this.players.length) };
					this.stage = 'round';
					sound.play('start');
				} else if (this.roundEnded?.roundId !== e.roundId) {
					this.stage = 'round';
				}
				this.round = e;
			}),
			c.on('AnswerCount', (e) => {
				this.classSize = e.players;
				if (this.round?.roundId === e.roundId)
					this.answerCount = { answered: e.answered, players: e.players };
			}),
			c.on('RoundEndedHost', (e) => {
				this.roundEnded = e;
				this.classSize = e.players;
				this.answerCount = { answered: e.answered, players: e.players };
				this.stage = 'results';
				sound.play('whoosh');
			}),
			c.on('Leaderboard', (e) => {
				const same = this.leaderboard && JSON.stringify(this.leaderboard) === JSON.stringify(e);
				if (!same) {
					this.prevLeaderboard = this.leaderboard;
					this.leaderboard = e;
					this.leaderboardModifiers = this.round?.modifiers ?? [];
				}
				// A resync re-sends the board while a round is open: don't leave the round for it.
				if (this.stage === 'results' || this.stage === 'idle') this.stage = 'leaderboard';
			}),
			c.on('ShopOpened', (e) => {
				this.shopEndsAt = e.endsAt;
				this.stage = 'shop';
			}),
			c.on('ShopClosed', () => {
				this.shopEndsAt = null;
				if (this.stage === 'shop') this.stage = 'leaderboard';
			}),
			c.on('EmojiBurst', (e) => this.addBurst(e.emoji, e.count)),
			c.on('RevealHost', (e) => (this.reveal = e)),
			c.on('Paused', (e) => (this.paused = e.paused))
		);
		try {
			await c.start();
		} catch {
			this.fatal = 'error';
			return;
		}
		await this.join(token);
	}

	/** After a failed connect: drop the old connection and try again. */
	async retry() {
		this.dispose();
		this.fatal = null;
		await this.connect();
	}

	private async join(token: string) {
		if (!this.client) return;
		try {
			const s = await this.client.HostJoin(this.code, token);
			clock.sync(s.serverNow);
			this.settings = s.settings;
			// The room setting is the starting point; the teacher's M key wins after that (also over reconnects).
			if (!this.joined) this.muted = !s.settings.sound;
			sound.enabled = !this.muted;
			this.phase = s.phase;
			this.phaseEndsAt = s.phaseEndsAt;
			this.paused = s.paused;
			this.videoUrl = s.videoUrl;
			// The roster in HostState is authoritative (kicked players are gone); later PlayerJoined events upsert into it.
			this.players = s.players;
			this.joined = true;
		} catch (e) {
			const err = toHubError(e);
			if (err.code === 'roomNotFound' || err.code === 'roomEnded' || err.code === 'badToken')
				this.fatal = err.code;
			else this.fatal = 'error';
			void this.client?.stop();
		}
	}

	private upsertPlayer(p: PlayerPublic) {
		const i = this.players.findIndex((x) => x.playerId === p.playerId);
		if (i >= 0) this.players[i] = p;
		else this.players = [...this.players, p];
	}

	private addBurst(emoji: Emoji, count: number) {
		const n = Math.min(Math.max(count, 1), 8);
		for (let k = 0; k < n; k++) {
			const id = ++this.burstSeq;
			const burst = { id, emoji, count: 1, x: 6 + Math.random() * 88, drift: Math.random() * 2 - 1 };
			setTimeout(() => {
				this.bursts = [...this.bursts.slice(-30), burst];
				setTimeout(() => (this.bursts = this.bursts.filter((b) => b.id !== id)), 3200);
			}, k * 140);
		}
	}

	dispose() {
		this.offs.forEach((f) => f());
		this.offs = [];
		void this.client?.stop();
		this.client = null;
	}

	/** A short message next to the dock (errors and hints). */
	flash(text: string, tone: 'hint' | 'error' = 'error') {
		this.error = text;
		this.errorTone = tone;
		if (this.errorTimer) clearTimeout(this.errorTimer);
		this.errorTimer = setTimeout(() => (this.error = null), 5000);
	}

	clearError() {
		this.error = null;
	}

	/** Teacher commands. Errors show a short Czech message; terminal ones end the screen. */
	async command(name: HostCommand) {
		if (!this.client || this.busy) return;
		this.busy = true;
		this.error = null;
		try {
			await this.client[name]();
		} catch (e) {
			const err = toHubError(e);
			if (err.code === 'roomEnded') this.fatal = 'roomEnded';
			else if (err.code === 'paused') this.flash(t.errors.paused);
			else if (err.code === 'wrongPhase') this.flash(t.errors.wrongPhase);
			else if (err.code === 'rateLimited') this.flash(t.errors.rateLimited);
			else this.flash(t.errors.generic);
		} finally {
			this.busy = false;
		}
	}

	togglePause() {
		return this.command(this.paused ? 'Resume' : 'Pause');
	}

	async kick(playerId: Id) {
		if (!this.client) return;
		try {
			await this.client.Kick(playerId);
			this.players = this.players.filter((p) => p.playerId !== playerId);
		} catch (e) {
			if (toHubError(e).code === 'roomEnded') this.fatal = 'roomEnded';
			else this.flash(t.errors.kick);
		}
	}

	toggleMute() {
		this.muted = !this.muted;
		sound.enabled = !this.muted;
		if (!this.muted) sound.play('ping');
	}

	setRevealIndex(i: number) {
		this.revealIndex = Math.max(0, i);
		uiState.set(this.code, 'revealStep', String(this.revealIndex));
	}

	/** Space/→ during the reveal. Returns false at the last step (the caller moves on to warm). */
	nextRevealStep(): boolean {
		const n = this.steps.length;
		if (!this.reveal) return true; // still waiting for data: stay on black
		if (this.revealIndex >= n - 1) return false;
		this.setRevealIndex(this.revealIndex + 1);
		sound.play('whoosh');
		return true;
	}

	prevRevealStep() {
		if (this.revealIndex > 0) this.setRevealIndex(this.revealIndex - 1);
	}
}
