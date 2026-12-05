/**
 * Mock GameClient: answers hub calls from mock-lesson.json `responses` and streams its timeline.
 * Behaves like the server where the UI can notice: errors use HubErrorCode, Join is followed by a
 * resync, gates wait for the teacher, Answer is final for domain/bet/blitz.
 */
import { HubError } from '../errors';
import type { ConnectionStatus, GameClient, HostClient, PlayerClient } from '../game-client';
import type {
	Answer,
	AvatarChoice,
	ChestItem,
	Emoji,
	Id,
	JoinRequest,
	Probe,
	ProbeAction,
	RoundStartedPlayer,
	ShopItem,
	ShopItemId,
	World
} from '../types';
import { fixture, materialize } from './fixtures';
import { mockLesson, type MockLesson, type Role } from './lesson';

const wait = (ms: number) => new Promise((r) => setTimeout(r, ms));
const latency = () => wait(60 + Math.random() * 90);

function baseConnection(lesson: MockLesson, role: Role) {
	const handlers = new Map<string, Set<(...a: unknown[]) => void>>();
	const status = new Set<(s: ConnectionStatus, r: boolean) => void>();
	const off = lesson.on((event, payload) => {
		const set = handlers.get(event);
		if (!set) return;
		for (const h of set) {
			if (payload === null || payload === undefined) h();
			else h(payload);
		}
	});
	return {
		on(event: string, handler: (...a: unknown[]) => void) {
			if (!handlers.has(event)) handlers.set(event, new Set());
			handlers.get(event)!.add(handler);
			return () => handlers.get(event)?.delete(handler);
		},
		onStatus(cb: (s: ConnectionStatus, r: boolean) => void) {
			status.add(cb);
			return () => status.delete(cb);
		},
		async start() {
			status.forEach((cb) => cb('connecting', false));
			await wait(120);
			status.forEach((cb) => cb('connected', false));
		},
		async stop() {
			off();
			status.forEach((cb) => cb('disconnected', false));
			void role;
		}
	};
}

