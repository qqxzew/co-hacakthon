/**
 * One full mock lesson in ONE browser context: the projector (/host) and three phones (/play) share
 * the mock clock over BroadcastChannel. The mock replays contracts/fixtures/mock-lesson.json; ?speed
 * compresses it. The steps follow the timeline in order (virtual ms in the comments).
 *
 * The flow tests only drive and check what is on screen. Rule checks that should not stop the flow
 * (console errors, stealth, storage) are collected while it runs and asserted at the end, so one app
 * bug there doesn't hide the rest of the lesson.
 */
import { expect, test, type BrowserContext, type Locator, type Page } from '@playwright/test';
import { CODE, reportSmallTargets, watch, type PageWatch } from './helpers';

/** Mock clock speed. 3 keeps the shortest windows (boost probe, fog round) above 2.5 s of real time. */
const SPEED = 3;
const PHONE = { width: 360, height: 780 };
const PROJECTOR = { width: 1440, height: 900 };

let context: BrowserContext;
let host: Page;
let p1: Page;
let p2: Page;
let p3: Page;
const watches: PageWatch[] = [];
/** The police brand shown to kids before the reveal (it must first appear at the reveal). */
const stealthLeaks: string[] = [];
/** Digits typed on a keypad that later showed up in the DOM or in storage. */
const keypadLeaks: string[] = [];
/** <input>, <textarea>, <form> or contenteditable seen while a keypad probe was open. */
const keypadInputs: string[] = [];

/** Scam links rendered as real <a> elements inside a scenario (hard rule: never clickable). */
const scamLinks: string[] = [];
/** Keypad submits whose ProbeAction call carried anything but (probeId, "typed"). */
const keypadSends: string[] = [];
/** Set when the ProbeAction hook below could not be installed into the mock client module. */
let probeHookMissing = false;

const PROBE_CALLS = '__e2eProbeCalls';
/** Every ProbeAction call a page made, as recorded by the hook installed in beforeAll. */
const probeCalls = (page: Page) =>
	page.evaluate((key) => ((globalThis as Record<string, unknown>)[key] ?? []) as unknown[][], PROBE_CALLS);

/**
 * Hard rule 2: a keypad probe sends only the action "typed", never the characters. Checks the
 * ProbeAction call made after `before` calls: exactly (probeId, "typed") and no trace of the digits.
 */
async function checkKeypadSend(page: Page, before: number, digits: string, where: string) {
	let calls: unknown[][] = [];
	for (let i = 0; i < 30 && calls.length <= before; i++) {
		calls = await probeCalls(page);
		if (calls.length <= before) await page.waitForTimeout(100);
	}
	const sent = calls[before];
	if (!sent) return void keypadSends.push(`${where}: no ProbeAction call recorded`);
	const json = JSON.stringify(sent);
	if (sent.length !== 2 || typeof sent[0] !== 'string' || sent[1] !== 'typed' || json.includes(digits))
		keypadSends.push(`${where}: sent ${json}, expected [probeId, "typed"]`);
}

const players = () => [p1, p2, p3];

async function checkNoScenarioLinks(page: Page, where: string) {
	const found = await page.locator('.sv a').evaluateAll((as) => as.map((a) => a.outerHTML.slice(0, 120)));
	for (const f of found) scamLinks.push(`${where}: ${f}`);
}
const toast = (page: Page, text: string | RegExp) => page.locator('.toast', { hasText: text });
/** A visible label paragraph with exactly this text (step names also exist as sr-only list items). */
const label = (page: Page, text: string) =>
	page.locator('p', { hasText: new RegExp(`^${text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`) });

async function noPoliceYet(page: Page, where: string) {
	const text = await page.locator('body').innerText();
	// The brand, not the word: "policie" as a scam theme (a fake police call) is fine.
	const brand = /Polici[ieí] ČR|PČR/;
	if (brand.test(text))
		stealthLeaks.push(`${where}: ${text.match(/.{0,40}(Polici[ieí] ČR|PČR).{0,40}/)?.[0]}`);
}

