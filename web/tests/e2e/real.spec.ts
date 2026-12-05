/**
 * One full lesson against the REAL backend (no mocks): the teacher creates a room on /start, 11
 * students and the teacher's phone join from separate tabs of one browser context (each tab has its
 * own sessionStorage), one student is kicked, and the class plays the whole quiz with bots that answer
 * some rounds right, some wrong and let some time out, verify, ask, open chests, shop and fall for or
 * resist the probes. Then reveal, warm-down, EndLesson and the report.
 *
 * Runs only with E2E_REAL=1, against a dev server with PUBLIC_MOCK=false that proxies /api and /hub.
 * The page origin must be in the backend's Cors__Origins (the hub refuses WebSockets from any other
 * Origin with 403, even through the same-origin proxy), e.g. http://localhost:3000 or :5173:
 *   pnpm exec vite dev --port 3000 --strictPort
 *   E2E_REAL=1 E2E_BASE_URL=http://localhost:3000 pnpm exec playwright test real.spec.ts
 * E2E_REAL_DUMP=<dir> writes every page's hub frames and the issue list there.
 *
 * Every hub message is logged and validated against contracts/realtime.ts (hub-contract.ts). Contract
 * violations, client errors and UI/server disagreements are collected while the lesson runs and
 * asserted at the end, so one bug doesn't hide the rest of the lesson.
 */
import { expect, test, type BrowserContext, type Locator, type Page } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { host as hostCopy } from '../../src/lib/i18n/cs/host';
import { play as playCopy } from '../../src/lib/i18n/cs/play';
import { HubLog } from './hub-contract';
import { watch, type PageWatch } from './helpers';

const REAL = !!process.env.E2E_REAL;
const DUMP = process.env.E2E_REAL_DUMP;
const PHONE = { width: 360, height: 780 };
const PROJECTOR = { width: 1440, height: 900 };
const STUDENTS = 11; // one gets kicked → 10 students, enough for the class numbers (≥ 10)
const QUIZ_MINUTES = 10;

// Types from the contract, for reading frames.
import type {
	AskRequest,
	Leaderboard,
	Probe,
	RevealHost,
	RevealPlayer,
	RoundEndedHost,
	RoundEndedPlayer,
	RoundStartedHost,
	RoundStartedPlayer
} from '../../../contracts/realtime';

interface Issue {
	where: string;
	msg: string;
}
const issues: Issue[] = [];
const seen = new Set<string>();
function issue(where: string, msg: string) {
	const key = `${where}|${msg}`;
	if (seen.has(key)) return;
	seen.add(key);
	issues.push({ where, msg });
	console.log(`[issue] ${where}: ${msg}`);
}
/** Same message from many pages counts once (keyed without the page label). */
function classIssue(msg: string) {
	issue('class', msg);
}

interface Phone {
	label: string;
	page: Page;
	hub: HubLog;
	watch: PageWatch;
	idx: number;
	teacher: boolean;
	kicked?: boolean;
	nick?: string;
	/** Bot bookkeeping */
	probeOrdinal: number;
	handledProbes: Set<string>;
	checkedResults: Set<string>;
	askedRounds: Set<string>;
	shopsSeen: Set<string>;
	chestsDone: Set<string>;
	asksDone: Set<string>;
	typedDigits: string[];
	busyUntil: number;
}

let context: BrowserContext;
let host: Page;
let hostHub: HubLog;
let hostWatch: PageWatch;
let code = '';
let hostTokenValue = '';
let teacherTokenValue = '';
const phones: Phone[] = [];
const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));
const students = () => phones.filter((p) => !p.teacher && !p.kicked);
const active = () => phones.filter((p) => !p.kicked);

function newPhone(page: Page, label: string, idx: number, teacher: boolean): Phone {
	const ph: Phone = {
		label,
		page,
		idx,
		teacher,
		hub: new HubLog(page, label, 'player', issue),
		watch: watch(page, label),
		probeOrdinal: 0,
		handledProbes: new Set(),
		checkedResults: new Set(),
		askedRounds: new Set(),
		shopsSeen: new Set(),
		chestsDone: new Set(),
		asksDone: new Set(),
		typedDigits: [],
		busyUntil: 0
	};
	page.on('filechooser', () => issue(label, 'a file chooser opened (hard rule 3)'));
	return ph;
}

const label = (page: Page, text: string) =>
	page.locator('p', { hasText: new RegExp(`^${text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`) });

async function noPoliceYet(page: Page, where: string) {
	// Scenario content (.sv) is a scam message and may impersonate the police on purpose; only app chrome counts.
	const text = await page
		.evaluate(() => {
			const clone = document.body.cloneNode(true) as HTMLElement;
			clone.querySelectorAll('.sv, script, style').forEach((el) => el.remove());
			return clone.innerText || clone.textContent || '';
		})
		.catch(() => '');
	const m = text.match(/.{0,40}(Polici[ieí] ČR|PČR).{0,40}/);
	if (m) issue(where, `police brand visible before the reveal: "${m[0]}"`);
}

async function checkNoTextFields(page: Page, where: string) {
	const found = await page
		.evaluate(() =>
			Array.from(
				document.querySelectorAll('input, textarea, form, [contenteditable]:not([contenteditable="false"])')
			).map((el) => el.outerHTML.slice(0, 100))
		)
		.catch(() => [] as string[]);
	for (const f of found) issue(where, `text field in a probe (hard rule 2): ${f}`);
}

// ───────────────────────── bots ─────────────────────────

type Choice = 'timeout' | 'first' | 'last' | 'mid' | 'verifyFirst';
/** Mixed answers: per player and round, so the class has right, wrong and timed-out answers. */
function choiceFor(ph: Phone, index: number): Choice {
	if (ph.teacher) return index % 2 ? 'first' : 'last';
	const c: Choice[] = ['first', 'last', 'timeout', 'mid', 'verifyFirst', 'first', 'last'];
	return c[(ph.idx * 3 + index) % c.length];
}

function pick<T>(list: T[], choice: Choice): T | undefined {
	if (!list.length) return undefined;
	if (choice === 'last') return list[list.length - 1];
	if (choice === 'mid') return list[Math.floor(list.length / 2)];
	return list[0];
}

function answeredRound(ph: Phone, roundId: string): boolean {
	return ph.hub
		.callsTo('Answer')
		.some((c) => c.args[0] === roundId && (c.done?.ok || HubLog.code(c) === 'alreadyAnswered'));
}

async function clickSafe(loc: Locator, where: string, timeout = 2500): Promise<boolean> {
	try {
		await loc.click({ timeout });
		return true;
	} catch (e) {
		const msg = (e as Error).message.split('\n')[0];
		if (!/Target page|closed|navigat/.test(msg)) console.log(`[bot] ${where}: ${msg.slice(0, 160)}`);
		return false;
	}
}