function playerClient(code: string): PlayerClient {
	const lesson = mockLesson('player');
	const conn = baseConnection(lesson, 'player');
	let rerolls = 0;
	let chests = 0;
	let joined = false;
	let kicked = false;
	let currentRound: RoundStartedPlayer | null = null;
	let shopItems: ShopItem[] = [];
	let shopOpen = false;
	let total = 0;
	const inventory = { shields: 0, x2: 0, cheapVerify: false };
	const finalAnswers = new Set<Id>();
	const answeredProbes = new Set<Id>();

	lesson.on((event, payload) => {
		if (event === 'RoundStartedPlayer') currentRound = payload as RoundStartedPlayer;
		if (event === 'RoundEndedPlayer') total = (payload as { total: number }).total;
		if (event === 'ShopOpened') {
			shopItems = (payload as { items: ShopItem[] }).items;
			shopOpen = true;
		}
		if (event === 'ShopClosed') shopOpen = false;
		if (event === 'Inventory') Object.assign(inventory, payload);
		if (event === 'Kicked') kicked = true;
	});

	const guard = () => {
		if (kicked) throw new HubError('invalid');
		if (!joined) throw new HubError('invalid');
		if (lesson.paused) throw new HubError('paused');
	};

	return {
		...conn,
		async Join(req: JoinRequest) {
			await latency();
			if (!/^[A-HJ-NP-Z2-9]{6}$/.test(req.code)) throw new HubError('roomNotFound');
			if (req.code === 'ZZZZZZ') throw new HubError('roomEnded');
			if (req.code === 'XXXXXX') throw new HubError('notAccepting');
			if (req.teacherToken !== null && req.teacherToken.length < 4) throw new HubError('badToken');
			void code;
			const resumed = lesson.willResume;
			const res = lesson.response<import('../types').JoinResult>(resumed ? 'Join.resumed' : 'Join');
			if (req.teacherToken) {
				res.isTeacher = true;
				res.player = {
					playerId: 'p4',
					nick: 'Turbo Jezevec',
					avatar: { kind: 'animal', id: 'badger' },
					cosmetics: []
				};
			}
			joined = true;
			// Resync after Join: the server re-sends current state as events.
			setTimeout(() => lesson.start(), 0);
			return res;
		},
		async RerollNick() {
			await latency();
			guard();
			const list = lesson.lesson.responses['RerollNick'] as { nick: string; rerollsLeft: number }[];
			if (rerolls >= list.length) throw new HubError('noRerollsLeft');
			return structuredClone(list[rerolls++]);
		},
		async SetAvatar(choice: AvatarChoice) {
			await latency();
			guard();
			if (choice.kind === 'photo')
				return lesson.response<{ avatar: { kind: 'skin'; id: string } }>('SetAvatar.photo');
			return { avatar: { kind: choice.kind, id: choice.id } };
		},
		async SetWorlds(worlds: World[]) {
			await latency();
			guard();
			if (!Array.isArray(worlds)) throw new HubError('invalid');
			// End of onboarding. Alone in the browser (no host tab), the lesson starts a moment later.
			if (!lesson.synced) setTimeout(() => lesson.openGate('video'), 2500 / lesson.speed);
		},
		async Answer(roundId: Id, answer: Answer) {
			await latency();
			guard();
			if (!currentRound || currentRound.roundId !== roundId) throw new HubError('roundOver');
			const now = Date.now();
			if (now > Date.parse(currentRound.endsAt)) throw new HubError('roundOver');
			if (now < Date.parse(currentRound.unlockAt)) throw new HubError('notUnlocked');
			if (finalAnswers.has(roundId)) throw new HubError('alreadyAnswered');
			const isFinal = ['domain', 'bet', 'blitz'].includes(currentRound.kind);
			if (
				answer.kind === 'bet' &&
				(answer.percent < 0 || answer.percent > 100 || !Number.isInteger(answer.percent))
			)
				throw new HubError('invalid');
			if (isFinal) finalAnswers.add(roundId);
			return lesson.response<{ final: boolean }>(isFinal ? 'Answer.final' : 'Answer');
		},
		async Verify(roundId: Id, cardId: Id | null) {
			await latency();
			guard();
			if (!currentRound || currentRound.roundId !== roundId) throw new HubError('roundOver');
			return lesson.response<{ realSender: string; hint: string | null }>(cardId ? 'Verify.blitz' : 'Verify');
		},
		async AskFriend(roundId: Id) {
			await latency();
			guard();
			if (!currentRound || currentRound.roundId !== roundId) throw new HubError('roundOver');
			const res = lesson.response<{ askId: Id }>('AskFriend');
			setTimeout(
				() =>
					lesson.emit('AskResolved', {
						askId: res.askId,
						fromNick: 'Rychlý Tapír',
						sentIt: false,
						pointsGained: 150
					}),
				3500 / lesson.speed
			);
			return res;
		},
		async RespondAsk(_askId: Id, _sentIt: boolean) {
			await latency();
			guard();
			return lesson.response<{ pointsGained: number }>('RespondAsk');
		},
		async OpenChest(_chestId: Id, slot: 0 | 1 | 2) {
			await latency();
			guard();
			if (![0, 1, 2].includes(slot)) throw new HubError('invalid');
			const list = lesson.lesson.responses['OpenChest'] as ChestItem[];
			const item = structuredClone(list[chests++ % list.length]);
			if (item.item === 'probe') setTimeout(() => fireProbe(lesson, 'smsCode'), 900 / lesson.speed);
			if (item.item === 'shield') {
				inventory.shields++;
				lesson.emit('Inventory', { ...inventory });
			}
			if (item.item === 'x2') {
				inventory.x2++;
				lesson.emit('Inventory', { ...inventory });
			}
			return item;
		},
		async Buy(itemId: ShopItemId) {
			await latency();
			guard();
			if (!shopOpen) throw new HubError('shopClosed');
			const item = shopItems.find((i) => i.itemId === itemId);
			if (!item) throw new HubError('invalid');
			if (total < item.price) throw new HubError('notEnoughPoints');
			if (itemId === 'cheapVerify' && inventory.cheapVerify) throw new HubError('invalid');
			if (itemId === 'shield' && inventory.shields >= 2) throw new HubError('invalid');
			if (itemId === 'x2' && inventory.x2 >= 2) throw new HubError('invalid');
			total -= item.price;
			if (itemId === 'shield') inventory.shields++;
			if (itemId === 'x2') inventory.x2++;
			if (itemId === 'cheapVerify') inventory.cheapVerify = true;
			setTimeout(() => lesson.emit('Inventory', { ...inventory }), 50);
			return { total };
		},
		async ProbeAction(probeId: Id, action: ProbeAction) {
			await latency();
			guard();
			if (answeredProbes.has(probeId)) throw new HubError('expired');
			answeredProbes.add(probeId);
			lesson.forgetProbe(probeId);
			if (action === 'ask') return lesson.response<{ askId: Id | null }>('ProbeAction.gift.ask');
			return lesson.response<{ askId: Id | null }>('ProbeAction');
		},
		async React(emoji: Emoji) {
			lesson.post({ type: 'react', emoji });
		},
		async HelpRequest() {
			await latency();
		}
	} as PlayerClient;
}