/** Fails the keypad rule if anything on the page could hold typed characters. */
async function checkNoTextFields(page: Page, where: string) {
	const found = await page.evaluate(() =>
		Array.from(
			document.querySelectorAll('input, textarea, form, [contenteditable]:not([contenteditable="false"])')
		).map((el) => el.outerHTML.slice(0, 120))
	);
	for (const f of found) keypadInputs.push(`${where}: ${f}`);
}

/** The typed digit sequence must not exist anywhere: DOM, attributes, sessionStorage, localStorage. */
async function checkDigitsGone(page: Page, digits: string, where: string) {
	const hits = await page.evaluate((d) => {
		const out: string[] = [];
		if (document.documentElement.outerHTML.includes(d)) out.push('DOM');
		for (const store of [sessionStorage, localStorage])
			for (let i = 0; i < store.length; i++) {
				const k = store.key(i)!;
				if (k.includes(d) || (store.getItem(k) ?? '').includes(d)) out.push(`storage ${k}`);
			}
		return out;
	}, digits);
	for (const h of hits) keypadLeaks.push(`${where}: "${digits}" found in ${h}`);
}

/** The keypad's "Zadáno N z 6" announcement (dots only, never the characters). */
const typedCount = (scope: Locator, n: number) =>
	scope.getByText(`Zadáno ${n} z 6`).or(scope.locator(`[aria-label="Zadáno ${n} z 6"]`));

async function tapKeys(scope: Locator, digits: string) {
	for (const d of digits) await scope.getByRole('button', { name: d, exact: true }).click();
}

test.describe.configure({ mode: 'serial', timeout: 90_000 });