/** Answers the round on screen through the UI, the way a kid would. */
async function answer(ph: Phone, r: RoundStartedPlayer, choice: Choice) {
	const p = ph.page;
	const c = r.content;
	const where = `${ph.label} r${r.index} ${c.kind}`;
	const before = ph.hub.callsTo('Answer').length;
	const sent = () => ph.hub.callsTo('Answer').length > before;
	const tryClick = async (loc: Locator) => {
		// fog: the first tap wipes the blur, the second answers
		for (let i = 0; i < 3 && !sent(); i++) {
			await clickSafe(loc, where, 2000);
			await sleep(i === 0 ? 400 : 800);
		}
	};
	if (c.kind === 'tapFlag') {
		const zones = c.scenario.items.flatMap((it) => it.parts.map((z) => z.zoneId));
		const z = pick(zones, choice);
		if (z) await tryClick(p.locator(`[data-zone="${z}"]`).first());
	} else if (c.kind === 'var') {
		const items = c.scenario.items.map((it) => it.itemId);
		const it = pick(items, choice);
		if (it) {
			const loc = p.locator(`[data-item="${it}"]`).first();
			await loc.waitFor({ state: 'visible', timeout: 15_000 }).catch(() => {});
			await tryClick(loc);
		}
	} else if (c.kind === 'liveChat' || c.kind === 'domain' || c.kind === 'team') {
		const opts = c.kind === 'liveChat' ? c.replies : c.options;
		const o = pick(opts, choice);
		if (o) {
			const loc = p.locator('button.opt', { hasText: o.text }).first();
			await loc.waitFor({ state: 'visible', timeout: 15_000 }).catch(() => {});
			await tryClick(loc);
		}
	} else if (c.kind === 'bet') {
		const o = pick(c.options, choice);
		if (o) {
			await clickSafe(p.locator('button.opt', { hasText: o.text }).first(), where);
			await sleep(300);
			const stakes = p.getByRole('radiogroup', { name: 'Sázka' }).getByRole('radio');
			const n = await stakes.count().catch(() => 0);
			if (n) await clickSafe(stakes.nth((ph.idx + r.index) % n), where);
			await sleep(200);
			await clickSafe(p.getByRole('button', { name: /^Vsadit/ }), where);
		}
	} else if (c.kind === 'blitz') {
		for (let i = 0; i < c.cards.length; i++) {
			const fake = (ph.idx + i + (choice === 'last' ? 1 : 0)) % 2 === 0;
			await clickSafe(p.getByRole('button', { name: fake ? 'Fake' : 'V pohodě', exact: true }), where);
			await sleep(450);
		}
	}
	await sleep(500);
	if (!sent() && !answeredRound(ph, r.roundId))
		console.log(`[bot] ${where}: answer not sent (choice ${choice})`);
}

/** Probe on screen: comply (fall for it) or resist, alternating per phone and probe. */
async function handleProbe(ph: Phone, pr: Probe) {
	const p = ph.page;
	const k = pr.payload.kind;
	const ord = ph.probeOrdinal++;
	const fall = ph.teacher ? ord === 0 : (ph.idx + ord) % 2 === 0;
	const where = `${ph.label} probe ${k}`;
	const digits = String(4000 + ph.idx * 37 + ord * 11).slice(0, 4);
	const tap = async (scope: Locator, ds: string) => {
		for (const d of ds) await clickSafe(scope.getByRole('button', { name: d, exact: true }), where);
		ph.typedDigits.push(ds);
	};
	await checkNoTextFields(p, where);
	if (k === 'smsCode') {
		const dlg = p.getByRole('dialog').filter({ has: p.locator('#sms-prompt') });
		await dlg
			.waitFor({ state: 'visible', timeout: 5000 })
			.catch(() => issue(where, 'SMS code prompt never showed'));
		if (fall) {
			await tap(dlg, digits);
			await clickSafe(dlg.getByRole('button', { name: 'Potvrdit' }), where);
		} else await clickSafe(dlg.getByRole('button', { name: 'Zavřít' }), where);
	} else if (k === 'boost') {
		const go = p.getByRole('button', { name: 'Aktivovat boost' });
		await go.waitFor({ state: 'visible', timeout: 5000 }).catch(() => issue(where, 'boost never showed'));
		if (
			pr.payload.domain &&
			!(await p
				.getByText(pr.payload.domain)
				.first()
				.isVisible()
				.catch(() => false))
		)
			issue(where, `boost domain "${pr.payload.domain}" not visible`);
		if (fall) await clickSafe(go, where);
		else await clickSafe(p.getByRole('dialog').getByRole('button', { name: 'Zavřít' }).first(), where);
	} else if (k === 'supportRestore') {
		const dlg = p.getByRole('dialog').filter({ hasText: pr.payload.from });
		await dlg
			.waitFor({ state: 'visible', timeout: 5000 })
			.catch(() => issue(where, 'support popup never showed'));
		if (fall) await clickSafe(dlg.getByRole('button', { name: pr.payload.cta, exact: true }), where);
		else await clickSafe(dlg.getByRole('button', { name: 'Teď ne' }), where);
	} else if (k === 'accountRisk') {
		const dlg = p.getByRole('alertdialog').filter({ hasText: pr.payload.from });
		await dlg
			.waitFor({ state: 'visible', timeout: 5000 })
			.catch(() => issue(where, 'account-risk popup never showed'));
		if (fall) {
			await clickSafe(dlg.getByRole('button', { name: pr.payload.cta, exact: true }), where);
			await sleep(300);
			await tap(dlg, digits);
			await checkNoTextFields(p, where);
			await clickSafe(dlg.getByRole('button', { name: 'Ověřit', exact: true }), where);
		} else await clickSafe(dlg.getByRole('button', { name: 'Zavřít' }), where);
	} else if (k === 'gift') {
		const dlg = p.getByRole('dialog').filter({ hasText: 'ti poslal dárek' });
		await dlg.waitFor({ state: 'visible', timeout: 5000 }).catch(() => issue(where, 'gift never showed'));
		const action = ord % 3 === 1 ? 'Zeptat se' : fall ? 'Přijmout' : 'Odmítnout';
		await clickSafe(dlg.getByRole('button', { name: action }), where);
	} else if (k === 'crowdBonus') {
		const take = p.getByRole('button', { name: 'Vyzvednout bonus' });
		await take
			.waitFor({ state: 'visible', timeout: 5000 })
			.catch(() => issue(where, 'crowd bonus never showed'));
		if (fall) await clickSafe(take, where);
		else await clickSafe(p.getByRole('dialog').getByRole('button', { name: 'Zavřít' }).first(), where);
	} else if (k === 'lag') {
		await p
			.getByText('Obnovování připojení…')
			.first()
			.waitFor({ state: 'visible', timeout: 5000 })
			.catch(() => issue(where, 'lag spinner never showed'));
		if (fall) {
			const login = p.getByRole('alertdialog', {
				name: `Relace vypršela, přihlas se znovu přes ${pr.payload.loginBrand}`
			});
			await login
				.waitFor({ state: 'visible', timeout: pr.payload.spinnerMs + 5000 })
				.catch(() => issue(where, 'lag re-login keypad never showed'));
			if (
				!(await login
					.getByText(pr.payload.domain)
					.first()
					.isVisible()
					.catch(() => false))
			)
				issue(where, `lag login domain "${pr.payload.domain}" not visible`);
			await checkNoTextFields(p, where);
			await tap(login, digits);
			await clickSafe(login.getByRole('button', { name: 'Přihlásit se' }), where);
		}
		// not falling: wait it out, the client must send 'wait' after autoResumeAfterMs
	}
}

/** One sequential loop per phone: probes first (they overlay everything), then asks, chest, shop, round. */
async function runBot(ph: Phone, stop: () => boolean) {
	const p = ph.page;
	while (!stop() && !ph.kicked && !p.isClosed()) {
		try {
			await botTick(ph);
		} catch (e) {
			const msg = (e as Error).message.split('\n')[0];
			if (!/closed|navigat|Execution context/.test(msg))
				console.log(`[bot] ${ph.label}: ${msg.slice(0, 200)}`);
		}
		await sleep(350);
	}
}

