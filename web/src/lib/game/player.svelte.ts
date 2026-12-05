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
	Modifier,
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
import { play as t } from '$lib/i18n/cs/play';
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

export interface Verified {
	realSender: string;
	hint: string | null;
	cardId: Id | null;
}

const ONBOARDING: Onboarding[] = ['nick', 'avatar', 'worlds', 'rules', 'done'];
const FATAL: Fatal[] = ['roomNotFound', 'roomEnded', 'kicked', 'notAccepting', 'badToken'];
const FOG_COST_MS = 600;
const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

export class PlayerGame {
	readonly code: string;
	private client: PlayerClient | null = null;
	private offs: (() => void)[] = [];
	// Bookkeeping only, never rendered, so plain Sets/Maps are right here.
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private actedProbes = new Set<Id>();
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private answeredAsks = new Set<Id>();
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private closedChests = new Set<Id>();
	// eslint-disable-next-line svelte/prefer-svelte-reactivity
	private probeSeen = new Map<Id, number>();
	private toastSeq = 0;
	private lockTimer: ReturnType<typeof setTimeout> | null = null;

	status = $state<ConnectionStatus>('idle');
	fatal = $state<Fatal | null>(null);
	joined = $state(false);

	me = $state<PlayerPublic | null>(null);
	rerollsLeft = $state(0);
	worlds = $state<World[]>([]);
	rules = $state('');
	soundOn = $state(false);
	muted = $state(false);
	photoTile = $state(false);
	isTeacher = $state(false);
	onboarding = $state<Onboarding>('nick');

	phase = $state<Phase>('lobby');
	phaseEndsAt = $state<string | null>(null);
	paused = $state(false);

	round = $state<RoundStartedPlayer | null>(null);
	answer = $state<AnswerState | null>(null);
	verified = $state<Verified | null>(null);
	verifiedCards = $state<Record<Id, Verified>>({});
	verifying = $state(false);
	/** Server ms until which answering is blocked because verifying "costs" time. */
	verifyBusyUntil = $state(0);
	unfogged = $state<Id[]>([]);
	fogBusyUntil = $state(0);
	asked = $state<{ askId: Id } | null>(null);
	askResults = $state<Record<Id, AskResolved>>({});
	roundResult = $state<RoundEndedPlayer | null>(null);
	/** The round that produced `roundResult` (kind, content, modifiers for the result screen). */
	resultRound = $state<RoundStartedPlayer | null>(null);
	/** The answer the player had when the round ended. */
	resultAnswer = $state<Answer | null>(null);
	streak = $state(0);
	prevRank = $state<number | null>(null);
	chest = $state<{ chestId: Id; item: ChestItem | null; slot: 0 | 1 | 2 | null; opening: boolean } | null>(
		null
	);

	leaderboard = $state<Leaderboard | null>(null);
	/** True when the latest Leaderboard arrived after the latest round result. */
	leaderboardFresh = $state(false);
	shop = $state<{ items: ShopItem[]; endsAt: string } | null>(null);
	inventory = $state<Inventory>({ shields: 0, x2: 0, cheapVerify: false });
	score = $state(0);

	probes = $state<Probe[]>([]);
	asks = $state<AskRequest[]>([]);
	locked = $state<{ until: string } | null>(null);
	reveal = $state<RevealPlayer | null>(null);
	wrappedIndex = $state(0);
	toasts = $state<Toast[]>([]);
	helpSent = $state(false);
	showHelp = $state(false);

	constructor(code: string) {
		this.code = code;
		const saved = uiState.get(code, 'onboarding') as Onboarding | null;
		if (saved && ONBOARDING.includes(saved)) this.onboarding = saved;
		this.muted = uiState.get(code, 'muted') === '1';
		this.wrappedIndex = Number(uiState.get(code, 'wrapped') ?? 0) || 0;
	}

	get myRank(): number | null {
		const id = this.me?.playerId;
		return this.roundResult?.rank ?? this.leaderboard?.entries.find((e) => e.playerId === id)?.rank ?? null;
	}

	get modifiers(): Modifier[] {
		return this.round?.modifiers ?? [];
	}

	/** Reactive: the 3-wrong-in-a-row lock is still running. */
	get isLocked(): boolean {
		return !!this.locked && clock.until(this.locked.until) > 0;
	}

	get verifyCostMs(): number {
		const base = this.round?.verifyCostMs ?? 3000;
		return this.inventory.cheapVerify ? Math.min(1000, base) : base;
	}

