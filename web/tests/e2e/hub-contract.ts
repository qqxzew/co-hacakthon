/**
 * Hand-written runtime checks for the SignalR payloads in contracts/realtime.ts, plus a per-page hub
 * frame logger. Used by real.spec.ts (the suite that runs against the live backend).
 *
 * Conventions checked on every payload (realtime.ts header):
 * - `field?: T` → the key is omitted when not set (null is a violation);
 * - `field: T | null` → the key is always present;
 * - `Iso` → UTC with milliseconds ("2026-12-05T09:15:40.000Z");
 * - `Int` → an integer.
 * Keys the contract doesn't know are reported too, so a server ahead of the contract shows up.
 */
import type { Page } from '@playwright/test';

type Check = (v: unknown, path: string, out: string[]) => void;

const ISO = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$/;
const typeOf = (v: unknown) => (v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v);
const show = (v: unknown) => JSON.stringify(v)?.slice(0, 80);

export const str: Check = (v, p, o) =>
	void (typeof v !== 'string' && o.push(`${p}: expected string, got ${show(v)}`));
export const bool: Check = (v, p, o) =>
	void (typeof v !== 'boolean' && o.push(`${p}: expected boolean, got ${show(v)}`));
export const num: Check = (v, p, o) =>
	void (typeof v !== 'number' && o.push(`${p}: expected number, got ${show(v)}`));
export const int: Check = (v, p, o) =>
	void (!Number.isInteger(v) && o.push(`${p}: expected Int, got ${show(v)}`));
export const iso: Check = (v, p, o) =>
	void ((typeof v !== 'string' || !ISO.test(v)) && o.push(`${p}: expected Iso (UTC, ms), got ${show(v)}`));
export const lit =
	(...vals: unknown[]): Check =>
	(v, p, o) =>
		void (!vals.includes(v) && o.push(`${p}: expected one of ${vals.join('|')}, got ${show(v)}`));
export const nul =
	(c: Check): Check =>
	(v, p, o) =>
		void (v !== null && c(v, p, o));
export const arr =
	(c: Check): Check =>
	(v, p, o) => {
		if (!Array.isArray(v)) return void o.push(`${p}: expected array, got ${typeOf(v)}`);
		v.forEach((x, i) => c(x, `${p}[${i}]`, o));
	};
export const rec =
	(c: Check, keys?: readonly string[]): Check =>
	(v, p, o) => {
		if (typeOf(v) !== 'object') return void o.push(`${p}: expected record, got ${typeOf(v)}`);
		for (const [k, x] of Object.entries(v as object)) {
			if (keys && !keys.includes(k)) o.push(`${p}: unexpected key "${k}"`);
			c(x, `${p}.${k}`, o);
		}
	};
export const obj =
	(req: Record<string, Check>, opt: Record<string, Check> = {}): Check =>
	(v, p, o) => {
		if (typeOf(v) !== 'object') return void o.push(`${p}: expected object, got ${typeOf(v)}`);
		const x = v as Record<string, unknown>;
		for (const [k, c] of Object.entries(req)) {
			if (!(k in x)) o.push(`${p}.${k}: missing (required key)`);
			else c(x[k], `${p}.${k}`, o);
		}
		for (const [k, c] of Object.entries(opt)) {
			if (!(k in x)) continue;
			if (x[k] === null) o.push(`${p}.${k}: null on an optional key (contract: omit the key)`);
			else c(x[k], `${p}.${k}`, o);
		}
		for (const k of Object.keys(x)) if (!(k in req) && !(k in opt)) o.push(`${p}.${k}: key not in contract`);
	};
export const disc =
	(key: string, map: Record<string, Record<string, Check>>): Check =>
	(v, p, o) => {
		const tag = (v as Record<string, unknown> | null)?.[key];
		const shape = typeof tag === 'string' ? map[tag] : undefined;
		if (!shape) return void o.push(`${p}.${key}: unknown variant ${show(tag)}`);
		obj({ [key]: lit(tag), ...shape })(v, p, o);
	};

