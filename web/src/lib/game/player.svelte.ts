/**
 * Player game state (the kid's phone). Event-driven and idempotent by id, so a resync after
 * reconnect, reload or resume just updates what is on screen.
 */
import { getGameClient, type ConnectionStatus, type PlayerClient } from '$lib/api/game-client';
import { HubError, toHubError } from '$lib/api/errors';
import type {
	Answer,
	AskRequest,
	AskResolved,
	Avatar,
	AvatarChoice,
	ChestItem,
	Emoji,
	HubErrorCode,
	Id,
	Inventory,
	Leaderboard,
	Phase,
	PlayerPublic,
	Probe,
	ProbeAction,
	RevealPlayer,
	RoundEndedPlayer,
	RoundStartedPlayer,
	ShopItem,
	ShopItemId,
	World
} from '$lib/api/types';
import { clock } from './clock.svelte';
import { sessionId, teacherToken, uiState } from './session';
import { sound } from './sound';

export type Onboarding = 'nick' | 'avatar' | 'worlds' | 'rules' | 'done';
export type Fatal =
	Extract<HubErrorCode, 'roomNotFound' | 'roomEnded' | 'kicked' | 'notAccepting' | 'badToken'> | 'error';

export interface AnswerState {
	value: Answer | null; // null = answered before a reload (resync says answered:true)
	final: boolean;
	pending: boolean;
}

export interface Toast {
	id: number;
	kind: 'info' | 'good' | 'bad';
	text: string;
}

const ONBOARDING: Onboarding[] = ['nick', 'avatar', 'worlds', 'rules', 'done'];

export class PlayerGame {
	readonly code: string;
	private client: PlayerClient | null = null;
	private offs: (() => void)[] = [];
	// Bookkeeping only, never rendered, so plain Sets are right here.
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private actedProbes = new Set<Id>();
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private answeredAsks = new Set<Id>();
	private toastSeq = 0;

	status = $state<ConnectionStatus>('idle');
	fatal = $state<Fatal | null>(null);
	joined = $state(false);

	me = $state<PlayerPublic | null>(null);
	rerollsLeft = $state(0);
	worlds = $state<World[]>([]);
	rules = $state('');
	soundOn = $state(false);
	photoTile = $state(false);
	isTeacher = $state(false);
	onboarding = $state<Onboarding>('nick');

	phase = $state<Phase>('lobby');
	phaseEndsAt = $state<string | null>(null);
	paused = $state(false);

	round = $state<RoundStartedPlayer | null>(null);
	answer = $state<AnswerState | null>(null);
	verified = $state<{ realSender: string; hint: string | null; cardId: Id | null } | null>(null);
	verifying = $state(false);
	asked = $state<{ askId: Id } | null>(null);
	roundResult = $state<RoundEndedPlayer | null>(null);
	chest = $state<{ chestId: Id; item: ChestItem | null; slot: 0 | 1 | 2 | null; opening: boolean } | null>(
		null
	);

	leaderboard = $state<Leaderboard | null>(null);
	shop = $state<{ items: ShopItem[]; endsAt: string } | null>(null);
	inventory = $state<Inventory>({ shields: 0, x2: 0, cheapVerify: false });
	score = $state(0);

	probes = $state<Probe[]>([]);
	asks = $state<AskRequest[]>([]);
	locked = $state<{ until: string } | null>(null);
	reveal = $state<RevealPlayer | null>(null);
	toasts = $state<Toast[]>([]);
	helpSent = $state(false);

	constructor(code: string) {
		this.code = code;
		const saved = uiState.get(code, 'onboarding') as Onboarding | null;
		if (saved && ONBOARDING.includes(saved)) this.onboarding = saved;
	}

	get myRank(): number | null {
		const id = this.me?.playerId;
		return this.leaderboard?.entries.find((e) => e.playerId === id)?.rank ?? this.roundResult?.rank ?? null;
	}

	// ───────────── connection ─────────────
	async connect() {
		const gc = await getGameClient();
		const c = gc.player(this.code);
		this.client = c;
		this.offs.push(
			c.onStatus((s, reconnected) => {
				this.status = s;
				if (s === 'connected' && reconnected && !this.fatal) void this.join();
			}),
			c.on('PhaseChanged', (e) => {
				const changed = e.phase !== this.phase;
				this.phase = e.phase;
				this.phaseEndsAt = e.endsAt;
				if (changed && e.phase !== 'quiz') {
					this.round = null;
					this.answer = null;
					this.verified = null;
					this.probes = [];
					this.shop = null;
					this.chest = null;
				}
			}),
			c.on('RoundStartedPlayer', (e) => this.onRoundStarted(e)),
			c.on('RoundEndedPlayer', (e) => this.onRoundEnded(e)),
			c.on('Leaderboard', (e) => {
				this.leaderboard = e;
				const mine = e.entries.find((x) => x.playerId === this.me?.playerId);
				if (mine) {
					this.score = mine.score;
					if (this.me) this.me = { ...this.me, cosmetics: mine.cosmetics, team: mine.team };
				}
			}),
			c.on('ShopOpened', (e) => (this.shop = e)),
			c.on('ShopClosed', () => (this.shop = null)),
			c.on('Inventory', (e) => (this.inventory = e)),
			c.on('Probe', (e) => this.onProbe(e)),
			c.on('ProbeClosed', (e) => (this.probes = this.probes.filter((p) => p.probeId !== e.probeId))),
			c.on('AskRequest', (e) => {
				if (this.answeredAsks.has(e.askId) || clock.isPast(e.expiresAt)) return;
				const i = this.asks.findIndex((a) => a.askId === e.askId);
				if (i >= 0) this.asks[i] = e;
				else {
					this.asks = [...this.asks, e];
					sound.play('ping');
				}
			}),
			c.on('AskResolved', (e) => this.onAskResolved(e)),
			c.on('Locked', (e) => (this.locked = clock.isPast(e.until) ? null : { until: e.until })),
			c.on('RevealPlayer', (e) => (this.reveal = e)),
			c.on('Kicked', () => this.terminate('kicked')),
			c.on('Paused', (e) => (this.paused = e.paused))
		);
		await c.start();
		await this.join();
	}