	/** Reactive: answering is blocked by a verify or unfog that is still "costing" time. */
	get busy(): boolean {
		return clock.now < Math.max(this.verifyBusyUntil, this.fogBusyUntil);
	}

	get unlocked(): boolean {
		return !!this.round && clock.now >= Date.parse(this.round.unlockAt);
	}

	get roundOpen(): boolean {
		const r = this.round;
		return !!r && this.roundResult?.roundId !== r.roundId && clock.now < Date.parse(r.endsAt);
	}

	get canAnswer(): boolean {
		const r = this.round;
		if (!r || !this.roundOpen) return false;
		if (this.paused || this.isLocked || this.busy) return false;
		if (this.answer?.final || this.answer?.pending) return false;
		return clock.now >= Date.parse(r.unlockAt);
	}

	/** First time this client saw a probe (lag timings count from arrival). */
	seenAt(probeId: Id): number {
		let at = this.probeSeen.get(probeId);
		if (at === undefined) {
			at = clock.serverNow();
			this.probeSeen.set(probeId, at);
		}
		return at;
	}

	// ───────────── connection ─────────────
	async connect() {
		try {
			const gc = await getGameClient();
			const c = gc.player(this.code);
			this.client = c;
			this.offs.push(
				c.onStatus((s, reconnected) => {
					this.status = s;
					if (s === 'connected' && reconnected && !this.fatal) void this.join();
				}),
				c.on('PhaseChanged', (e) => this.onPhase(e.phase, e.endsAt)),
				c.on('RoundStartedPlayer', (e) => this.onRoundStarted(e)),
				c.on('RoundEndedPlayer', (e) => this.onRoundEnded(e)),
				c.on('Leaderboard', (e) => {
					this.leaderboard = e;
					if (this.roundResult) this.leaderboardFresh = true;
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
				c.on('Locked', (e) => this.onLocked(e.until)),
				c.on('RevealPlayer', (e) => {
					const fresh = !this.reveal;
					this.reveal = e;
					if (fresh) sound.play('reveal');
				}),
				c.on('Kicked', () => this.terminate('kicked')),
				c.on('Paused', (e) => (this.paused = e.paused))
			);
			await c.start();
			await this.join();
		} catch {
			if (!this.fatal) this.terminate('error');
		}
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
			this.applySound();
			this.photoTile = res.photoTile;
			this.isTeacher = res.isTeacher;
			this.phase = res.phase;
			this.phaseEndsAt = res.phaseEndsAt;
			this.paused = res.paused;
			// A resumed player (or one joining late) skips the parts of onboarding that no longer make sense.
			if (res.resumed || (res.phase !== 'lobby' && res.phase !== 'video')) this.setOnboarding('done');
			this.joined = true;
		} catch (e) {
			const err = toHubError(e);
			this.terminate(FATAL.includes(err.code as Fatal) ? (err.code as Fatal) : 'error');
		}
	}

	private terminate(reason: Fatal) {
		this.fatal = reason;
		this.probes = [];
		this.asks = [];
		void this.client?.stop();
	}

	dispose() {
		this.offs.forEach((f) => f());
		this.offs = [];
		if (this.lockTimer) clearTimeout(this.lockTimer);
		void this.client?.stop();
	}

	toast(text: string, kind: Toast['kind'] = 'info', ms = 2600) {
		const id = ++this.toastSeq;
		this.toasts = [...this.toasts, { id, kind, text }];
		setTimeout(() => (this.toasts = this.toasts.filter((x) => x.id !== id)), ms);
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

	// ───────────── sound ─────────────
	private applySound() {
		sound.enabled = this.soundOn && !this.muted;
	}

	toggleMute() {
		this.muted = !this.muted;
		uiState.set(this.code, 'muted', this.muted ? '1' : '0');
		this.applySound();
		if (!this.muted) sound.play('tap');
	}

	// ───────────── phases ─────────────
	private onPhase(phase: Phase, endsAt: string | null) {
		const changed = phase !== this.phase;
		this.phase = phase;
		this.phaseEndsAt = endsAt;
		// Once the quiz runs, nobody should be stuck in onboarding.
		if (phase !== 'lobby' && phase !== 'video' && this.onboarding !== 'done') this.setOnboarding('done');
		if (changed && phase !== 'quiz') {
			this.round = null;
			this.answer = null;
			this.verified = null;
			this.verifiedCards = {};
			this.probes = [];
			this.asks = [];
			this.shop = null;
			this.chest = null;
			this.roundResult = null;
			this.locked = null;
		}
	}

	// ───────────── onboarding ─────────────
	setOnboarding(step: Onboarding) {
		this.onboarding = step;
		uiState.set(this.code, 'onboarding', step);
	}

	async rerollNick() {
		try {
			const res = await this.call((c) => c.RerollNick());
			if (this.me) this.me = { ...this.me, nick: res.nick };
			this.rerollsLeft = res.rerollsLeft;
			sound.play('whoosh');
		} catch (e) {
			const err = toHubError(e);
			if (err.code === 'noRerollsLeft') {
				this.rerollsLeft = 0;
				this.toast(t.toasts.noRerolls);
			} else this.toast(t.toasts.failed, 'bad');
		}
	}

	async setAvatar(choice: AvatarChoice): Promise<Avatar | null> {
		try {
			const res = await this.call((c) => c.SetAvatar(choice));
			if (this.me) this.me = { ...this.me, avatar: res.avatar };
			return res.avatar;
		} catch {
			this.toast(t.toasts.failed, 'bad');
			return null;
		}
	}

	async setWorlds(worlds: World[]) {
		try {
			await this.call((c) => c.SetWorlds(worlds));
			this.worlds = worlds;
			return true;
		} catch {
			this.toast(t.toasts.failed, 'bad');
			return false;
		}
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
		this.verifiedCards = {};
		this.verifying = false;
		this.verifyBusyUntil = 0;
		this.unfogged = [];
		this.fogBusyUntil = 0;
		this.asked = null;
		this.roundResult = null;
		this.leaderboardFresh = false;
		this.chest = null;
		sound.play('start');
	}

	private onRoundEnded(e: RoundEndedPlayer) {
		const fresh = this.roundResult?.roundId !== e.roundId;
		if (fresh) {
			this.prevRank = this.roundResult?.rank ?? this.myRank;
			this.streak = e.result === 'correct' ? this.streak + 1 : 0;
			const r = this.round?.roundId === e.roundId ? this.round : null;
			this.resultRound = r;
			this.resultAnswer = r ? (this.answer?.value ?? null) : null;
			this.leaderboardFresh = false;
		}
		this.roundResult = e;
		this.score = e.total;
		if (e.chest && this.chest?.chestId !== e.chest.chestId && !this.closedChests.has(e.chest.chestId))
			this.chest = { chestId: e.chest.chestId, item: null, slot: null, opening: false };
		if (fresh) sound.play(e.result === 'correct' ? 'correct' : 'wrong');
	}

	private onLocked(until: string) {
		if (this.lockTimer) clearTimeout(this.lockTimer);
		if (clock.isPast(until)) {
			this.locked = null;
			return;
		}
		this.locked = { until };
		sound.play('wrong');
		this.lockTimer = setTimeout(
			() => {
				if (this.locked?.until === until) this.locked = null;
			},
			Date.parse(until) - clock.serverNow() + 50
		);
	}

	async submitAnswer(answer: Answer) {
		const r = this.round;
		if (!r || !this.canAnswer) return;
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
			if (err.code === 'locked') this.toast(t.toasts.locked, 'bad');
			else if (err.code === 'paused') this.toast(t.toasts.paused);
			else if (err.code === 'notUnlocked') this.toast(t.toasts.notUnlocked);
			else if (err.code === 'roundOver') this.toast(t.toasts.roundOver, 'bad');
		}
	}

	/** Verify costs `verifyCostMs` of the countdown: answers stay blocked until the check "finishes". */
	async verify(cardId: Id | null = null) {
		const r = this.round;
		if (!r || this.verifying || !r.canVerify || !this.roundOpen || this.paused) return;
		if (cardId ? this.verifiedCards[cardId] : this.verified) return;
		const cost = this.verifyCostMs;
		this.verifying = true;
		this.verifyBusyUntil = clock.serverNow() + cost;
		try {
			const [res] = await Promise.all([this.call((c) => c.Verify(r.roundId, cardId)), sleep(cost)]);
			if (this.round?.roundId !== r.roundId) return;
			const v = { ...res, cardId };
			if (cardId) this.verifiedCards = { ...this.verifiedCards, [cardId]: v };
			else this.verified = v;
			sound.play('ping');
		} catch {
			this.verifyBusyUntil = 0;
		} finally {
			this.verifying = false;
		}
	}

	/** Fog: wiping a blurred zone costs a moment of answering time. */
	unfog(zoneId: Id) {
		if (this.unfogged.includes(zoneId) || !this.roundOpen) return;
		this.unfogged = [...this.unfogged, zoneId];
		this.fogBusyUntil = clock.serverNow() + FOG_COST_MS;
		sound.play('whoosh');
	}

	async askFriend() {
		const r = this.round;
		if (!r || this.asked || !this.roundOpen) return;
		try {
			const res = await this.call((c) => c.AskFriend(r.roundId));
			this.asked = res;
			sound.play('tap');
		} catch {
			this.toast(t.toasts.failed, 'bad');
		}
	}

	private onAskResolved(e: AskResolved) {
		if (this.askResults[e.askId]) return;
		this.askResults = { ...this.askResults, [e.askId]: e };
		if (e.sentIt === false) {
			this.toast(t.round.askNo(e.fromNick, e.pointsGained), 'good', 4200);
			sound.play('coin');
		} else if (e.sentIt === true) this.toast(t.round.askYes(e.fromNick), 'info', 4200);
		else this.toast(t.round.askNone(e.fromNick), 'info', 3600);
	}

	async respondAsk(askId: Id, sentIt: boolean) {
		this.answeredAsks.add(askId);
		this.asks = this.asks.filter((a) => a.askId !== askId);
		try {
			const res = await this.call((c) => c.RespondAsk(askId, sentIt));
			if (res.pointsGained > 0) {
				this.toast(t.askIncoming.thanks(res.pointsGained), 'good');
				sound.play('coin');
			}
		} catch {
			/* expired */
		}
	}

	dropAsk(askId: Id) {
		this.answeredAsks.add(askId);
		this.asks = this.asks.filter((a) => a.askId !== askId);
	}

	async openChest(slot: 0 | 1 | 2): Promise<ChestItem | null> {
		const ch = this.chest;
		if (!ch || ch.opening || ch.item) return null;
		this.chest = { ...ch, opening: true, slot };
		try {
			const [item] = await Promise.all([this.call((c) => c.OpenChest(ch.chestId, slot)), sleep(750)]);
			this.chest = { ...ch, opening: false, slot, item };
			sound.play('chest');
			return item;
		} catch {
			this.closedChests.add(ch.chestId);
			this.chest = null;
			return null;
		}
	}

	closeChest() {
		if (this.chest) this.closedChests.add(this.chest.chestId);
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
			if (err.code === 'notEnoughPoints') this.toast(t.toasts.notEnough, 'bad');
			else if (err.code === 'shopClosed') this.toast(t.toasts.shopClosed, 'bad');
			else this.toast(t.toasts.failed, 'bad');
			return false;
		}
	}