// ───────── enums ─────────
const TEAMS = ['red', 'blue', 'green', 'yellow'] as const;
export const Phase = lit('lobby', 'video', 'quiz', 'reveal', 'warm', 'ended');
export const Trigger = lit('urgency', 'reward', 'authority', 'lossFear', 'friend', 'crowd');
export const World = lit('gaming', 'marketplace', 'social', 'family', 'easyMoney', 'sms');
const RoundKind = lit('tapFlag', 'liveChat', 'var', 'domain', 'blitz', 'bet', 'team');
const RoundMode = lit('common', 'personal');
const Modifier = lit('chaos', 'fog', 'streak', 'flip');
const TeamColor = lit(...TEAMS);
const Emoji = lit('😂', '💀', '🤨', '🔥');
const ProbeKind = lit(
	'photoUpload',
	'smsCode',
	'boost',
	'supportRestore',
	'accountRisk',
	'gift',
	'crowdBonus',
	'lag'
);
const ProbeActionK = lit('comply', 'dismiss', 'typed', 'ask', 'wait');
const RoundResult = lit('correct', 'wrong', 'timeout');
const ChainOutcome = lit('fell', 'resisted', 'verified', 'ignored');
const teamRec = rec(int, TEAMS);
export const HUB_ERROR_CODES = [
	'roomNotFound',
	'roomEnded',
	'notAccepting',
	'kicked',
	'badToken',
	'wrongPhase',
	'paused',
	'roundOver',
	'notUnlocked',
	'locked',
	'alreadyAnswered',
	'expired',
	'noRerollsLeft',
	'notEnoughPoints',
	'shopClosed',
	'rateLimited',
	'invalid'
];

