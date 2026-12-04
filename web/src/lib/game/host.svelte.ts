/**
 * Host (projector) state. Same idempotency rule as the player: events with a known id update in place.
 */
import { getGameClient, type ConnectionStatus, type HostClient } from '$lib/api/game-client';
import { HubError, toHubError } from '$lib/api/errors';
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
import { clock } from './clock.svelte';
import { hostToken } from './session';
import { sound } from './sound';

export type HostFatal =
	Extract<HubErrorCode, 'roomNotFound' | 'roomEnded' | 'badToken'> | 'noToken' | 'error';

export interface Burst {
	id: number;
	emoji: Emoji;
	count: number;
	x: number;
}

export class HostGame {
	readonly code: string;
	private client: HostClient | null = null;
	private offs: (() => void)[] = [];
	private burstSeq = 0;

	status = $state<ConnectionStatus>('idle');
	fatal = $state<HostFatal | null>(null);
	busy = $state(false);
	error = $state<string | null>(null);

	settings = $state<HostState['settings'] | null>(null);
	phase = $state<Phase>('lobby');
	phaseEndsAt = $state<string | null>(null);
	paused = $state(false);
	videoUrl = $state<string | null>(null);
	players = $state<PlayerPublic[]>([]);

	round = $state<RoundStartedHost | null>(null);
	answerCount = $state<{ answered: number; players: number } | null>(null);
	roundEnded = $state<RoundEndedHost | null>(null);
	leaderboard = $state<Leaderboard | null>(null);
	shopEndsAt = $state<string | null>(null);
	bursts = $state<Burst[]>([]);
	reveal = $state<RevealHost | null>(null);

	constructor(code: string) {
		this.code = code;
	}

	async connect() {
		const token = hostToken.get(this.code);
		if (!token) {
			this.fatal = 'noToken';
			return;
		}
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
				}
				if (changed && e.phase === 'reveal') sound.play('reveal');
			}),
			c.on('RoundStartedHost', (e) => {
				if (this.round?.roundId !== e.roundId) {
					this.roundEnded = null;
					this.answerCount = { answered: 0, players: this.players.length };
					sound.play('start');
				}
				this.round = e;
			}),
			c.on('AnswerCount', (e) => {
				if (this.round?.roundId === e.roundId)
					this.answerCount = { answered: e.answered, players: e.players };
			}),
			c.on('RoundEndedHost', (e) => {
				this.roundEnded = e;
				this.answerCount = { answered: e.answered, players: e.players };
			}),
			c.on('Leaderboard', (e) => (this.leaderboard = e)),
			c.on('ShopOpened', (e) => (this.shopEndsAt = e.endsAt)),
			c.on('ShopClosed', () => (this.shopEndsAt = null)),
			c.on('EmojiBurst', (e) => this.addBurst(e.emoji, e.count)),
			c.on('RevealHost', (e) => (this.reveal = e)),
			c.on('Paused', (e) => (this.paused = e.paused))
		);
		await c.start();
		await this.join(token);
	}

	private async join(token: string) {
		if (!this.client) return;
		try {
			const s = await this.client.HostJoin(this.code, token);
			clock.sync(s.serverNow);
			this.settings = s.settings;
			sound.enabled = s.settings.sound;
			this.phase = s.phase;
			this.phaseEndsAt = s.phaseEndsAt;
			this.paused = s.paused;
			this.videoUrl = s.videoUrl;
			// The roster in HostState is authoritative (kicked players are gone); later PlayerJoined events upsert into it.
			this.players = s.players;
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
		const n = Math.min(count, 8);
		for (let k = 0; k < n; k++) {
			const id = ++this.burstSeq;
			const burst = { id, emoji, count: 1, x: 6 + Math.random() * 88 };
			setTimeout(() => {
				this.bursts = [...this.bursts.slice(-30), burst];
				setTimeout(() => (this.bursts = this.bursts.filter((b) => b.id !== id)), 2600);
			}, k * 140);
		}
	}

	dispose() {
		this.offs.forEach((f) => f());
		this.offs = [];
		void this.client?.stop();
	}

	/** Teacher commands. Errors show a short message; terminal ones end the screen. */
	async command(
		name:
			'StartVideo' | 'StartQuiz' | 'Pause' | 'Resume' | 'SkipRound' | 'RevealNow' | 'StartWarm' | 'EndLesson'
	) {
		if (!this.client) return;
		this.busy = true;
		this.error = null;
		try {
			await this.client[name]();
		} catch (e) {
			const err = e instanceof HubError ? e : toHubError(e);
			if (err.code === 'roomEnded') this.fatal = 'roomEnded';
			else if (err.code === 'paused') this.error = 'Hra je pozastavená.';
			else if (err.code === 'wrongPhase') this.error = 'Teď to nejde.';
			else this.error = 'Něco se nepovedlo. Zkus to znovu.';
		} finally {
			this.busy = false;
		}
	}

	async kick(playerId: Id) {
		if (!this.client) return;
		try {
			await this.client.Kick(playerId);
			this.players = this.players.filter((p) => p.playerId !== playerId);
		} catch {
			this.error = 'Hráče se nepodařilo odebrat.';
		}
	}
}