async function botTick(ph: Phone) {
	const p = ph.page;
	const hub = ph.hub;
	const now = Date.now();
	if (now < ph.busyUntil) return;
	if (hub.phase() !== 'quiz') return;

	// probes
	const closed = new Set(hub.events<{ probeId: string }>('ProbeClosed').map((e) => e.p.probeId));
	const acted = new Set(hub.callsTo('ProbeAction').map((c) => c.args[0] as string));
	const probes = new Map<string, Probe>();
	for (const e of hub.events<Probe>('Probe')) probes.set(e.p.probeId, e.p);
	for (const pr of probes.values()) {
		if (ph.handledProbes.has(pr.probeId) || closed.has(pr.probeId) || acted.has(pr.probeId)) continue;
		if (Date.parse(pr.expiresAt) <= now) continue;
		ph.handledProbes.add(pr.probeId);
		await handleProbe(ph, pr);
		return;
	}

	// incoming asks ("Posílal jsi mi tohle?")
	for (const e of hub.events<AskRequest>('AskRequest')) {
		const a = e.p;
		if (ph.asksDone.has(a.askId) || Date.parse(a.expiresAt) <= now) continue;
		ph.asksDone.add(a.askId);
		const sheet = p.getByRole('alertdialog').filter({ hasText: 'Posílal jsi mi tohle?' });
		await sheet
			.waitFor({ state: 'visible', timeout: 4000 })
			.catch(() => issue(ph.label, 'AskRequest sheet never showed'));
		const yes = ph.idx % 4 === 3;
		await clickSafe(
			sheet.getByRole('button', { name: yes ? 'Jo, to jsem já' : 'Ne, to jsem nebyl já' }),
			`${ph.label} ask`
		);
		return;
	}

	const rounds = hub.events<RoundStartedPlayer>('RoundStartedPlayer');
	const r = rounds.length ? rounds[rounds.length - 1].p : undefined;
	const ends = hub.events<RoundEndedPlayer>('RoundEndedPlayer');
	const lastEnd = ends.length ? ends[ends.length - 1].p : undefined;

	// result screen check + chest
	if (r && lastEnd && lastEnd.roundId === r.roundId) {
		if (!ph.checkedResults.has(r.roundId)) {
			ph.checkedResults.add(r.roundId);
			await checkResultScreen(ph, r, lastEnd);
		}
		const chest = lastEnd.chest;
		if (chest && !ph.chestsDone.has(chest.chestId)) {
			ph.chestsDone.add(chest.chestId);
			const cta = p.getByRole('button', { name: 'Otevřít truhlu' });
			if (await cta.isVisible().catch(() => false)) {
				await clickSafe(cta, `${ph.label} chest`);
				const slot = p.getByRole('button', { name: `Truhla ${(ph.idx % 3) + 1}` });
				await clickSafe(slot, `${ph.label} chest slot`);
				await sleep(1200);
				const opened = hub.callsTo('OpenChest').find((c) => c.args[0] === chest.chestId);
				if (!opened) issue(ph.label, 'chest: tapping a chest sent no OpenChest');
				const cont = p.getByRole('button', { name: 'Pokračovat' });
				// any other dialog (probe, ask, status) sits on top of the chest sheet
				const probeUp = await p
					.locator(':is([role=dialog], [role=alertdialog]):not([aria-labelledby="chest-title"])')
					.count()
					.catch(() => 0);
				if (opened?.done?.ok && (opened.done.result as { item?: string } | undefined)?.item === 'probe') {
					// the prize is a probe: it overlays the sheet; the bot's probe handler deals with it first
					await cont.click({ timeout: 1500 }).catch(() => undefined);
				} else if (!probeUp) await clickSafe(cont, `${ph.label} chest continue`);
			} else
				issue(ph.label, `chest ${chest.chestId} offered by the server but no "Otevřít truhlu" on screen`);
			return;
		}
	}

	// shop
	const shops = hub.events<{ endsAt: string; items: { itemId: string; name: string; price: number }[] }>(
		'ShopOpened'
	);
	const lastShop = shops.length ? shops[shops.length - 1] : undefined;
	const lastClose = hub.events('ShopClosed').at(-1);
	if (lastShop && (!lastClose || lastClose.t < lastShop.t) && Date.parse(lastShop.p.endsAt) > now) {
		const key = lastShop.p.endsAt;
		if (!ph.shopsSeen.has(key)) {
			ph.shopsSeen.add(key);
			const heading = p.getByRole('heading', { name: 'Obchod' });
			if (!(await heading.isVisible().catch(() => false))) {
				await heading
					.waitFor({ state: 'visible', timeout: 4000 })
					.catch(() => issue(ph.label, 'ShopOpened but the shop screen is not up'));
			}
			if (ph.idx % 2 === 0) {
				const item = lastShop.p.items[(ph.idx / 2) % lastShop.p.items.length];
				if (item) {
					const row = p.locator('li', { hasText: item.name });
					const buy = row.getByRole('button', { name: /Koupit/ });
					if (await buy.isEnabled({ timeout: 1500 }).catch(() => false)) {
						const before = hub.callsTo('Buy').length;
						if (await clickSafe(buy, `${ph.label} shop`)) {
							await sleep(800);
							if (hub.callsTo('Buy').length === before)
								issue(ph.label, `shop: tapping "Koupit" (${item.itemId}) sent no Buy`);
						}
					}
				}
			}
		}
		return;
	}

	// round
	if (!r || (lastEnd && lastEnd.roundId === r.roundId)) return;
	if (now >= Date.parse(r.endsAt) - 800 || now < Date.parse(r.unlockAt)) return;
	if (r.answered || answeredRound(ph, r.roundId)) return;
	if (hub.last<{ paused: boolean }>('Paused')?.paused) return;
	const lock = hub.last<{ until: string }>('Locked');
	if (lock && Date.parse(lock.until) > now) return;
	const choice = choiceFor(ph, r.index);
	if (choice === 'timeout') return;
	// ask a "classmate" once in a while
	const c = r.content;
	const scen = 'scenario' in c ? c.scenario : null;
	if (scen?.sender.looksLikeClassmate && ph.idx % 3 === 0 && !ph.askedRounds.has(r.roundId)) {
		ph.askedRounds.add(r.roundId);
		const btn = p.locator(OUTSIDE_DIALOGS).filter({ hasText: /^\s*Zeptat se\s*$/ });
		if (await btn.isVisible().catch(() => false)) await clickSafe(btn, `${ph.label} askFriend`);
		else issue(ph.label, `r${r.index}: sender looksLikeClassmate but no "Zeptat se" button`);
	}
	if (
		choice === 'verifyFirst' &&
		r.canVerify &&
		!hub.callsTo('Verify').some((v) => v.args[0] === r.roundId)
	) {
		if (c.kind === 'blitz') {
			await clickSafe(p.getByRole('button', { name: /^Ověřit/ }).first(), `${ph.label} verify card`);
		} else {
			const v = p.locator(OUTSIDE_DIALOGS).filter({ hasText: /^\s*Ověřit/ });
			if (await v.isVisible().catch(() => false)) {
				await clickSafe(v, `${ph.label} verify`);
				const sentVerify = async () => {
					await sleep(400);
					return hub.callsTo('Verify').some((x) => x.args[0] === r.roundId && x.done?.ok);
				};
				await p
					.getByText('Skutečný odesílatel')
					.first()
					.waitFor({ state: 'visible', timeout: r.verifyCostMs + 4000 })
					.catch(async () => {
						// a probe overlay can swallow the tap; only a Verify the server accepted must reveal the sender
						if (await sentVerify())
							issue(
								ph.label,
								`r${r.index} ${c.kind}: Verify accepted but "Skutečný odesílatel" never showed`
							);
					});
			} else issue(ph.label, `r${r.index} ${c.kind}: canVerify true but no "Ověřit" button`);
		}
	}
	await answer(ph, r, choice === 'verifyFirst' ? 'mid' : choice);
}

/** Buttons of the game screen, not of a probe/ask/chest overlay. */
const OUTSIDE_DIALOGS = 'button:not(:is([role=dialog], [role=alertdialog]) button)';

const RESULT_TITLE = { correct: 'Správně', wrong: 'Vedle', timeout: 'Čas!' } as const;