// ───────── shapes ─────────
const Avatar = obj({ kind: lit('skin', 'animal'), id: str });
const playerPublic = { playerId: str, nick: str, avatar: Avatar, cosmetics: arr(str) };
const PlayerPublic = obj(playerPublic, { team: TeamColor });
const Zone = obj({ zoneId: str, text: str }, { kind: lit('text', 'link', 'button', 'image') });
const ScenarioItem = obj(
	{ itemId: str, from: lit('them', 'me', 'system'), parts: arr(Zone) },
	{ delayMs: int }
);
const Scenario = obj(
	{
		scenarioId: str,
		world: World,
		channel: lit('chat', 'sms', 'email', 'web', 'notification'),
		sender: obj({ name: str }, { handle: str, verified: bool, looksLikeClassmate: bool }),
		items: arr(ScenarioItem)
	},
	{ brand: str }
);
const Option = obj({ optionId: str, text: str });
const RoundContent = disc('kind', {
	tapFlag: { scenario: Scenario },
	liveChat: { scenario: Scenario, replies: arr(Option) },
	var: { scenario: Scenario },
	domain: { prompt: str, options: arr(Option) },
	blitz: { cards: arr(obj({ cardId: str, scenario: Scenario })) },
	bet: { scenario: Scenario, options: arr(Option) },
	team: { scenario: Scenario, options: arr(Option) }
});
const roundCommon = {
	roundId: str,
	index: int,
	total: int,
	kind: RoundKind,
	mode: RoundMode,
	modifiers: arr(Modifier),
	secretLabel: bool,
	unlockAt: iso,
	endsAt: iso
};
const RoundStartedHost = obj({ ...roundCommon, content: nul(RoundContent), teams: nul(teamRec) });
const RoundStartedPlayer = obj({
	...roundCommon,
	content: RoundContent,
	card: nul(obj({ label: str, multiplier: int })),
	team: nul(TeamColor),
	canVerify: bool,
	verifyCostMs: int,
	answered: bool
});
const Breakdown = obj({ trick: Trigger, lines: arr(str) });
const ended = {
	roundId: str,
	flagZoneIds: arr(str),
	correctOptionId: nul(str),
	correctItemId: nul(str),
	fakeCardIds: nul(arr(str)),
	teamScores: nul(teamRec)
};
const RoundEndedHost = obj(
	{
		...ended,
		answered: int,
		players: int,
		heatmap: nul(rec(int)),
		stopCounts: nul(rec(int)),
		optionCounts: nul(rec(int)),
		breakdown: nul(Breakdown)
	},
	// v1.3 (contracts/CHANGELOG.md): blitz rounds only
	{ blitzCounts: nul(rec(obj({ fake: int, real: int }))) }
);
const RoundEndedPlayer = obj({
	...ended,
	result: RoundResult,
	cardResults: nul(rec(bool)),
	pointsGained: int,
	total: int,
	rank: int,
	chest: nul(obj({ chestId: str }))
});
const LeaderboardEntry = obj({ ...playerPublic, score: int, rank: int }, { team: TeamColor });
const Leaderboard = obj({ entries: arr(LeaderboardEntry) }, { teams: teamRec });
export const ChestItem = disc('item', {
	coins: { amount: int },
	x2: {},
	shield: {},
	take: { amount: int, fromNick: str },
	swap: { withNick: str },
	probe: {}
});
const ShopItem = obj({ itemId: lit('cheapVerify', 'shield', 'x2'), price: int, name: str });
const Inventory = obj({ shields: int, x2: int, cheapVerify: bool });
const AskRequest = obj({ askId: str, fromNick: str, quote: str, expiresAt: iso });
const AskResolved = obj({ askId: str, fromNick: str, sentIt: nul(bool), pointsGained: int });
const ProbePayload = disc('kind', {
	smsCode: { smsSender: str, smsText: str, prompt: str },
	boost: { title: str, domain: str, seconds: int },
	supportRestore: { from: str, text: str, cta: str },
	accountRisk: { from: str, text: str, cta: str },
	gift: { fromNick: str, giftName: str },
	crowdBonus: { text: str, countdownSec: int },
	lag: { spinnerMs: int, loginBrand: str, domain: str, autoResumeAfterMs: int }
});
const Probe = obj({ probeId: str, expiresAt: iso, payload: ProbePayload });
const RevealHost = obj({
	messagesCount: int,
	counters: arr(obj({ label: str, share: nul(num) })),
	stats: arr(obj({ value: str, label: str, sourceUrl: str })),
	teacherCaught: nul(obj({ nick: str, fell: int })),
	pointsReturned: nul(int),
	bonusPerProbe: int,
	podium: arr(LeaderboardEntry),
	heroes: arr(obj({ nick: str, badge: str }))
});
const ChainStep = obj({ at: iso, probeKind: ProbeKind, outcome: ChainOutcome, text: str, context: nul(str) });
const RevealPlayer = obj({
	chain: arr(ChainStep),
	mainTrick: nul(obj({ trigger: Trigger, label: str, classShare: nul(num) })),
	lookalike: nul(obj({ original: str, fake: str })),
	sameTrick: arr(obj({ world: World, title: str, preview: str })),
	pointsReturned: int,
	finalScore: int,
	finalRank: int,
	badges: arr(str),
	closingLine: str
});
const JoinResult = obj({
	player: PlayerPublic,
	rerollsLeft: int,
	worlds: arr(World),
	phase: Phase,
	phaseEndsAt: nul(iso),
	paused: bool,
	serverNow: iso,
	rules: str,
	resumed: bool,
	isTeacher: bool,
	sound: bool,
	photoTile: bool
});
const HostState = obj({
	code: str,
	phase: Phase,
	phaseEndsAt: nul(iso),
	paused: bool,
	videoUrl: nul(str),
	serverNow: iso,
	players: arr(PlayerPublic),
	settings: obj({ grade: lit(7, 8, 9), quizMinutes: int, trapsEnabled: bool, sound: bool })
});
const PhaseChanged = obj({ phase: Phase, endsAt: nul(iso) }, { videoUrl: str });
const none: Check = (v, p, o) =>
	void (v !== undefined && o.push(`${p}: expected no argument, got ${show(v)}`));
const voidResult: Check = (v, p, o) =>
	void (v !== undefined && v !== null && o.push(`${p}: expected void, got ${show(v)}`));