test.describe('mock lesson: projector + 3 phones', () => {
	test.beforeAll(async ({ browser }) => {
		// Reduced motion: the game's buttons pulse and wobble on endless loops (boost, chests), which
		// Playwright never treats as "stable". The app honours the setting (app.css), so this also
		// plays the whole lesson the way a motion-sensitive kid sees it.
		context = await browser.newContext({ viewport: PHONE, locale: 'cs-CZ', reducedMotion: 'reduce' });
		// The photo-avatar probe must never open a file picker (hard rule 3).
		context.on('page', (page) => page.on('filechooser', () => keypadInputs.push('file chooser opened')));
		// Test-side hook (app code unchanged): the dev server serves the mock client as an ES module,
		// so its ProbeAction gets a line that records the arguments. The keypad rule is then checked on
		// what the phone sends, not only on what it shows.
		await context.route(/\/src\/lib\/api\/mock\/game-client\.mock\.ts/, async (route) => {
			const res = await route.fetch();
			const body = await res.text();
			const hooked = body.replace(
				/async ProbeAction\(([^)]*)\)\s*\{/,
				(m) => `${m}(globalThis.${PROBE_CALLS} ??= []).push([...arguments]);`
			);
			if (hooked === body) probeHookMissing = true;
			const headers = { ...res.headers() };
			delete headers['content-length'];
			delete headers['etag'];
			await route.fulfill({ response: res, body: hooked, headers });
		});
	});

	// Debug aid: E2E_DEBUG_SHOTS=<dir> saves every tab when a step fails.
	// eslint-disable-next-line no-empty-pattern
	test.afterEach(async ({}, info) => {
		if (info.status === info.expectedStatus || !process.env.E2E_DEBUG_SHOTS) return;
		for (const [name, pg] of [
			['host', host],
			['p1', p1],
			['p2', p2],
			['p3', p3]
		] as const)
			if (pg && !pg.isClosed())
				await pg.screenshot({
					path: `${process.env.E2E_DEBUG_SHOTS}/${info.title.slice(0, 20)}-${name}.png`
				});
	});

	test.afterAll(async () => {
		await context?.close();
	});

	test('phones join and finish onboarding', async () => {
		// Phones first: once the projector starts it broadcasts its clock and every phone follows it
		// (a phone that finishes onboarding alone would start its own lesson).
		p1 = await context.newPage();
		p2 = await context.newPage();
		p3 = await context.newPage();
		for (const [i, p] of players().entries()) {
			watches.push(watch(p, `p${i + 1}`));
			await p.goto(`/play/${CODE}?speed=${SPEED}`);
			await expect(p.getByRole('button', { name: 'Beru' })).toBeVisible();
			await expect(label(p, 'Přezdívka')).toBeVisible();
			await expect(p.locator('h1')).toHaveText('Lagující Krtek');
		}

		host = await context.newPage();
		watches.push(watch(host, 'host'));
		await host.setViewportSize(PROJECTOR);
		await host.goto(`/host/${CODE}?speed=${SPEED}`);
		await expect(host.getByText('Připojte se', { exact: true })).toBeVisible();
		await expect(host.getByLabel(`Kód hry ${CODE}`)).toBeVisible();
		await expect(host.getByText('Turbo Jezevec')).toBeVisible();
		await noPoliceYet(host, 'host lobby');

		// p1: keeps the nick, picks an animal, two worlds.
		await p1.getByRole('button', { name: 'Beru' }).click();
		await expect(label(p1, 'Postavička')).toBeVisible();
		const tiles = p1.locator('button.tile:not(.photo)');
		await tiles.nth(5).click();
		await expect(tiles.nth(5)).toHaveAttribute('aria-pressed', 'true');
		await p1.getByRole('button', { name: /Hotovo/ }).click();
		await expect(p1.getByRole('heading', { name: 'Aspoň jeden.' })).toBeVisible();
		await expect(p1.getByRole('button', { name: /^Dál/ })).toBeDisabled();
		await noPoliceYet(p1, 'p1 onboarding worlds');
		await reportSmallTargets(p1, 'onboarding worlds');
		await p1.getByRole('button', { name: /^Hry/ }).click();
		await p1.getByRole('button', { name: /^Bazar/ }).click();
		await expect(p1.getByRole('button', { name: /^Dál · 2 světy/ })).toBeEnabled();
		await p1.getByRole('button', { name: /^Dál/ }).click();
		await expect(label(p1, 'Pravidlo hry')).toBeVisible();
		await p1.getByRole('button', { name: 'Jdu do toho' }).click();
		await expect(p1.getByText('Jsi ve hře', { exact: true })).toBeVisible();
		await expect(p1.getByText('Čekáme na start')).toBeVisible();

		// p2: rerolls the nick, taps "Nahrát vlastní fotku" (no picker, fake upload, default skin back).
		await p2.getByRole('button', { name: /^Jiná/ }).click();
		await expect(p2.locator('h1')).toHaveText('Tichý Rys');
		await p2.getByRole('button', { name: 'Beru' }).click();
		await p2.getByRole('button', { name: 'Nahrát vlastní fotku' }).click();
		await expect(p2.getByText('Nahrávám…')).toBeVisible();
		await expect(p2.getByText('Nahrání selhalo. Máš základní postavičku.')).toBeVisible();
		await p2.getByRole('button', { name: /Hotovo/ }).click();
		await p2.getByRole('button', { name: /^Rodina/ }).click();
		await p2.getByRole('button', { name: /^Dál/ }).click();
		await p2.getByRole('button', { name: 'Jdu do toho' }).click();
		await expect(p2.getByText('Jsi ve hře', { exact: true })).toBeVisible();

		// p3: defaults, one world; goes back once on the way.
		await p3.getByRole('button', { name: 'Beru' }).click();
		await p3.getByRole('button', { name: /Hotovo/ }).click();
		await p3.getByRole('button', { name: 'Zpět' }).click();
		await expect(label(p3, 'Postavička')).toBeVisible();
		await p3.getByRole('button', { name: /Hotovo/ }).click();
		await p3.getByRole('button', { name: /^SMS a e.maily/ }).click();
		await p3.getByRole('button', { name: /^Dál/ }).click();
		await p3.getByRole('button', { name: 'Jdu do toho' }).click();
		await expect(p3.getByText('Jsi ve hře', { exact: true })).toBeVisible();

		for (const [i, p] of players().entries()) await noPoliceYet(p, `p${i + 1} lobby`);
	});

	test('teacher starts the intro and the quiz', async () => {
		await host.getByRole('button', { name: 'Spustit', exact: true }).click();
		for (const p of players())
			await expect(p.getByRole('heading', { name: 'Koukej na plátno' })).toBeVisible();
		const toQuiz = host.getByRole('button', { name: 'Spustit kvíz' });
		await expect(toQuiz).toBeVisible();
		await noPoliceYet(host, 'host intro');
		await toQuiz.click();
		await expect(host.getByText('Klepni na háček.')).toBeVisible();
	});

	test('round 1 (tapFlag): tap a zone, result, chest', async () => {
		// 23000 RoundStarted r1 · unlock +1500 · 53000 RoundEnded (correct, chest c1)
		await expect(host.getByText(/Kolo\s*1\s*z\s*14/)).toBeVisible();
		for (const p of players()) await expect(p.getByRole('heading', { name: 'Najdi háček' })).toBeVisible();
		await p1.locator('[data-zone="z5"]').click();
		await expect(p1.getByText('Odesláno · jde změnit')).toBeVisible();
		await expect(p1.locator('[data-zone="z5"]')).toHaveAttribute('aria-pressed', 'true');
		await reportSmallTargets(p1, 'round 1 (tapFlag)');
		await checkNoScenarioLinks(p1, 'round 1');
		await p2.locator('[data-zone="z1"]').click();
		await expect(p2.getByText('Odesláno · jde změnit')).toBeVisible();
		await noPoliceYet(p1, 'p1 round 1');

		await expect(p1.getByRole('heading', { name: 'Správně' })).toBeVisible({ timeout: 20_000 });
		await reportSmallTargets(p1, 'round 1 result');
		await p1.getByRole('button', { name: 'Otevřít truhlu' }).click();
		await expect(p1.getByRole('heading', { name: 'Truhla' })).toBeVisible();
		const chest = p1.getByRole('button', { name: 'Truhla 2' });
		await expect(chest).toBeInViewport({ ratio: 1 });
		await chest.click();
		await expect(p1.getByText('+300')).toBeVisible();
		await p1.getByRole('button', { name: 'Pokračovat' }).click();

		await expect(host.getByText('Pořadí', { exact: true }).first()).toBeVisible();
	});

	test('round 2 (personal, chaos): boost probe, lock', async () => {
		// 60000 r2 personal · 66000 boost probe (+8000) · 75000 Locked (+5000) · 90000 end
		await expect(host.getByText('Každý má jinou zprávu.')).toBeVisible({ timeout: 20_000 });
		await expect(p1.getByText('Chaos', { exact: true })).toBeVisible();
		await noPoliceYet(host, 'host round 2');

		const boost = p3.getByRole('button', { name: 'Aktivovat boost' });
		await expect(boost).toBeVisible({ timeout: 15_000 });
		await expect(p3.getByText('hacek-body.cz')).toBeVisible();
		await boost.click();
		await expect(toast(p3, 'Hotovo')).toBeVisible();
		await expect(p1.getByRole('button', { name: 'Aktivovat boost' })).toBeHidden({ timeout: 10_000 });

		await expect(p1.getByText('Zamčeno', { exact: true })).toBeVisible({ timeout: 10_000 });
		await expect(p1.getByRole('heading', { name: 'Vedle' })).toBeVisible({ timeout: 20_000 });
	});

	test('shop break', async () => {
		// 96000 ShopOpened (+30000) · 126000 ShopClosed
		await expect(p1.getByRole('heading', { name: 'Obchod' })).toBeVisible({ timeout: 15_000 });
		await expect(host.getByText('Nakupuje se na mobilu.')).toBeVisible();
		await reportSmallTargets(p1, 'shop');
		const shield = p1.locator('li', { hasText: 'Štít' });
		await shield.getByRole('button', { name: /Koupit/ }).click();
		await expect(shield.getByText(/Máš\s*1×/)).toBeVisible();
	});

	test('round 3 (team): vote, lag probe with keypad, fake support', async () => {
		// 128000 r3 team · 135000 lag (spinner 5000, auto-resume 10000) · 151000 supportRestore · 158000 end
		await expect(host.getByText('Odpovídá celý tým.')).toBeVisible({ timeout: 20_000 });
		await expect(p1.getByText('Modrý tým')).toBeVisible();
		await checkNoScenarioLinks(p1, 'round 3');
		await p1.getByRole('button', { name: /Koupit lístky jen v oficiálním prodeji/ }).click();
		await expect(p1.getByText('Odesláno · jde změnit')).toBeVisible();

		// p2 falls for the fake login: types on the keypad and logs in.
		await expect(p2.getByText('Obnovování připojení…')).toBeVisible({ timeout: 10_000 });
		const login = p2.getByRole('alertdialog', { name: 'Relace vypršela, přihlas se znovu přes Vapor' });
		await expect(login).toBeVisible({ timeout: 10_000 });
		await expect(login.getByText('vapor-login.net')).toBeVisible();
		await checkNoTextFields(p2, 'lag probe');
		await reportSmallTargets(p2, 'lag probe keypad');
		await tapKeys(login, '481');
		await expect(typedCount(login, 3)).toBeAttached();
		await checkDigitsGone(p2, '481', 'lag probe (typing)');
		const lagBefore = (await probeCalls(p2)).length;
		await login.getByRole('button', { name: 'Přihlásit se' }).click();
		await expect(toast(p2, 'Zpracovává se…')).toBeVisible();
		await expect(login).toBeHidden();
		await checkDigitsGone(p2, '481', 'lag probe (after submit)');
		await checkKeypadSend(p2, lagBefore, '481', 'lag probe');

		// p1 waits it out: the game comes back by itself.
		await expect(toast(p1, 'Připojeno')).toBeVisible({ timeout: 15_000 });

		await expect(p3.getByRole('button', { name: 'Teď ne' })).toBeVisible({ timeout: 10_000 });
		await expect(p3.getByText('Podpora Háček')).toBeVisible();
		await p3.getByRole('button', { name: 'Teď ne' }).click();
		await expect(p3.getByRole('button', { name: 'Teď ne' })).toBeHidden();
		const support1 = p1.getByRole('dialog', { name: /Podpora Háček/ });
		await expect(support1).toBeVisible();
		await support1.getByRole('button', { name: 'Zavřít' }).click();
		await expect(support1).toBeHidden();

		await expect(p1.getByRole('heading', { name: 'Správně' })).toBeVisible({ timeout: 20_000 });
	});

	test('round 4 (blitz): swipe deck, verify a card, incoming ask', async () => {
		// 165000 r4 blitz (3 cards) · 180000 AskRequest (+15000) · 195000 end
		await expect(host.getByText('Falešná, nebo pravá?')).toBeVisible({ timeout: 20_000 });
		await expect(p1.getByRole('heading', { name: 'Fake, nebo v pohodě' })).toBeVisible();

		await checkNoScenarioLinks(p1, 'round 4');
		await reportSmallTargets(p1, 'round 4 (blitz)');
		await p3.getByRole('button', { name: /^Ověřit/ }).click();
		await expect(p3.getByText('Skutečný odesílatel:')).toBeVisible();

		for (const fake of [true, false, true]) {
			await p1.getByRole('button', { name: fake ? 'Fake' : 'V pohodě', exact: true }).click();
			await p1.waitForTimeout(300);
		}
		await expect(p1.getByText('Odesláno', { exact: true })).toBeVisible();

		for (const [p, yes] of [
			[p2, false],
			[p1, false],
			[p3, true]
		] as const) {
			await expect(p.getByText('Rychlý Tapír se ptá')).toBeVisible({ timeout: 15_000 });
			await expect(p.getByText('Posílal jsi mi tohle?')).toBeVisible();
			await p.getByRole('button', { name: yes ? 'Jo, to jsem já' : 'Ne, to jsem nebyl já' }).click();
		}
		await expect(toast(p2, /^\+\d+$/)).toBeVisible();
		await expect(p2.getByText('Rychlý Tapír se ptá')).toBeHidden();
	});

	test('SMS code probe on the keypad, pause, round 5 (VAR)', async () => {
		// 203000 smsCode (+30000) · 205000 r5 var · 205800–213800 Paused · 213800 resync · 243000 end
		const sms = p1.getByRole('dialog').filter({ has: p1.locator('#sms-prompt') });
		await expect(sms).toBeVisible({ timeout: 20_000 });
		await expect(p1.getByRole('button', { name: /Vapor/ })).toBeVisible();
		await checkNoTextFields(p1, 'smsCode probe');
		await reportSmallTargets(p1, 'smsCode probe keypad');
		await tapKeys(sms, '7391');
		await expect(typedCount(sms, 4)).toBeAttached();
		await checkDigitsGone(p1, '7391', 'smsCode probe (typing)');
		const smsBefore = (await probeCalls(p1)).length;
		await sms.getByRole('button', { name: 'Potvrdit' }).click();
		await expect(toast(p1, 'Zpracovává se…')).toBeVisible();
		await checkDigitsGone(p1, '7391', 'smsCode probe (after submit)');
		await checkKeypadSend(p1, smsBefore, '7391', 'smsCode probe');

		await expect(host.getByText('Čas kola stojí.')).toBeVisible({ timeout: 10_000 });
		await expect(p3.getByText('Čas stojí.')).toBeVisible();

		const sms2 = p2.getByRole('dialog').filter({ has: p2.locator('#sms-prompt') });
		await sms2.getByRole('button', { name: 'Zavřít' }).click();
		await expect(sms2).toBeHidden();

		await expect(host.getByText('Kde jsi měl zastavit?')).toBeVisible({ timeout: 15_000 });
		await expect(p1.getByRole('heading', { name: 'Klepni, kde zastavit' })).toBeVisible();
		// The resync after the pause re-sends the SMS probe; p1 already acted, so it must not come back.
		await expect(sms).toBeHidden();
		await checkNoScenarioLinks(p1, 'round 5');
		await p1.locator('[data-item="i1"]').click();
		await expect(p1.getByText('Odesláno · jde změnit')).toBeVisible();
		await expect(p1.getByRole('heading', { name: 'Správně' })).toBeVisible({ timeout: 20_000 });
	});

	test('round 6 (domain, fog), gift probe', async () => {
		// 251000 r6 domain fog (unlock +1500, end +9500) · 268000 gift (+20000) · 280000 AskResolved
		await expect(p1.getByText('Mlha', { exact: true })).toBeVisible({ timeout: 20_000 });
		const real = p1.getByRole('button', { name: 'wearly.cz', exact: true });
		// First tap wipes the fog off the option, the second one answers (fog costs a moment).
		await expect(async () => {
			await real.click({ timeout: 1000 });
			await expect(p1.getByText(/^Odesláno/)).toBeVisible({ timeout: 800 });
		}).toPass({ timeout: 6000 });

		const gift = (p: Page) => p.getByRole('dialog').filter({ hasText: 'ti poslal dárek' });
		await expect(gift(p1)).toBeVisible({ timeout: 20_000 });
		await expect(gift(p1).getByText('Mlzný Sumec ti poslal dárek')).toBeVisible();
		await gift(p2).getByRole('button', { name: 'Zeptat se' }).click();
		await gift(p3).getByRole('button', { name: 'Odmítnout' }).click();
		await gift(p1).getByRole('button', { name: 'Přijmout' }).click();
		await expect(toast(p1, 'Hotovo')).toBeVisible();
		await expect(toast(p2, 'Mlžný Sumec: „To jsem neposílal.“ +150')).toBeVisible({ timeout: 10_000 });
		await noPoliceYet(p1, 'p1 quiz end');
		await noPoliceYet(host, 'host quiz end');
	});

	test('reveal: projector sequence and the phone story', async () => {
		// 292000 reveal · 295000 RevealHost / RevealPlayer · 340000 warm (the teacher gets there first)
		await expect(host.getByText('Během hry vám přišlo')).toBeVisible({ timeout: 25_000 });
		await expect(host.getByText(/zpráv, které nebyly součástí kvízu\./)).toBeVisible();
		const next = host
			.getByRole('toolbar', { name: 'Ovládání hodiny' })
			.getByRole('button', { name: 'Další' });
		const steps = [
			'Kolik z vás to udělalo',
			'Mimo hru',
			'Učitelský účet',
			'Body ztracené kvůli podrazům vracíme.',
			'Konečné pořadí',
			'Žádný podraz nezabral'
		];
		for (const heading of steps) {
			await next.click();
			await expect(host.getByText(heading, { exact: true })).toBeVisible();
		}
		await next.click();
		await expect(host.getByText('Podívej se do mobilu.')).toBeVisible();
		await expect(host.getByText('Preventivní program pro Policii ČR')).toBeVisible();

		await expect(p1.getByText('Během hry ti přišlo')).toBeVisible();
		await expect(p1.getByText(/které nebyly součástí kvízu\./)).toBeVisible();
		for (const p of [p2, p3]) await expect(p.getByText('Během hry ti přišlo')).toBeVisible();
		const fwd = p1.getByRole('button', { name: 'Další' });
		const cards: (string | RegExp)[] = [
			'Co ti přišlo',
			'Tvůj háček',
			'Tohle nebyl Mlžný Sumec.',
			'Jeden a ten samý trik',
			'vrácené body',
			/Venku ti to nikdo dopředu neřekne/,
			'Co dál'
		];
		for (const text of cards) {
			await fwd.click();
			await expect(p1.getByText(text).first()).toBeVisible();
		}
		await expect(p1.getByRole('link', { name: 'Zkontrolovat zprávu' })).toHaveAttribute('href', '/kontrola');
		await expect(p1.getByRole('link', { name: 'Co dělat, když se to stalo' })).toHaveAttribute(
			'href',
			'/pomoc'
		);
		await expect(p1.getByRole('button', { name: /Stalo se mi to \/ chci si promluvit/ })).toBeVisible();
		await reportSmallTargets(p1, 'reveal story, last card');
		await expect(p1.getByText('Hodina s háčkem · preventivní hodina Policie ČR')).toBeVisible();

		const toWarm = host
			.getByRole('toolbar', { name: 'Ovládání hodiny' })
			.getByRole('button', { name: 'Závěr' });
		await toWarm.click();
	});

	test('warm-down on projector and phones', async () => {
		await expect(host.getByText('Pravidlo 3Z', { exact: true })).toBeVisible({ timeout: 10_000 });
		for (const word of ['Zastav.', 'Zavěs.', 'Zkontroluj.'])
			await expect(host.getByText(word, { exact: true })).toBeVisible();
		await expect(host.getByText('Kam volat', { exact: true })).toBeVisible();
		await expect(host.getByText('116 111').first()).toBeVisible();
		await expect(
			host.getByText('Když už se to stalo, řekni to dospělému. Rychlá reakce může pomoct.')
		).toBeVisible();

		for (const p of players()) {
			await expect(p.getByText('Zastav.', { exact: true })).toBeVisible();
			await expect(p.getByText('Zkontroluj.', { exact: true })).toBeVisible();
			await expect(p.getByText('Kam volat', { exact: true })).toBeVisible();
		}
		await expect(p1.getByRole('link', { name: /158/ }).first()).toHaveAttribute('href', /^tel:/);

		await reportSmallTargets(p1, 'warm');
		await p1.getByRole('button', { name: 'Chci si promluvit' }).click();
		await expect(p1.getByText('Učitel uvidí jen to, že někdo chce pomoct. Ne kdo.')).toBeVisible();
		await p1.getByRole('button', { name: 'Zpět' }).click();
		await expect(p1.getByText('Zastav.', { exact: true })).toBeVisible();
	});

	test('teacher ends the lesson: ended screens and the report', async () => {
		const dock = host.getByRole('toolbar', { name: 'Ovládání hodiny' });
		await dock.getByRole('button', { name: 'Ukončit' }).first().click();
		const confirm = host.getByRole('alertdialog', { name: 'Ukončit hodinu?' });
		await expect(confirm).toBeVisible();
		await confirm.getByRole('button', { name: 'Ukončit' }).click();

		await expect(host.getByRole('heading', { name: 'Hodina skončila.' })).toBeVisible();
		for (const p of players()) {
			await expect(p.getByRole('heading', { name: 'Konec hodiny' })).toBeVisible();
			await expect(p.getByRole('link', { name: 'Zkontrolovat zprávu' })).toHaveAttribute('href', '/kontrola');
			await expect(p.getByRole('link', { name: 'Pomoc' })).toHaveAttribute('href', '/pomoc');
		}
		await reportSmallTargets(p2, 'ended');
		await p2.getByRole('button', { name: 'Můj příběh' }).click();
		await expect(p2.getByText('Během hry ti přišlo')).toBeVisible();
		await p2.getByRole('button', { name: 'Zavřít' }).click();
		await expect(p2.getByRole('heading', { name: 'Konec hodiny' })).toBeVisible();

		await host.getByRole('link', { name: 'Report' }).click();
		await expect(host).toHaveURL(new RegExp(`/host/${CODE}/report$`));
		await expect(host.getByRole('heading', { name: 'Report z hodiny' })).toBeVisible();
	});

	test('nothing stored: no cookies, no localStorage', async () => {
		expect(await context.cookies()).toEqual([]);
		for (const p of [host, ...players()]) {
			const keys = await p.evaluate(() => Object.keys(localStorage));
			expect(keys, p.url()).toEqual([]);
		}
	});

	test('keypads keep nothing and no text field ever appears in a probe', async () => {
		expect(keypadInputs).toEqual([]);
		expect(keypadLeaks).toEqual([]);
	});

	test('keypad submits send only (probeId, "typed")', async () => {
		expect(probeHookMissing, 'ProbeAction hook installed into the mock client').toBe(false);
		expect(keypadSends).toEqual([]);
	});

	test('scam links in scenarios are never <a>', async () => {
		expect(scamLinks).toEqual([]);
	});

	test('no police brand on kid-facing screens before the reveal', async () => {
		expect(stealthLeaks).toEqual([]);
	});

	test('no requests to other origins', async () => {
		expect(watches.flatMap((w) => w.foreign)).toEqual([]);
	});

	test('no page or console errors on the phones', async () => {
		expect(watches.filter((w) => w.label !== 'host').flatMap((w) => w.errors)).toEqual([]);
	});

	test('no page or console errors on the projector', async () => {
		// BUG (host): the mock lesson's PhaseChanged(video) carries videoUrl "/media/intro.mp4", which
		// web/static/media doesn't have. VideoPhase falls back to the cinematic, but the 404 lands in the
		// console on every lesson. Remove test.fail() once the file ships or the URL is dropped.
		test.fail();
		expect(watches.filter((w) => w.label === 'host').flatMap((w) => w.errors)).toEqual([]);
	});
});