	// ───────────── probes ─────────────
	private onProbe(e: Probe) {
		if (this.actedProbes.has(e.probeId)) return;
		if (clock.isPast(e.expiresAt)) return;
		this.seenAt(e.probeId);
		const i = this.probes.findIndex((p) => p.probeId === e.probeId);
		if (i >= 0) this.probes[i] = e;
		else {
			this.probes = [...this.probes, e];
			sound.play(e.payload.kind === 'smsCode' ? 'ping' : 'whoosh');
		}
	}

	/** Exactly one call per probe (hard rule). Removing it first guarantees no double call from the UI. */
	async probeAction(probeId: Id, action: ProbeAction): Promise<Id | null> {
		if (this.actedProbes.has(probeId)) return null;
		this.actedProbes.add(probeId);
		const probe = this.probes.find((p) => p.probeId === probeId);
		this.probes = this.probes.filter((p) => p.probeId !== probeId);
		try {
			const res = await this.call((c) => c.ProbeAction(probeId, action));
			return res.askId;
		} catch (e) {
			// Paused: the server re-sends open probes on resume, so let it come back.
			if (toHubError(e).code === 'paused') {
				this.actedProbes.delete(probeId);
				if (probe) this.probes = [...this.probes, probe];
			}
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
		this.showHelp = true;
		if (this.helpSent) return;
		this.helpSent = true;
		try {
			await this.call((c) => c.HelpRequest());
		} catch {
			/* still show the help screen */
		}
	}

	setWrapped(i: number) {
		this.wrappedIndex = i;
		uiState.set(this.code, 'wrapped', String(i));
	}
}