/** Server → client events, per role. */
export const EVENTS: Record<'host' | 'player', Record<string, Check>> = {
	host: {
		PlayerJoined: PlayerPublic,
		PlayerLeft: obj({ playerId: str }),
		PlayerUpdated: PlayerPublic,
		PhaseChanged,
		RoundStartedHost,
		AnswerCount: obj({ roundId: str, answered: int, players: int }),
		RoundEndedHost,
		Leaderboard,
		ShopOpened: obj({ endsAt: iso }),
		ShopClosed: none,
		EmojiBurst: obj({ emoji: Emoji, count: int }),
		RevealHost,
		Paused: obj({ paused: bool })
	},
	player: {
		PhaseChanged,
		RoundStartedPlayer,
		RoundEndedPlayer,
		Leaderboard,
		ShopOpened: obj({ items: arr(ShopItem), endsAt: iso }),
		ShopClosed: none,
		Inventory,
		Probe,
		ProbeClosed: obj({ probeId: str }),
		AskRequest,
		AskResolved,
		Locked: obj({ until: iso, reason: lit('wrongStreak') }),
		RevealPlayer,
		Kicked: none,
		Paused: obj({ paused: bool })
	}
};

/** Hub method → result shape. */
export const RESULTS: Record<string, Check> = {
	Join: JoinResult,
	RerollNick: obj({ nick: str, rerollsLeft: int }),
	SetAvatar: obj({ avatar: Avatar }),
	SetWorlds: voidResult,
	Answer: obj({ final: bool }),
	Verify: obj({ realSender: str, hint: nul(str) }),
	AskFriend: obj({ askId: str }),
	RespondAsk: obj({ pointsGained: int }),
	OpenChest: ChestItem,
	Buy: obj({ total: int }),
	ProbeAction: obj({ askId: nul(str) }),
	React: voidResult,
	HelpRequest: voidResult,
	HostJoin: HostState,
	StartVideo: voidResult,
	StartQuiz: voidResult,
	Pause: voidResult,
	Resume: voidResult,
	SkipRound: voidResult,
	RevealNow: voidResult,
	StartWarm: voidResult,
	Kick: voidResult,
	EndLesson: voidResult
};

const Answer = disc('kind', {
	tap: { zoneId: str },
	option: { optionId: str },
	stop: { itemId: str },
	swipe: { marks: arr(obj({ cardId: str, fake: bool })) },
	bet: { optionId: str, percent: int }
});
/** Client → server arguments that carry data (the rest are ids or nothing). */
export const ARGS: Record<string, Check[]> = {
	Join: [obj({ code: str, sessionId: str, teacherToken: nul(str) })],
	Answer: [str, Answer],
	Verify: [str, nul(str)],
	ProbeAction: [str, ProbeActionK],
	OpenChest: [str, lit(0, 1, 2)],
	RespondAsk: [str, bool],
	React: [Emoji]
};

export function check(c: Check, v: unknown, path: string): string[] {
	const out: string[] = [];
	c(v, path, out);
	return out;
}

// ───────── hub frame log ─────────
export interface HubMsg {
	type?: number;
	target?: string;
	arguments?: unknown[];
	invocationId?: string;
	result?: unknown;
	error?: string;
}
export interface Frame {
	t: number;
	dir: 'in' | 'out';
	ws: number;
	msg: HubMsg;
}
export interface Call {
	t: number;
	ws: number;
	target: string;
	args: unknown[];
	/** undefined while pending */
	done?: { t: number; ok: boolean; result?: unknown; error?: string };
}

/**
 * Logs every SignalR message of one page (all its websockets, reloads included), validates each
 * event, call argument and call result against the contract, and pairs calls with completions.
 */
export class HubLog {
	frames: Frame[] = [];
	calls: Call[] = [];
	private seq = 0;
	private byId = new Map<string, Call>();

	constructor(
		page: Page,
		readonly label: string,
		readonly role: 'host' | 'player',
		readonly issue: (where: string, msg: string) => void
	) {
		page.on('websocket', (ws) => {
			if (!ws.url().includes('/hub/game')) return;
			const id = ++this.seq;
			ws.on('framesent', (f) => this.ingest(id, 'out', f.payload));
			ws.on('framereceived', (f) => this.ingest(id, 'in', f.payload));
		});
	}

