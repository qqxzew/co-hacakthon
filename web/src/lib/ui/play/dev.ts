/**
 * Dev-only URL triggers for /play/[code] (PUBLIC_MOCK only; imported lazily behind that flag, so a
 * production build never contains it). They drive the mock lesson to one state for inspection:
 *
 *   ?seek=quiz | kolo 3 | reveal | warm | ended | <ms>   jump the mock timeline
 *   ?hold                                                freeze the timeline after the seek
 *   ?probe=smsCode | boost | supportRestore | accountRisk | gift | crowdBonus | lag
 *   ?round=liveChat | bet | domain | team | blitz | var | tapFlag   start a fixture round now
 *   ?ended=correct | wrong | timeout                     end that round right away with this result
 *   ?ask                                                 incoming "Posílal jsi to?"
 *   ?shop                                                open the shop break
 *   ?lock                                                5 s wrong-streak lock
 *   ?reveal=small | hero                                 swap in another RevealPlayer fixture
 */
import type {
	Probe,
	RevealPlayer,
	RoundEndedPlayer,
	RoundKind,
	RoundStartedPlayer,
	ShopItem
} from '$lib/api/types';

const ROUND_FIXTURE: Record<RoundKind, string> = {
	tapFlag: 'round-started-player',
	liveChat: 'round-started-player-livechat',
	var: 'round-started-player-var',
	domain: 'round-started-player-domain',
	blitz: 'round-started-player-blitz',
	bet: 'round-started-player-bet',
	team: 'round-started-player-team'
};

const ENDED_FIXTURE: Record<RoundKind, string> = {
	tapFlag: 'round-ended-player',
	liveChat: 'round-ended-player-timeout',
	var: 'round-ended-player-var',
	domain: 'round-ended-player-timeout',
	blitz: 'round-ended-player-blitz',
	bet: 'round-ended-player-timeout',
	team: 'round-ended-player-team'
};

const wait = (ms: number) => new Promise((r) => setTimeout(r, ms));

export async function runDevTriggers(params: URLSearchParams) {
	const keys = ['seek', 'hold', 'probe', 'round', 'ask', 'shop', 'lock', 'reveal'];
	if (!keys.some((k) => params.has(k))) return;

	const [{ mockLesson }, { fireProbe }, { fixture, shiftTimes }] = await Promise.all([
		import('$lib/api/mock/lesson'),
		import('$lib/api/mock/game-client.mock'),
		import('$lib/api/mock/fixtures')
	]);
	const lesson = mockLesson('player');
	await wait(250);

	const seek = params.get('seek');
	const reveal = params.get('reveal');
	if (reveal && !seek) lesson.seekLabel('reveal');
	if (seek) {
		if (/^\d+$/.test(seek)) lesson.jump(Number(seek));
		else lesson.seekLabel(seek);
	}
	const round = params.get('round') as RoundKind | null;
	if ((round || params.has('shop') || params.has('lock')) && !seek) lesson.seekLabel('quiz');
	if (params.has('hold') || round || params.has('shop')) lesson.hold();

	if (round && ROUND_FIXTURE[round]) {
		const r = fixture<RoundStartedPlayer>(ROUND_FIXTURE[round]);
		const now = Date.now();
		const span = Date.parse(r.endsAt) - Date.parse(r.unlockAt);
		const shifted = shiftTimes(r, now + 1500 - Date.parse(r.unlockAt));
		shifted.roundId = `dev-${round}-${now.toString(36)}`;
		shifted.endsAt = new Date(now + 1500 + Math.max(span, 8000)).toISOString();
		lesson.emit('RoundStartedPlayer', shifted);
		const ended = params.get('ended');
		if (ended) {
			await wait(400);
			const e = fixture<RoundEndedPlayer>(ENDED_FIXTURE[round]);
			e.roundId = shifted.roundId;
			e.result = ended as RoundEndedPlayer['result'];
			if (ended !== 'correct') {
				e.chest = null;
				if (round !== 'blitz') e.pointsGained = 0;
			}
			if (ended === 'correct' && e.pointsGained === 0) e.pointsGained = 900;
			lesson.emit('RoundEndedPlayer', e);
		}
	}

	if (params.has('shop')) {
		const items: ShopItem[] = [
			{ itemId: 'cheapVerify', price: 200, name: 'Levnější ověření' },
			{ itemId: 'shield', price: 300, name: 'Štít' },
			{ itemId: 'x2', price: 400, name: 'Dvojnásobek' }
		];
		lesson.emit('ShopOpened', { items, endsAt: new Date(Date.now() + 30_000).toISOString() });
	}

	if (params.has('lock'))
		lesson.emit('Locked', { until: new Date(Date.now() + 5000).toISOString(), reason: 'wrongStreak' });

	if (params.has('ask')) {
		await wait(300);
		lesson.emit('AskRequest', {
			askId: `dev-ask-${Date.now().toString(36)}`,
			fromNick: 'Rychlý Tapír',
			quote: 'Posílám ti dárek 🎁 Skin Zlaté brýle, jen klikni na Přijmout',
			expiresAt: new Date(Date.now() + 20_000).toISOString()
		});
	}

	const probe = params.get('probe') as Probe['payload']['kind'] | null;
	if (probe) {
		await wait(500);
		fireProbe(lesson, probe);
	}

	if (reveal === 'small' || reveal === 'hero') {
		// The timeline's own RevealPlayer comes 3 s after the phase change; replace it after that.
		await wait(3300 / lesson.speed + 200);
		lesson.emit('RevealPlayer', fixture<RevealPlayer>(`reveal-player-${reveal}`));
	}
}