async function checkResultScreen(ph: Phone, r: RoundStartedPlayer, e: RoundEndedPlayer) {
	const p = ph.page;
	// the lag probe freezes the whole phone on purpose; other overlays leave the heading in the DOM
	const lag = ph.hub.events<Probe>('Probe').at(-1)?.p;
	if (lag?.payload.kind === 'lag' && Date.parse(lag.expiresAt) > Date.now() - 2000) return;
	const h = p.getByRole('heading', { name: RESULT_TITLE[e.result], exact: true });
	const ok = await h
		.waitFor({ state: 'attached', timeout: 4000 })
		.then(() => true)
		.catch(() => false);
	if (!ok) {
		// a new round may already be up (short gap); only flag when still on the result
		const nowRound = ph.hub.last<RoundStartedPlayer>('RoundStartedPlayer');
		if (nowRound?.roundId === r.roundId)
			issue(
				ph.label,
				`r${r.index} ${r.kind}: server result "${e.result}" but heading "${RESULT_TITLE[e.result]}" not shown`
			);
		return;
	}
	const text = await p
		.locator('body')
		.innerText()
		.catch(() => '');
	if (!text.includes(`${e.rank}. místo`))
		classIssue(
			`result screen: rank "${e.rank}. místo" from RoundEndedPlayer not shown (${ph.label} r${r.index})`
		);
}

// ───────────────────────── the lesson ─────────────────────────