	private async join() {
		if (!this.client) return;
		try {
			const res = await this.client.Join({
				code: this.code,
				sessionId: sessionId(this.code),
				teacherToken: teacherToken.get(this.code)
			});
			clock.sync(res.serverNow);
			this.me = res.player;
			this.rerollsLeft = res.rerollsLeft;
			this.worlds = res.worlds;
			this.rules = res.rules;
			this.soundOn = res.sound;
			sound.enabled = res.sound;
			this.photoTile = res.photoTile;
			this.isTeacher = res.isTeacher;
			this.phase = res.phase;
			this.phaseEndsAt = res.phaseEndsAt;
			this.paused = res.paused;
			// A resumed player (or one joining late) skips the parts of onboarding that no longer make sense.
			if (res.resumed || res.phase !== 'lobby') this.setOnboarding('done');
			this.joined = true;
		} catch (e) {
			const err = toHubError(e);
			if (['roomNotFound', 'roomEnded', 'kicked', 'notAccepting', 'badToken'].includes(err.code))
				this.terminate(err.code as Fatal);
			else this.terminate('error');
		}
	}

	private terminate(reason: Fatal) {
		this.fatal = reason;
		this.probes = [];
		void this.client?.stop();
	}

	dispose() {
		this.offs.forEach((f) => f());
		this.offs = [];
		void this.client?.stop();
	}

	toast(text: string, kind: Toast['kind'] = 'info', ms = 2600) {
		const id = ++this.toastSeq;
		this.toasts = [...this.toasts, { id, kind, text }];
		setTimeout(() => (this.toasts = this.toasts.filter((t) => t.id !== id)), ms);
	}

	/** Runs a hub call; terminal errors end the game, the rest are returned to the caller. */
	private async call<T>(fn: (c: PlayerClient) => Promise<T>): Promise<T> {
		if (!this.client) throw new HubError('invalid');
		try {
			return await fn(this.client);
		} catch (e) {
			const err = toHubError(e);
			if (err.terminal) this.terminate(err.code as Fatal);
			throw err;
		}
	}

	// ───────────── onboarding ─────────────
	setOnboarding(step: Onboarding) {
		this.onboarding = step;
		uiState.set(this.code, 'onboarding', step);
	}

	async rerollNick() {
		const res = await this.call((c) => c.RerollNick());
		if (this.me) this.me = { ...this.me, nick: res.nick };
		this.rerollsLeft = res.rerollsLeft;
	}

	async setAvatar(choice: AvatarChoice): Promise<Avatar> {
		const res = await this.call((c) => c.SetAvatar(choice));
		if (this.me) this.me = { ...this.me, avatar: res.avatar };
		return res.avatar;
	}

	async setWorlds(worlds: World[]) {
		await this.call((c) => c.SetWorlds(worlds));
		this.worlds = worlds;
	}

	// ───────────── rounds ─────────────
	private onRoundStarted(e: RoundStartedPlayer) {
		if (this.round?.roundId === e.roundId) {
			// Same round re-sent (resync / resume): update deadlines in place, keep the answer.
			this.round = e;
			if (e.answered && !this.answer) this.answer = { value: null, final: true, pending: false };
			return;
		}
		this.round = e;
		this.answer = e.answered ? { value: null, final: true, pending: false } : null;
		this.verified = null;
		this.verifying = false;
		this.asked = null;
		this.roundResult = null;
		this.chest = null;
		sound.play('start');
	}

	private onRoundEnded(e: RoundEndedPlayer) {
		const fresh = this.roundResult?.roundId !== e.roundId;
		this.roundResult = e;
		this.score = e.total;
		if (e.chest && this.chest?.chestId !== e.chest.chestId)
			this.chest = { chestId: e.chest.chestId, item: null, slot: null, opening: false };
		if (fresh) sound.play(e.result === 'correct' ? 'correct' : 'wrong');
	}