	private ingest(ws: number, dir: 'in' | 'out', payload: string | Buffer) {
		const text = typeof payload === 'string' ? payload : payload.toString('utf8');
		for (const part of text.split('\x1e')) {
			if (!part.trim()) continue;
			let msg: HubMsg;
			try {
				msg = JSON.parse(part);
			} catch {
				this.issue(this.label, `unparseable hub frame (${dir}): ${part.slice(0, 80)}`);
				continue;
			}
			if (msg.type === undefined || msg.type === 6) continue; // handshake, ping
			const f: Frame = { t: Date.now(), dir, ws, msg };
			this.frames.push(f);
			this.validate(f);
		}
	}

	private validate(f: Frame) {
		const m = f.msg;
		if (f.dir === 'in' && m.type === 1 && m.target) {
			const c = EVENTS[this.role][m.target];
			if (!c)
				return void this.issue(this.label, `event "${m.target}" is not a ${this.role} event in realtime.ts`);
			const args = m.arguments ?? [];
			if (args.length > 1) this.issue(this.label, `${m.target}: ${args.length} arguments (contract: ≤ 1)`);
			for (const e of check(c, args[0], m.target)) this.issue(this.label, e);
		} else if (f.dir === 'out' && m.type === 1 && m.target) {
			const call: Call = { t: f.t, ws: f.ws, target: m.target, args: m.arguments ?? [] };
			this.calls.push(call);
			if (m.invocationId !== undefined) this.byId.set(`${f.ws}:${m.invocationId}`, call);
			const shapes = ARGS[m.target];
			if (shapes)
				shapes.forEach((c, i) =>
					check(c, call.args[i], `${m.target}(arg${i})`).forEach((e) =>
						this.issue(this.label, `client sent ${e}`)
					)
				);
		} else if (f.dir === 'in' && m.type === 3) {
			const call = this.byId.get(`${f.ws}:${m.invocationId}`);
			if (!call) return;
			call.done = { t: f.t, ok: !m.error, result: m.result, error: m.error };
			if (m.error) {
				const code =
					/HubException:\s*([A-Za-z]+)\s*$/.exec(m.error)?.[1] ?? m.error.trim().split(/\s+/).pop();
				if (!code || !HUB_ERROR_CODES.includes(code))
					this.issue(
						this.label,
						`${call.target} rejected with a message that is not a HubErrorCode: ${m.error}`
					);
			} else {
				const c = RESULTS[call.target];
				if (c) for (const e of check(c, m.result, `${call.target}() result`)) this.issue(this.label, e);
			}
		} else if (f.dir === 'in' && m.type === 7) {
			this.issue(this.label, `hub Close message: ${JSON.stringify(m).slice(0, 200)}`);
		}
	}

	/** Payloads of one event, oldest first. */
	events<T = Record<string, unknown>>(target: string): { t: number; p: T }[] {
		return this.frames
			.filter((f) => f.dir === 'in' && f.msg.type === 1 && f.msg.target === target)
			.map((f) => ({ t: f.t, p: (f.msg.arguments ?? [])[0] as T }));
	}
	last<T = Record<string, unknown>>(target: string): T | undefined {
		const e = this.events<T>(target);
		return e.length ? e[e.length - 1].p : undefined;
	}
	callsTo(target: string): Call[] {
		return this.calls.filter((c) => c.target === target);
	}
	/** Error code of a rejected call, or null. */
	static code(c: Call): string | null {
		const e = c.done?.error;
		if (!e) return null;
		return /HubException:\s*([A-Za-z]+)\s*$/.exec(e)?.[1] ?? e.trim().split(/\s+/).pop() ?? 'invalid';
	}
	/** The phase as the server last told this page (PhaseChanged or the Join/HostJoin result). */
	phase(): string | undefined {
		let best: { t: number; ph: string } | undefined;
		for (const e of this.events<{ phase: string }>('PhaseChanged')) best = { t: e.t, ph: e.p.phase };
		for (const c of this.calls)
			if ((c.target === 'Join' || c.target === 'HostJoin') && c.done?.ok) {
				const ph = (c.done.result as { phase: string }).phase;
				if (!best || c.done.t > best.t) best = { t: c.done.t, ph };
			}
		return best?.ph;
	}
}