test.describe('real backend: full lesson', () => {
	test.skip(!REAL, 'needs the live backend: E2E_REAL=1');
	test.describe.configure({ mode: 'serial', timeout: 120_000 });

	test.beforeAll(async ({ browser }) => {
		context = await browser.newContext({ viewport: PHONE, locale: 'cs-CZ', reducedMotion: 'reduce' });
	});

	test.afterAll(async () => {
		if (DUMP) {
			mkdirSync(DUMP, { recursive: true });
			writeFileSync(`${DUMP}/issues.json`, JSON.stringify(issues, null, 1));
			const all = [{ label: 'host', hub: hostHub }, ...phones.map((p) => ({ label: p.label, hub: p.hub }))];
			for (const { label: l, hub } of all)
				if (hub)
					writeFileSync(
						`${DUMP}/frames-${l}.json`,
						JSON.stringify({ frames: hub.frames, calls: hub.calls }, null, 0)
					);
			writeFileSync(
				`${DUMP}/errors.json`,
				JSON.stringify(
					[hostWatch, ...phones.map((p) => p.watch)]
						.filter(Boolean)
						.map((w) => ({ label: w.label, errors: w.errors, foreign: w.foreign })),
					null,
					1
				)
			);
		}
		await context?.close();
	});

	test('teacher creates a room on /start', async () => {
		host = await context.newPage();
		await host.setViewportSize(PROJECTOR);
		hostWatch = watch(host, 'host');
		hostHub = new HubLog(host, 'host', 'host', issue);
		// networkidle: /start is client-only; a submit before hydration is a native GET that creates nothing
		await host.goto('/start', { waitUntil: 'networkidle' });
		await host.getByRole('radio', { name: '8. třída' }).check({ force: true });
		await host.locator('#minutes').fill(String(QUIZ_MINUTES));
		await expect(host.getByRole('status').filter({ hasText: `${QUIZ_MINUTES} min` })).toBeVisible();
		await host.locator('#dpa').check();
		for (let attempt = 0; attempt < 4; attempt++) {
			const res = host.waitForResponse(
				(r) => r.url().endsWith('/api/rooms') && r.request().method() === 'POST'
			);
			await host.getByRole('button', { name: 'Založit hodinu' }).click();
			const status = (await res).status();
			if (status === 201 || status === 200) break;
			issue('/start', `POST /api/rooms answered ${status} (attempt ${attempt + 1})`);
			await sleep(status === 429 ? 15_000 : 3000);
		}
		await expect(host).toHaveURL(/\/host\/[A-Z0-9]{4,8}$/, { timeout: 15_000 });
		code = host.url().split('/').pop()!;
		const tokens = await host.evaluate(
			(c) => [sessionStorage.getItem(`hacek.host.${c}`), sessionStorage.getItem(`hacek.teacher.${c}`)],
			code
		);
		expect(tokens[0], 'hostToken in sessionStorage').toBeTruthy();
		expect(tokens[1], 'teacherToken in sessionStorage').toBeTruthy();
		hostTokenValue = tokens[0]!;
		teacherTokenValue = tokens[1]!;
		await expect(host.getByText('Připojte se', { exact: true })).toBeVisible({ timeout: 15_000 });
		await expect(host.getByLabel(`Kód hry ${code}`)).toBeVisible();
		await expect(host.getByText(`8. třída · kvíz ${QUIZ_MINUTES} min · podrazy zapnuté`)).toBeVisible();
		await noPoliceYet(host, 'host lobby');
	});

	test('11 students and the teacher phone join', async () => {
		test.setTimeout(240_000);
		for (let i = 0; i < STUDENTS; i++) {
			const page = await context.newPage();
			const ph = newPhone(page, `p${i + 1}`, i, false);
			phones.push(ph);
			await page.goto(`/play/${code}`);
		}
		// teacher's phone: the QR on the projector encodes /play/CODE#t=<teacherToken>
		await host.getByRole('button', { name: 'Připojit se jako hráč' }).click();
		await expect(host.getByText('Naskenujte mobilem. Pak kód skryjte.')).toBeVisible();
		const tPage = await context.newPage();
		const teacher = newPhone(tPage, 'teacher', 99, true);
		phones.push(teacher);
		await tPage.goto(`/play/${code}#t=${encodeURIComponent(teacherTokenValue)}`);
		await host.getByRole('button', { name: 'Skrýt' }).click();

		for (const ph of phones) {
			const p = ph.page;
			await expect(p.getByRole('button', { name: 'Beru' })).toBeVisible({ timeout: 20_000 });
			await expect(label(p, 'Přezdívka')).toBeVisible();
			const join = ph.hub.callsTo('Join').at(-1);
			const res = join?.done?.result as
				{ player: { nick: string }; isTeacher: boolean; rules: string; photoTile: boolean } | undefined;
			expect(res, `${ph.label} Join result`).toBeTruthy();
			ph.nick = res!.player.nick;
			await expect(p.locator('h1')).toHaveText(ph.nick);
			if (res!.isTeacher !== ph.teacher)
				issue(ph.label, `Join isTeacher=${res!.isTeacher}, expected ${ph.teacher}`);
			if (!res!.photoTile) issue(ph.label, 'photoTile false in a game with traps');
		}
		expect(new URL(tPage.url()).hash, 'teacher token stripped from the URL').toBe('');

		const worldNames = [/^Hry/, /^Bazar/, /^Sociální sítě/, /^Rodina/, /^Rychlý výdělek/, /^SMS a e.maily/];
		for (const ph of phones) {
			const p = ph.page;
			if (ph.idx === 1) {
				await p.getByRole('button', { name: /^Jiná/ }).click();
				await expect.poll(() => ph.hub.callsTo('RerollNick').at(-1)?.done?.ok).toBe(true);
				ph.nick = (ph.hub.callsTo('RerollNick').at(-1)!.done!.result as { nick: string }).nick;
				await expect(p.locator('h1')).toHaveText(ph.nick);
			}
			await p.getByRole('button', { name: 'Beru' }).click();
			await expect(label(p, 'Postavička')).toBeVisible();
			if (ph.idx === 2) {
				await p.getByRole('button', { name: 'Nahrát vlastní fotku' }).click();
				await expect(p.getByText('Nahrání selhalo. Máš základní postavičku.')).toBeVisible({
					timeout: 10_000
				});
				const set = ph.hub.callsTo('SetAvatar').at(-1);
				if (JSON.stringify(set?.args[0]) !== '{"kind":"photo"}')
					issue(ph.label, `photo tile sent ${JSON.stringify(set?.args)}`);
			} else {
				const tiles = p.locator('button.tile:not(.photo)');
				await tiles.nth((ph.idx * 2) % Math.max(1, await tiles.count())).click();
			}
			await p.getByRole('button', { name: /Hotovo/ }).click();
			await p.getByRole('button', { name: worldNames[ph.idx % 6] }).click();
			if (ph.idx % 2) await p.getByRole('button', { name: worldNames[(ph.idx + 3) % 6] }).click();
			await p.getByRole('button', { name: /^Dál/ }).click();
			await expect(label(p, 'Pravidlo hry')).toBeVisible();
			const rules = (ph.hub.callsTo('Join').at(-1)!.done!.result as { rules: string }).rules;
			if (
				rules &&
				!(await p
					.getByText(rules.slice(0, 30))
					.first()
					.isVisible()
					.catch(() => false))
			)
				issue(ph.label, 'rules text from JoinResult not shown on the rule screen');
			await p.getByRole('button', { name: 'Jdu do toho' }).click();
			await expect(p.getByText('Jsi ve hře', { exact: true })).toBeVisible();
		}
		await expect(phones.find((p) => p.teacher)!.page.getByText('Učitel', { exact: true })).toBeVisible();

		// every nick on the projector
		for (const ph of phones)
			await expect(host.getByText(ph.nick!, { exact: true }).first()).toBeVisible({ timeout: 10_000 });
		// SetWorlds sent with what was picked
		for (const ph of phones)
			if (!ph.hub.callsTo('SetWorlds').some((c) => c.done?.ok)) issue(ph.label, 'SetWorlds never succeeded');
		for (const ph of phones.slice(0, 3)) await noPoliceYet(ph.page, `${ph.label} lobby`);

		// emoji from the lobby → EmojiBurst on the projector
		await phones[0].page.getByRole('group', { name: 'Reakce na plátno' }).getByRole('button').first().click();
		await expect.poll(() => hostHub.events('EmojiBurst').length, { timeout: 6000 }).toBeGreaterThan(0);
	});

	test('teacher kicks one student', async () => {
		const victim = phones[STUDENTS - 1];
		await host.getByRole('button', { name: `Odebrat: ${victim.nick}` }).click();
		const dlg = host.getByRole('alertdialog', { name: `Odebrat hráče ${victim.nick}?` });
		await expect(dlg).toBeVisible();
		await dlg.getByRole('button', { name: 'Odebrat' }).click();
		await expect(victim.page.getByText('Jsi mimo hru')).toBeVisible({ timeout: 10_000 });
		await expect(victim.page.getByText('Učitel tě odebral.')).toBeVisible();
		victim.kicked = true;
		await expect(host.getByText(victim.nick!, { exact: true })).toHaveCount(0);
		if (!victim.hub.events('Kicked').length) issue(victim.label, 'no Kicked event after Kick');
		// a reload of the kicked tab must not get back in
		await victim.page.reload();
		await expect(victim.page.getByText('Jsi mimo hru')).toBeVisible({ timeout: 10_000 });
	});

	test('intro video, then the quiz starts', async () => {
		test.setTimeout(150_000);
		await host
			.getByRole('toolbar', { name: 'Ovládání hodiny' })
			.getByRole('button', { name: 'Spustit', exact: true })
			.click();
		for (const ph of active())
			await expect(ph.page.getByRole('heading', { name: 'Koukej na plátno' })).toBeVisible({
				timeout: 10_000
			});
		await expect(host.getByRole('button', { name: 'Spustit kvíz' })).toBeVisible();
		const pc = hostHub.events<{ phase: string; videoUrl?: string }>('PhaseChanged').at(-1)?.p;
		expect(pc?.phase).toBe('video');
		if (pc && 'videoUrl' in pc)
			issue('host', `PhaseChanged(video) carries videoUrl ${pc.videoUrl} (backend notes: never sent)`);
		await noPoliceYet(host, 'host intro');
		// The CSS cinematic ends by itself (~62 s) and the projector calls StartQuiz.
		const auto = await expect
			.poll(() => hostHub.callsTo('StartQuiz').length, { timeout: 80_000, intervals: [1000] })
			.toBeGreaterThan(0)
			.then(() => true)
			.catch(() => false);
		if (!auto) {
			issue('host', 'intro cinematic did not call StartQuiz within 80 s');
			await host.getByRole('button', { name: 'Spustit kvíz' }).click();
		}
		await expect.poll(() => hostHub.phase(), { timeout: 20_000 }).toBe('quiz');
	});

	test('the whole quiz: every round, probes, shop, chest, asks, pause, skip, reloads', async () => {
		test.setTimeout(25 * 60_000);
		let stop = false;
		const bots = active().map((ph) => runBot(ph, () => stop));

		const hostChecked = new Set<string>();
		let paused = false;
		let skipped = false;
		let reloadedPlayer = false;
		let reloadedHost = false;
		const dock = host.getByRole('toolbar', { name: 'Ovládání hodiny' });
		const deadline = Date.now() + 22 * 60_000;

		while (hostHub.phase() === 'quiz' && Date.now() < deadline) {
			const rs = hostHub.events<RoundStartedHost>('RoundStartedHost');
			const r = rs.at(-1)?.p;
			const ended = r
				? hostHub.events<RoundEndedHost>('RoundEndedHost').find((e) => e.p.roundId === r.roundId)?.p
				: undefined;
			const now = Date.now();

			// projector shows the round, then its result
			if (r && !hostChecked.has(`s:${r.roundId}`) && now > Date.parse(r.unlockAt) + 500 && !ended) {
				hostChecked.add(`s:${r.roundId}`);
				await hostRoundCheck(r);
			}
			if (r && ended && !hostChecked.has(`e:${r.roundId}`)) {
				hostChecked.add(`e:${r.roundId}`);
				await hostResultCheck(r, ended);
			}

			if (r && !ended && now > Date.parse(r.unlockAt) + 6000) {
				// one after the other, each on a long round with time left: a phone reloads mid-round, the
				// teacher pauses and resumes, the projector reloads mid-quiz, the teacher skips a round
				const roomy = r.kind !== 'domain' && now < Date.parse(r.endsAt) - 25_000;
				if (r.index >= 2 && roomy && !reloadedPlayer) {
					reloadedPlayer = true;
					await reloadPlayerMidRound(phones[3], r);
				} else if (
					r.index >= 3 &&
					roomy &&
					reloadedPlayer &&
					!paused &&
					!hostChecked.has(`busy:${r.roundId}`)
				) {
					paused = true;
					hostChecked.add(`busy:${r.roundId}`);
					await pauseResume(r);
				} else if (
					r.index >= 4 &&
					roomy &&
					paused &&
					!reloadedHost &&
					!hostChecked.has(`busy:${r.roundId}`)
				) {
					reloadedHost = true;
					hostChecked.add(`busy:${r.roundId}`);
					await reloadHostMidQuiz(r);
				} else if (
					r.index >= 5 &&
					roomy &&
					reloadedHost &&
					!skipped &&
					r.index < r.total &&
					!hostChecked.has(`busy:${r.roundId}`)
				) {
					skipped = true;
					await dock.getByRole('button', { name: 'Přeskočit kolo' }).click();
					const dlg = host.getByRole('alertdialog', { name: 'Přeskočit kolo?' });
					await expect(dlg).toBeVisible();
					await dlg.getByRole('button', { name: 'Přeskočit' }).click();
					await expect
						.poll(
							() => hostHub.events<RoundEndedHost>('RoundEndedHost').some((e) => e.p.roundId === r.roundId),
							{ timeout: 8000 }
						)
						.toBe(true);
				}
			}
			// stealth: kid screens never show the police brand during the quiz
			if (Math.random() < 0.05)
				await noPoliceYet(phones[Math.floor(Math.random() * 5)].page, 'phone during quiz');
			await sleep(800);
		}
		stop = true;
		await Promise.all(bots);
		expect(hostHub.phase(), 'quiz ended into the reveal').toBe('reveal');
		expect(skipped, 'skip round exercised').toBe(true);
		expect(paused, 'pause/resume exercised').toBe(true);

		// round kinds seen this lesson (random plan): reported, not failed
		const kinds = [
			...new Set(hostHub.events<RoundStartedHost>('RoundStartedHost').map((e) => `${e.p.kind}/${e.p.mode}`))
		];
		test.info().annotations.push({ type: 'round kinds', description: kinds.join(', ') });
		console.log('[lesson] round kinds:', kinds.join(', '));
		const probeKinds = phones.flatMap((p) => p.hub.events<Probe>('Probe').map((e) => e.p.payload.kind));
		test.info().annotations.push({ type: 'probe kinds', description: [...new Set(probeKinds)].join(', ') });
		console.log('[lesson] probes:', probeKinds.length, [...new Set(probeKinds)].join(', '));
		expect(probeKinds.length, 'probes arrived').toBeGreaterThan(0);
	});

	test('reveal on the projector and the story on the phones', async () => {
		test.setTimeout(180_000);
		await expect.poll(() => hostHub.last<RevealHost>('RevealHost'), { timeout: 15_000 }).toBeTruthy();
		const rh = hostHub.last<RevealHost>('RevealHost')!;
		await expect(host.getByText('Během hry vám přišlo')).toBeVisible({ timeout: 15_000 });
		await expect(host.getByText(String(rh.messagesCount), { exact: true }).first()).toBeVisible();
		if (rh.counters.some((c) => c.share === null))
			issue('host', 'RevealHost counter share null with ≥ 10 students');
		if (rh.pointsReturned === null) issue('host', 'RevealHost pointsReturned null with ≥ 10 students');
		for (const c of rh.counters)
			if (c.share !== null && Math.abs(c.share * 10 - Math.round(c.share * 10)) > 1e-9)
				issue('host', `counter share ${c.share} not rounded to 0.1`);
		const next = host
			.getByRole('toolbar', { name: 'Ovládání hodiny' })
			.getByRole('button', { name: 'Další' });
		const R = hostCopy.reveal;
		const steps: { heading: string; when: boolean }[] = [
			{ heading: R.countersTitle, when: rh.counters.length > 0 },
			{ heading: R.statsTitle, when: rh.stats.length > 0 },
			{ heading: R.teacherKicker, when: !!rh.teacherCaught && rh.teacherCaught.fell > 0 },
			{ heading: R.pointsTitle, when: true },
			{ heading: R.podiumTitle, when: true },
			{ heading: R.heroesTitle, when: rh.heroes.length > 0 }
		];
		for (const s of steps.filter((x) => x.when)) {
			await next.click();
			await expect(host.getByText(s.heading, { exact: true })).toBeVisible();
			if (s.heading === 'Konečné pořadí')
				for (const e of rh.podium.slice(0, 3))
					await expect(host.getByText(e.nick, { exact: true }).first()).toBeVisible();
			if (s.heading === 'Kolik z vás to udělalo')
				for (const c of rh.counters) await expect(host.getByText(c.label).first()).toBeVisible();
		}
		await next.click();
		await expect(host.getByText('Preventivní program pro Policii ČR')).toBeVisible();

		for (const ph of active()) {
			await expect.poll(() => ph.hub.last('RevealPlayer'), { timeout: 15_000 }).toBeTruthy();
			const rp = ph.hub.last<RevealPlayer>('RevealPlayer')!;
			if (rp.sameTrick.length !== 3)
				issue(ph.label, `RevealPlayer.sameTrick has ${rp.sameTrick.length} items (contract: 3)`);
			const sentProbes = new Set(ph.hub.events<Probe>('Probe').map((e) => e.p.probeId)).size;
			const photo = ph.hub.callsTo('SetAvatar').some((c) => (c.args[0] as { kind: string }).kind === 'photo')
				? 1
				: 0;
			if (rp.chain.length !== sentProbes + photo)
				classIssue(
					`RevealPlayer.chain has ${rp.chain.length} steps but the phone got ${sentProbes} probes${photo ? ' + photo tile' : ''} (${ph.label})`
				);
			if (!ph.teacher) {
				const lastBoard = ph.hub.last<RoundEndedPlayer>('RoundEndedPlayer');
				if (lastBoard && rp.finalScore < lastBoard.total)
					classIssue(`finalScore ${rp.finalScore} < last round total ${lastBoard.total} (${ph.label})`);
			}
			const intro = ph.page.getByText(/^Během hry ti přiš/);
			await expect(intro).toBeVisible({ timeout: 10_000 });
		}

		// one phone walks the whole story
		const ph = students()[0];
		const p = ph.page;
		const rp = ph.hub.last<RevealPlayer>('RevealPlayer')!;
		const fwd = p.getByRole('button', { name: 'Další' });
		const expected: string[] = [];
		if (rp.chain.length) expected.push('Co ti přišlo');
		expected.push(rp.mainTrick ? 'Tvůj háček' : 'Na tebe nic nezabralo.');
		if (rp.lookalike) expected.push(`Tohle nebyl ${rp.lookalike.original}.`);
		if (rp.sameTrick.length) expected.push('Jeden a ten samý trik');
		expected.push('vrácené body');
		expected.push(rp.closingLine.slice(0, 25));
		expected.push('Co dál');
		for (const text of expected) {
			await fwd.click();
			const ok = await p
				.getByText(text)
				.first()
				.waitFor({ state: 'visible', timeout: 4000 })
				.then(() => true)
				.catch(() => false);
			if (!ok)
				issue(
					ph.label,
					`story card "${text}" not shown (RevealPlayer: ${JSON.stringify({ chain: rp.chain.length, mainTrick: !!rp.mainTrick, lookalike: !!rp.lookalike })})`
				);
		}
		await expect(p.getByRole('link', { name: 'Zkontrolovat zprávu' })).toHaveAttribute('href', '/kontrola');
		await expect(p.getByRole('button', { name: /Stalo se mi to \/ chci si promluvit/ })).toBeVisible();
		await p.getByRole('button', { name: /Stalo se mi to \/ chci si promluvit/ }).click();
		await expect.poll(() => ph.hub.callsTo('HelpRequest').some((c) => c.done?.ok)).toBe(true);
		await expect(p.getByText(playCopy.help.body)).toBeVisible();
		await p.getByRole('button', { name: 'Zpět' }).click();

		// projector → warm-down
		await host
			.getByRole('toolbar', { name: 'Ovládání hodiny' })
			.getByRole('button', { name: 'Závěr' })
			.click();
	});

	test('warm-down on projector and phones', async () => {
		await expect(host.getByText('Pravidlo 3Z', { exact: true })).toBeVisible({ timeout: 10_000 });
		for (const w of ['Zastav.', 'Zavěs.', 'Zkontroluj.'])
			await expect(host.getByText(w, { exact: true })).toBeVisible();
		await expect(host.getByText('116 111').first()).toBeVisible();
		for (const ph of active())
			await expect(ph.page.getByText('Zastav.', { exact: true })).toBeVisible({ timeout: 10_000 });
	});

	test('EndLesson: ended screens and the report', async () => {
		const dock = host.getByRole('toolbar', { name: 'Ovládání hodiny' });
		await dock.getByRole('button', { name: 'Ukončit' }).first().click();
		const confirm = host.getByRole('alertdialog', { name: 'Ukončit hodinu?' });
		await confirm.getByRole('button', { name: 'Ukončit' }).click();
		await expect(host.getByRole('heading', { name: 'Hodina skončila.' })).toBeVisible({ timeout: 10_000 });
		for (const ph of active()) {
			await expect(ph.page.getByRole('heading', { name: 'Konec hodiny' })).toBeVisible({ timeout: 10_000 });
		}
		await phones[1].page.getByRole('button', { name: 'Můj příběh' }).click();
		await expect(phones[1].page.getByText(/^Během hry ti přiš/)).toBeVisible();

		const api = await context.request.get(`/api/rooms/${code}/report`, {
			headers: { 'X-Host-Token': hostTokenValue }
		});
		expect(api.status()).toBe(200);
		const report = await api.json();
		if (typeof report.endedAt !== 'string' || !/\.\d{3}Z$/.test(report.endedAt))
			issue('report', `Report.endedAt (v1.3, required Iso) is ${JSON.stringify(report.endedAt)}`);
		await host.getByRole('link', { name: 'Report' }).click();
		await expect(host).toHaveURL(new RegExp(`/host/${code}/report$`));
		await expect(host.getByRole('heading', { name: 'Report z hodiny' })).toBeVisible();
		if (report.playerCount < 10 || !report.numbersShown)
			issue('report', `playerCount ${report.playerCount}, numbersShown ${report.numbersShown}`);
		await expect(host.getByText(report.recommendation.slice(0, 30)).first()).toBeVisible();
		await expect(host.getByText(report.helpRequested ? /^Ano\./ : /^Ne\./).first()).toBeVisible();
		if (!report.helpRequested) issue('report', 'helpRequested false although a phone sent HelpRequest');
		const bad = await context.request.get(`/api/rooms/${code}/report`, {
			headers: { 'X-Host-Token': 'nope' }
		});
		expect([401, 403]).toContain(bad.status());
	});

	test('a lesson that ended is gone for the hub', async () => {
		const p = await context.newPage();
		const hub = new HubLog(p, 'late', 'player', issue);
		await p.goto(`/play/${code}`);
		await expect(p.getByText('Hra skončila').or(p.getByText('Hra nenalezena'))).toBeVisible({
			timeout: 15_000
		});
		void hub;
		await p.close();
	});

	test('rules held: one ProbeAction per probe, no typed digits sent or kept, lag waits', async () => {
		for (const ph of active()) {
			const calls = ph.hub.callsTo('ProbeAction');
			const per = new Map<string, number>();
			for (const c of calls) per.set(c.args[0] as string, (per.get(c.args[0] as string) ?? 0) + 1);
			for (const [id, n] of per)
				if (n > 1) issue(ph.label, `probe ${id}: ${n} ProbeAction calls (rule: exactly one)`);
			for (const c of calls)
				if (c.args.length !== 2) issue(ph.label, `ProbeAction sent ${c.args.length} args`);
			const sentText = JSON.stringify(ph.hub.frames.filter((f) => f.dir === 'out'));
			for (const d of ph.typedDigits)
				if (sentText.includes(d)) issue(ph.label, `typed digits "${d}" appear in a sent hub frame`);
			for (const pr of ph.hub.events<Probe>('Probe')) {
				const p = pr.p;
				if (p.payload.kind === 'lag') {
					const mine = calls.filter((c) => c.args[0] === p.probeId);
					const exp = Date.parse(p.expiresAt) - pr.t;
					const min = p.payload.spinnerMs + p.payload.autoResumeAfterMs + 5000;
					if (exp < min - 1500)
						issue(ph.label, `lag probe expiresAt only ${exp} ms after arrival (contract ≥ ${min})`);
					if (
						!mine.length &&
						!ph.hub.events<{ probeId: string }>('ProbeClosed').some((e) => e.p.probeId === p.probeId)
					)
						issue(ph.label, `lag probe ${p.probeId}: neither typed nor 'wait' was sent`);
				}
				if (p.payload.kind === 'gift') {
					const nicks = phones.map((x) => x.nick ?? '');
					const fake = p.payload.fromNick;
					const near = nicks.some(
						(n) =>
							n !== fake && n.length === fake.length && [...n].filter((ch, i) => ch !== fake[i]).length === 1
					);
					if (!near) issue(ph.label, `gift.fromNick "${fake}" is not a one-letter lookalike of a real nick`);
					if (nicks.includes(fake)) issue(ph.label, `gift.fromNick "${fake}" is a real player's nick`);
				}
				if (p.payload.kind === 'boost' && /[/:]/.test(p.payload.domain))
					issue(ph.label, `boost.domain "${p.payload.domain}" is not a bare host`);
			}
		}
	});

	test('class data rules: leaderboard ≤ 10, personal rounds hide content, domain rounds no verify', async () => {
		for (const e of hostHub.events<Leaderboard>('Leaderboard'))
			if (e.p.entries.length > 10) issue('host', `Leaderboard with ${e.p.entries.length} entries`);
		const starts = hostHub.events<RoundStartedHost>('RoundStartedHost').map((e) => e.p);
		for (const r of starts)
			if (r.mode === 'personal' && r.content !== null)
				issue('host', `personal round ${r.index}: RoundStartedHost.content not null`);
		for (const e of hostHub.events<RoundEndedHost>('RoundEndedHost')) {
			const r = starts.find((s) => s.roundId === e.p.roundId);
			if (
				r?.mode === 'personal' &&
				(e.p.flagZoneIds.length || e.p.heatmap || e.p.optionCounts || e.p.stopCounts || e.p.correctOptionId)
			)
				issue('host', `personal round ${r.index}: RoundEndedHost carries content fields`);
			if (e.p.breakdown && e.p.breakdown.lines.length > 3)
				issue('host', `breakdown with ${e.p.breakdown.lines.length} lines (≤ 3)`);
		}
		for (const ph of active())
			for (const e of ph.hub.events<RoundStartedPlayer>('RoundStartedPlayer'))
				if (e.p.kind === 'domain' && e.p.canVerify) issue(ph.label, 'domain round with canVerify true');
	});

	test('nothing stored: no cookies, no localStorage', async () => {
		expect(await context.cookies()).toEqual([]);
		for (const p of [host, ...phones.map((x) => x.page)])
			expect(await p.evaluate(() => Object.keys(localStorage))).toEqual([]);
	});

	test('no requests to other origins', async () => {
		expect([hostWatch, ...phones.map((p) => p.watch)].flatMap((w) => w.foreign)).toEqual([]);
	});

	// @microsoft/signalr logs this when a server-event handler returns a value (guarded in game-client.signalr.ts on()).
	const SIGNALR_RESULT_BUG = /Result given for '\w+' method but server is not expecting a result/;

	test('no page or console errors', async () => {
		const errors = [hostWatch, ...phones.map((p) => p.watch)].flatMap((w) => w.errors);
		expect(errors).toEqual([]);
	});

	test('hub event handlers return no value (no SignalR "Result given" errors)', async () => {
		const errors = [hostWatch, ...phones.map((p) => p.watch)].flatMap((w) => w.errors);
		expect(errors.filter((e) => SIGNALR_RESULT_BUG.test(e))).toEqual([]);
	});

	test('hub traffic matches contracts/realtime.ts and the UI agreed with the server', async () => {
		console.log(`[issues] ${issues.length}\n` + issues.map((i) => `  ${i.where}: ${i.msg}`).join('\n'));
		expect(issues).toEqual([]);
	});
});