function hostClient(_code: string): HostClient {
	const lesson = mockLesson('host');
	const conn = baseConnection(lesson, 'host');
	let joined = false;
	let phase = 'lobby';
	lesson.on((event, payload) => {
		if (event === 'PhaseChanged') phase = (payload as { phase: string }).phase;
	});
	const need = (...phases: string[]) => {
		if (!joined) throw new HubError('invalid');
		if (phase === 'ended') throw new HubError('roomEnded');
		if (phases.length && !phases.includes(phase)) throw new HubError('wrongPhase');
	};
	const notPaused = () => {
		if (lesson.paused) throw new HubError('paused');
	};

	return {
		...conn,
		async HostJoin(code: string, hostToken: string) {
			await latency();
			if (!/^[A-HJ-NP-Z2-9]{6}$/.test(code)) throw new HubError('roomNotFound');
			if (code === 'ZZZZZZ') throw new HubError('roomEnded');
			if (!hostToken) throw new HubError('badToken');
			joined = true;
			const res = lesson.response<import('../types').HostState>(
				lesson.willResume ? 'HostJoin.resync' : 'HostJoin'
			);
			res.code = code;
			setTimeout(() => lesson.start(), 0);
			return res;
		},
		async StartVideo() {
			await latency();
			need('lobby');
			notPaused();
			lesson.openGate('video');
		},
		async StartQuiz() {
			await latency();
			need('video');
			notPaused();
			lesson.openGate('quiz');
		},
		async Pause() {
			await latency();
			need('quiz');
			lesson.pause();
		},
		async Resume() {
			await latency();
			need('quiz');
			lesson.resume();
		},
		async SkipRound() {
			await latency();
			need('quiz');
			notPaused();
			const next = lesson.nextAfter('RoundStartedHost');
			const reveal = lesson.phaseAt('reveal');
			lesson.jump(next ?? reveal ?? lesson.V);
		},
		async RevealNow() {
			await latency();
			need('quiz');
			notPaused();
			const at = lesson.phaseAt('reveal');
			if (at !== undefined) lesson.jump(at);
		},
		async StartWarm() {
			await latency();
			need('reveal');
			notPaused();
			const at = lesson.phaseAt('warm');
			if (at !== undefined) lesson.jump(at);
		},
		async Kick(playerId: Id) {
			await latency();
			need();
			lesson.emit('PlayerLeft', { playerId });
			lesson.post({ type: 'kick', playerId });
		},
		async EndLesson() {
			await latency();
			need();
			const at = lesson.phaseAt('ended');
			if (at !== undefined) lesson.jump(at);
		}
	} as HostClient;
}

/** Dev panel: fire any probe kind now. */
export function fireProbe(lesson: MockLesson, kind: Probe['payload']['kind']) {
	const name = `probe-${kind.toLowerCase()}`;
	const now = Date.now();
	const probe = materialize(fixture<Probe>(name), now, lesson.speed);
	const p = probe.payload;
	const durationMs =
		p.kind === 'lag'
			? p.spinnerMs + p.autoResumeAfterMs + 5000 / lesson.speed
			: p.kind === 'crowdBonus'
				? p.countdownSec * 1000
				: 25_000 / lesson.speed;
	probe.probeId = `${probe.probeId}-${now.toString(36)}`;
	probe.expiresAt = new Date(now + durationMs).toISOString();
	lesson.emit('Probe', probe);
}

export function createMockGameClient(): GameClient {
	return { player: playerClient, host: hostClient };
}