	get canAnswer(): boolean {
		const r = this.round;
		if (!r || this.roundResult?.roundId === r.roundId) return false;
		if (this.paused || this.locked) return false;
		if (this.answer?.final) return false;
		return clock.now >= Date.parse(r.unlockAt) && clock.now < Date.parse(r.endsAt);
	}

	async submitAnswer(answer: Answer) {
		const r = this.round;
		if (!r) return;
		const previous = this.answer;
		this.answer = { value: answer, final: false, pending: true };
		try {
			const res = await this.call((c) => c.Answer(r.roundId, answer));
			if (this.round?.roundId === r.roundId)
				this.answer = { value: answer, final: res.final, pending: false };
			sound.play('tap');
		} catch (e) {
			const err = toHubError(e);
			if (this.round?.roundId !== r.roundId) return;
			if (err.code === 'alreadyAnswered')
				this.answer = { value: previous?.value ?? answer, final: true, pending: false };
			else this.answer = previous;
			if (err.code === 'locked') this.toast('Zamčeno. Chvilku počkej.', 'bad');
			else if (err.code === 'paused') this.toast('Hra je pozastavená.');
			else if (err.code === 'notUnlocked') this.toast('Nejdřív si to přečti.');
			else if (err.code === 'roundOver') this.toast('Čas vypršel.', 'bad');
		}
	}

	async verify(cardId: Id | null = null) {
		const r = this.round;
		if (!r || this.verifying) return;
		this.verifying = true;
		try {
			const res = await this.call((c) => c.Verify(r.roundId, cardId));
			if (this.round?.roundId === r.roundId) this.verified = { ...res, cardId };
		} catch {
			/* round ended or paused: nothing to show */
		} finally {
			this.verifying = false;
		}
	}

	async askFriend() {
		const r = this.round;
		if (!r || this.asked) return;
		try {
			const res = await this.call((c) => c.AskFriend(r.roundId));
			this.asked = res;
		} catch {
			/* ignore */
		}
	}

	private onAskResolved(e: AskResolved) {
		if (e.sentIt === false)
			this.toast(`${e.fromNick}: „To jsem neposílal.“ +${e.pointsGained}`, 'good', 4200);
		else if (e.sentIt === true) this.toast(`${e.fromNick}: „Jo, to jsem byl já.“`, 'info', 4200);
		else this.toast(`${e.fromNick} neodpověděl včas.`, 'info', 3600);
	}

	async respondAsk(askId: Id, sentIt: boolean) {
		this.answeredAsks.add(askId);
		this.asks = this.asks.filter((a) => a.askId !== askId);
		try {
			const res = await this.call((c) => c.RespondAsk(askId, sentIt));
			if (res.pointsGained > 0) this.toast(`Díky za odpověď. +${res.pointsGained}`, 'good');
		} catch {
			/* expired */
		}
	}

	async openChest(slot: 0 | 1 | 2): Promise<ChestItem | null> {
		const ch = this.chest;
		if (!ch || ch.opening || ch.item) return null;
		this.chest = { ...ch, opening: true, slot };
		try {
			const item = await this.call((c) => c.OpenChest(ch.chestId, slot));
			this.chest = { ...ch, opening: false, slot, item };
			sound.play('chest');
			return item;
		} catch {
			this.chest = null;
			return null;
		}
	}

	closeChest() {
		this.chest = null;
	}

	async buy(itemId: ShopItemId) {
		try {
			const res = await this.call((c) => c.Buy(itemId));
			this.score = res.total;
			sound.play('coin');
			return true;
		} catch (e) {
			const err = toHubError(e);
			if (err.code === 'notEnoughPoints') this.toast('Na to nemáš dost bodů.', 'bad');
			else if (err.code === 'shopClosed') this.toast('Obchod už je zavřený.', 'bad');
			return false;
		}
	}

	// ───────────── probes ─────────────
	private onProbe(e: Probe) {
		if (this.actedProbes.has(e.probeId)) return;
		if (clock.isPast(e.expiresAt)) return;
		const i = this.probes.findIndex((p) => p.probeId === e.probeId);
		if (i >= 0) this.probes[i] = e;
		else this.probes = [...this.probes, e];
	}

	/** Exactly one call per probe (hard rule). Removing it first guarantees no double call from the UI. */
	async probeAction(probeId: Id, action: ProbeAction): Promise<Id | null> {
		if (this.actedProbes.has(probeId)) return null;
		this.actedProbes.add(probeId);
		this.probes = this.probes.filter((p) => p.probeId !== probeId);
		try {
			const res = await this.call((c) => c.ProbeAction(probeId, action));
			return res.askId;
		} catch {
			return null;
		}
	}

	/** A probe expired on screen without an action: no call, just drop it. */
	dropProbe(probeId: Id) {
		this.actedProbes.add(probeId);
		this.probes = this.probes.filter((p) => p.probeId !== probeId);
	}

	// ───────────── misc ─────────────
	async react(emoji: Emoji) {
		try {
			await this.client?.React(emoji);
		} catch {
			/* React never rejects; ignore transport errors */
		}
	}

	async requestHelp() {
		try {
			await this.call((c) => c.HelpRequest());
		} catch {
			/* still show the help screen */
		}
		this.helpSent = true;
	}
}