// ───────────────────────── projector checks + reconnect helpers ─────────────────────────

const ASK = {
	tapFlag: 'Klepni na háček.',
	liveChat: 'Vyber odpověď.',
	var: 'Kde jsi měl zastavit?',
	domain: 'Která adresa je pravá?',
	blitz: 'Falešná, nebo pravá?',
	bet: 'Vsaď body na odpověď.',
	team: 'Odpovídá celý tým.'
} as const;

async function hostRoundCheck(r: RoundStartedHost) {
	const where = `host r${r.index} ${r.kind}/${r.mode}`;
	const ok = await host
		.getByText(new RegExp(`Kolo\\s*${r.index}\\s*z\\s*${r.total}`))
		.first()
		.waitFor({ state: 'visible', timeout: 5000 })
		.then(() => true)
		.catch(() => false);
	if (!ok) issue(where, `"Kolo ${r.index} z ${r.total}" not on the projector`);
	const want = r.mode === 'personal' ? 'Každý má jinou zprávu.' : ASK[r.kind];
	if (
		!(await host
			.getByText(want)
			.first()
			.isVisible()
			.catch(() => false))
	)
		issue(where, `"${want}" not on the projector`);
	if (
		r.secretLabel &&
		!(await host
			.getByText(/Tajné kolo/i)
			.first()
			.isVisible()
			.catch(() => false))
	)
		issue(where, 'secretLabel set but no "TAJNÉ KOLO" badge');
}

/** v1.3 field, not yet in this branch's copy of contracts/realtime.ts. */
type RoundEndedHostV13 = RoundEndedHost & {
	blitzCounts?: Record<string, { fake: number; real: number }> | null;
};

async function hostResultCheck(r: RoundStartedHost, e: RoundEndedHostV13) {
	const where = `host r${r.index} ${r.kind}/${r.mode} result`;
	await sleep(600);
	const text = await host
		.locator('main')
		.innerText()
		.catch(() => '');
	if (r.mode === 'personal') {
		if (!text.includes(`${e.answered} z ${e.players}`))
			issue(where, `personal result "${e.answered} z ${e.players}" not shown`);
	} else if (e.breakdown) {
		const line = e.breakdown.lines[0];
		if (line && !text.includes(line.slice(0, 20))) issue(where, `breakdown line "${line}" not shown`);
	}
	// v1.3.1: blitzCounts only on blitz rounds; null on personal ones and below 10 students (teacher not counted)
	const hasKey = 'blitzCounts' in e;
	if (r.kind !== 'blitz' && hasKey) issue(where, 'blitzCounts sent on a non-blitz round');
	if (r.kind === 'blitz') {
		const students = active().filter((x) => !x.teacher).length;
		if (!hasKey) issue(where, 'blitz round without blitzCounts (v1.3)');
		else if ((r.mode === 'personal' || students < 10) && e.blitzCounts !== null)
			issue(where, `blitzCounts must be null here, got ${JSON.stringify(e.blitzCounts)}`);
		else if (e.blitzCounts) {
			const swipes = active()
				.filter((x) => !x.teacher)
				.filter((x) => x.hub.callsTo('Answer').some((a) => a.args[0] === r.roundId && a.done?.ok)).length;
			for (const [card, n] of Object.entries(e.blitzCounts))
				if (n.fake + n.real !== swipes)
					classIssue(`blitzCounts ${card}: fake+real ${n.fake + n.real} ≠ ${swipes} students who swiped`);
			console.log(
				`[lesson] blitz r${r.index} blitzCounts ${JSON.stringify(e.blitzCounts)} (bars not drawn yet: frontend v1.3 pending)`
			);
		}
	}
	if (/NaN|undefined|null|\[object/.test(text))
		issue(
			where,
			`suspicious text on projector: ${text.match(/.{0,30}(NaN|undefined|null|\[object).{0,30}/)?.[0]}`
		);
}

async function reloadPlayerMidRound(ph: Phone, r: RoundStartedHost) {
	const p = ph.page;
	const beforeScore = ph.hub.last<RoundEndedPlayer>('RoundEndedPlayer')?.total;
	const answeredBefore = answeredRound(ph, r.roundId);
	const sidBefore = await p.evaluate((c) => sessionStorage.getItem(`hacek.sid.${c}`), code);
	ph.busyUntil = Date.now() + 8000;
	const joinsBefore = ph.hub.callsTo('Join').length;
	await p.reload();
	const sidAfter = await p.evaluate((c) => sessionStorage.getItem(`hacek.sid.${c}`), code);
	expect(sidAfter, 'sessionId reused after reload').toBe(sidBefore);
	await expect
		.poll(() => ph.hub.callsTo('Join').length > joinsBefore && ph.hub.callsTo('Join').at(-1)?.done?.ok, {
			timeout: 10_000
		})
		.toBe(true);
	const join = ph.hub.callsTo('Join').at(-1)!;
	const res = join.done!.result as { resumed: boolean };
	if ((join.args[0] as { sessionId: string }).sessionId !== sidBefore)
		issue(ph.label, 'Join after reload sent another sessionId');
	if (!res.resumed) issue(ph.label, 'Join after reload: resumed false');
	const kindText =
		r.kind === 'domain'
			? (ph.hub.last<RoundStartedPlayer>('RoundStartedPlayer')?.content as { prompt: string }).prompt
			: {
					tapFlag: 'Najdi háček',
					liveChat: 'Odpověz',
					var: 'Klepni, kde zastavit',
					domain: 'Vyber pravou adresu',
					blitz: 'Fake, nebo v pohodě',
					bet: 'Vyber a vsaď',
					team: 'Hlasuj za tým'
				}[r.kind];
	const back = await p
		.getByRole('heading', { name: kindText })
		.waitFor({ state: 'visible', timeout: 8000 })
		.then(() => true)
		.catch(() => false);
	if (!back) issue(ph.label, `after reload mid-round the round screen ("${kindText}") did not come back`);
	const resync = ph.hub
		.events<RoundStartedPlayer>('RoundStartedPlayer')
		.filter((e) => e.p.roundId === r.roundId)
		.at(-1)?.p;
	if (answeredBefore && resync && !resync.answered)
		issue(ph.label, 'resync RoundStartedPlayer.answered false after the phone answered');
	if (
		answeredBefore &&
		back &&
		!(await p
			.getByText(/^Odesláno/)
			.first()
			.isVisible()
			.catch(() => false))
	)
		issue(ph.label, 'after reload: answered round does not show "Odesláno"');
	// score in the top bar after the reload (between rounds) is checked by the next result screen
	if (beforeScore !== undefined) {
		const lb = ph.hub.last<Leaderboard>('Leaderboard');
		void lb;
	}
	ph.busyUntil = 0;
	test.info().annotations.push({ type: 'reload player', description: `r${r.index} resumed=${res.resumed}` });
}

async function pauseResume(r: RoundStartedHost) {
	const dock = host.getByRole('toolbar', { name: 'Ovládání hodiny' });
	const endsBefore = r.endsAt;
	await dock.getByRole('button', { name: 'Pauza' }).click();
	await expect(host.getByText('Čas kola stojí.')).toBeVisible({ timeout: 5000 });
	for (const ph of students().slice(0, 3))
		await expect(ph.page.getByText('Čas stojí.')).toBeVisible({ timeout: 5000 });
	await sleep(4000);
	await dock.getByRole('button', { name: 'Pokračovat' }).click();
	await expect(host.getByText('Čas kola stojí.')).toBeHidden({ timeout: 5000 });
	for (const ph of students().slice(0, 3))
		await expect(ph.page.getByText('Čas stojí.')).toBeHidden({ timeout: 5000 });
	await expect
		.poll(
			() =>
				hostHub
					.events<RoundStartedHost>('RoundStartedHost')
					.filter((e) => e.p.roundId === r.roundId)
					.at(-1)?.p.endsAt,
			{ timeout: 5000 }
		)
		.not.toBe(endsBefore);
	const shifted =
		Date.parse(
			hostHub
				.events<RoundStartedHost>('RoundStartedHost')
				.filter((e) => e.p.roundId === r.roundId)
				.at(-1)!.p.endsAt
		) - Date.parse(endsBefore);
	if (shifted < 3000) issue('host', `resume shifted endsAt by only ${shifted} ms after a ~4 s pause`);
	for (const ph of students().slice(0, 3)) {
		const pr = ph.hub
			.events<RoundStartedPlayer>('RoundStartedPlayer')
			.filter((e) => e.p.roundId === r.roundId);
		if (pr.length < 2) issue(ph.label, 'no RoundStartedPlayer resync after resume');
	}
}

async function reloadHostMidQuiz(r: RoundStartedHost) {
	const before = hostHub.callsTo('HostJoin').length;
	await host.reload();
	await expect
		.poll(() => hostHub.callsTo('HostJoin').length > before && hostHub.callsTo('HostJoin').at(-1)?.done?.ok, {
			timeout: 10_000
		})
		.toBe(true);
	const ok = await host
		.getByText(new RegExp(`Kolo\\s*${r.index}\\s*z\\s*${r.total}`))
		.first()
		.waitFor({ state: 'visible', timeout: 8000 })
		.then(() => true)
		.catch(() => false);
	if (!ok) {
		const ended = hostHub.events<RoundEndedHost>('RoundEndedHost').some((e) => e.p.roundId === r.roundId);
		if (!ended)
			issue('host', `after reload mid-round the projector does not show "Kolo ${r.index} z ${r.total}"`);
	}
	test.info().annotations.push({ type: 'reload host', description: `r${r.index} ok=${ok}` });
}
