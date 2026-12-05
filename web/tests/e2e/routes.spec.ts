/**
 * Every route at phone and desktop width: no errors, no sideways scroll, no dead internal links,
 * no cookies or localStorage (hard rules 10/1), nothing loaded from another origin (no CDNs).
 */
import { expect, test, type Page } from '@playwright/test';
import {
	ALLOWED_TEL,
	CODE,
	brokenAnchors,
	brokenLinks,
	telLinks,
	reportSmallTargets as report,
	horizontalOverflow,
	internalLinks,
	overflowCulprits,
	settle,
	storageState,
	watch
} from './helpers';

const ARTICLE = 'kuryr-na-bazaru';

interface Route {
	path: string;
	/** Visible main heading, where the page has one. */
	h1?: RegExp;
}

const ROUTES: Route[] = [
	{ path: '/', h1: /./ },
	{ path: '/start', h1: /Založit hodinu/ },
	{ path: '/pro-skoly', h1: /./ },
	{ path: '/pomoc', h1: /./ },
	{ path: '/kontrola', h1: /Kontrola zprávy/ },
	{ path: '/jak-to-funguje', h1: /./ },
	{ path: '/clanky', h1: /Články/ },
	{ path: `/clanky/${ARTICLE}`, h1: /./ },
	{ path: '/statistiky', h1: /./ },
	{ path: '/novinky', h1: /Novinky/ },
	{ path: '/play', h1: /Kód hry/ },
	{ path: `/play/${CODE}`, h1: /./ },
	{ path: `/host/${CODE}` },
	{ path: `/host/${CODE}/report`, h1: /Report z hodiny/ },
	{ path: '/admin/login', h1: /./ }
];

const VIEWPORTS = [
	{ name: 'phone', width: 360, height: 780 },
	{ name: 'desktop', width: 1440, height: 900 }
] as const;

for (const vp of VIEWPORTS) {
	test.describe(`${vp.name} ${vp.width}×${vp.height}`, () => {
		test.use({ viewport: { width: vp.width, height: vp.height } });

		for (const route of ROUTES) {
			test(`${route.path}`, async ({ page, context, request }) => {
				const w = watch(page, `${vp.name} ${route.path}`);
				const res = await page.goto(route.path, { waitUntil: 'load' });
				expect(res?.status(), 'document status').toBeLessThan(400);
				await settle(page, 1200);

				if (route.h1) await expect(page.locator('h1').first()).toHaveText(route.h1);

				const { scrollWidth, clientWidth } = await horizontalOverflow(page);
				const culprits = scrollWidth > clientWidth ? await overflowCulprits(page) : [];
				expect(scrollWidth, `no horizontal scroll (${culprits.join(', ')})`).toBeLessThanOrEqual(clientWidth);

				const links = await internalLinks(page);
				expect(await brokenLinks(request, links), 'internal links answer < 400').toEqual([]);
				expect(await brokenAnchors(page, request), 'every #fragment link has its target id').toEqual([]);
				const tels = (await telLinks(page)).filter((t) => !ALLOWED_TEL.has(t));
				expect(tels, 'tel: links only to 158, 112, 116 111, 116 006').toEqual([]);

				const st = await storageState(page, context);
				expect(st.localStorageKeys, 'localStorage stays empty').toEqual([]);
				if (!route.path.startsWith('/admin')) expect(st.cookies, 'no cookies outside /admin').toEqual([]);

				expect(w.foreign, 'no requests to other origins').toEqual([]);
				expect(w.errors, 'no page or console errors').toEqual([]);
			});
		}
	});
}

/** Reads the visible text of the whole page, including the result area that loads late. */
const bodyText = (page: Page) => page.locator('body').innerText();

test.describe('/kontrola check', () => {
	for (const vp of VIEWPORTS) {
		test(`disclaimer after a check, never "bezpečn" (${vp.name})`, async ({ page, context }) => {
			await page.setViewportSize({ width: vp.width, height: vp.height });
			const w = watch(page, `kontrola ${vp.name}`);
			await page.goto('/kontrola', { waitUntil: 'load' });
			await settle(page);
			expect(await bodyText(page)).not.toMatch(/bezpečn/i);

			// Sample 1 (marketplace scam) → findings. Sample 2 (coach message) → "no known trick" result,
			// the state where a "safe" verdict would most likely slip in.
			const samples = [
				{ label: 'Kupující z bazaru', result: 'Nalezené triky' },
				{ label: 'Zpráva od trenéra', result: 'Žádný známý trik jsme nenašli' }
			];
			for (const sample of samples) {
				const again = page.getByRole('button', { name: 'Zkontrolovat jinou zprávu' });
				if (await again.isVisible()) await again.click();
				await expect(page.getByText('Odpovídá AI, může se mýlit.')).toBeHidden();
				await page.getByRole('button', { name: sample.label }).click();
				await expect(page.locator('#kontrola-text')).not.toHaveValue('');
				await page.getByRole('button', { name: 'Zkontrolovat', exact: true }).click();
				await expect(page.getByRole('heading', { name: sample.result })).toBeVisible({ timeout: 15_000 });
				await expect(page.getByText('Odpovídá AI, může se mýlit.')).toBeVisible();
				const text = await bodyText(page);
				expect(text, `no "bezpečn" after "${sample.label}"`).not.toMatch(/bezpečn/i);
				const { scrollWidth, clientWidth } = await horizontalOverflow(page);
				expect(scrollWidth).toBeLessThanOrEqual(clientWidth);
			}
			// The form is a textarea for pasted text: nothing of it lands in storage.
			expect((await storageState(page, context)).localStorageKeys).toEqual([]);
			expect(await context.cookies()).toEqual([]);
			expect(w.foreign).toEqual([]);
			expect(w.errors).toEqual([]);
		});
	}
});

test.describe('/play tap targets at 360', () => {
	test.use({ viewport: { width: 360, height: 780 } });

	test('code entry', async ({ page }) => {
		const w = watch(page, 'tap /play');
		await page.goto('/play', { waitUntil: 'load' });
		await settle(page, 1000);
		await report(page, '/play');
		expect(w.errors).toEqual([]);
	});

	test('onboarding steps', async ({ page }) => {
		const w = watch(page, `tap /play/${CODE}`);
		await page.goto(`/play/${CODE}`, { waitUntil: 'load' });
		await expect(page.getByRole('button', { name: 'Beru' })).toBeVisible();
		await settle(page, 500);
		await report(page, 'onboarding: nick');
		await page.getByRole('button', { name: 'Beru' }).click();
		await expect(page.getByRole('button', { name: /Hotovo/ })).toBeVisible();
		await settle(page, 400);
		await report(page, 'onboarding: avatar');
		await page.getByRole('button', { name: /Hotovo/ }).click();
		await page.getByRole('button', { name: /Hry/ }).click();
		await settle(page, 400);
		await report(page, 'onboarding: worlds');
		await page.getByRole('button', { name: /^Dál/ }).click();
		await expect(page.getByRole('button', { name: 'Jdu do toho' })).toBeVisible();
		await settle(page, 400);
		await report(page, 'onboarding: rules');
		expect(w.errors).toEqual([]);
	});
});

/** Error and edge states that the mocks expose through magic codes (see lib/api/mock/*). */
test.describe('error states', () => {
	const STATES = [
		{ path: '/play/ZZZZZZ', viewport: 'phone', text: 'Hra skončila' },
		{ path: '/play/XXXXXX', viewport: 'phone', text: 'Hra už běží' },
		{ path: '/host/ZZZZZZ', viewport: 'desktop', text: 'Hodina skončila.' },
		{
			path: `/host/${CODE}?mocktoken=0`,
			viewport: 'desktop',
			text: 'Tuhle hodinu můžete řídit jen z prohlížeče, kde jste ji založili.'
		},
		{ path: '/host/HHHHHH/report', viewport: 'desktop', text: 'Hodina ještě běží.' },
		{ path: '/host/ZZZZZZ/report', viewport: 'desktop', text: 'Report už není k dispozici.' },
		{
			path: '/host/MALAQQ/report',
			viewport: 'phone',
			text: 'Ve třídě bylo méně než 10 hráčů. Report proto ukazuje jen pořadí, bez čísel.'
		}
	] as const;

	for (const st of STATES) {
		test(`${st.path}`, async ({ page }) => {
			const vp = VIEWPORTS.find((v) => v.name === st.viewport)!;
			await page.setViewportSize({ width: vp.width, height: vp.height });
			const w = watch(page, st.path);
			await page.goto(st.path, { waitUntil: 'load' });
			await expect(page.getByText(st.text, { exact: true }).first()).toBeVisible();
			const { scrollWidth, clientWidth } = await horizontalOverflow(page);
			expect(scrollWidth).toBeLessThanOrEqual(clientWidth);
			expect(w.errors).toEqual([]);
		});
	}

	test('/play code entry: unknown code, the input keeps focus', async ({ page }) => {
		// BUG (play): the code input is disabled while the code is checked, so it loses focus; after
		// "Hra s tímhle kódem neexistuje." the phone keyboard is gone and the kid has to tap the tiles
		// again. Remove test.fail() once focus returns to the input after a failed check.
		test.fail();
		await page.setViewportSize({ width: 360, height: 780 });
		const w = watch(page, '/play entry');
		await page.goto('/play', { waitUntil: 'networkidle' });
		await page.keyboard.type('ZZZZZZ');
		await expect(page.getByText('Hra s tímhle kódem neexistuje.')).toBeVisible();
		await expect(page).toHaveURL(/\/play$/);
		expect(w.errors).toEqual([]);
		await expect(page.locator('input')).toBeFocused({ timeout: 2000 });
	});

	test('/play code entry: a character outside the code alphabet', async ({ page }) => {
		await page.setViewportSize({ width: 360, height: 780 });
		const w = watch(page, '/play entry bad char');
		await page.goto('/play', { waitUntil: 'networkidle' });
		await page.locator('input').click();
		await page.keyboard.type('K7M2Q1');
		await expect(page.getByText('Tenhle znak v kódu není.')).toBeVisible();
		await expect(page.locator('input')).toHaveValue('K7M2Q');
		await expect(page).toHaveURL(/\/play$/);
		expect(w.errors).toEqual([]);
	});

	test('/play code entry: a valid code opens the game', async ({ page }) => {
		await page.setViewportSize({ width: 360, height: 780 });
		const w = watch(page, '/play entry ok');
		await page.goto('/play', { waitUntil: 'networkidle' });
		await page.keyboard.type(CODE.toLowerCase());
		await expect(page).toHaveURL(new RegExp(`/play/${CODE}$`));
		await expect(page.getByRole('button', { name: 'Beru' })).toBeVisible();
		expect(w.errors).toEqual([]);
	});

	test('unknown article answers 404 with a page', async ({ page }) => {
		const w = watch(page, '/clanky/neexistuje', [/status of 404/]);
		const res = await page.goto('/clanky/neexistuje', { waitUntil: 'load' });
		expect(res?.status()).toBe(404);
		await expect(page.locator('h1').first()).toBeVisible();
		expect(w.errors).toEqual([]);
	});
});

test('report: shares are rounded to 10 % and the class is at least 10 players', async ({ page }) => {
	await page.setViewportSize({ width: 1440, height: 900 });
	await page.goto(`/host/${CODE}/report`, { waitUntil: 'load' });
	await expect(page.getByRole('heading', { name: 'Report z hodiny' })).toBeVisible();
	const text = await page.locator('main').innerText();
	const shares = [...text.matchAll(/(\d+)\s?%/g)].map((m) => Number(m[1]));
	expect(shares.length).toBeGreaterThan(0);
	expect(shares.filter((n) => n % 10 !== 0)).toEqual([]);

	await page.goto('/host/MALAQQ/report', { waitUntil: 'load' });
	await expect(page.getByRole('heading', { name: 'Report z hodiny' })).toBeVisible();
	const small = await page.locator('main').innerText();
	expect(small, 'no percentages for a class under 10').not.toMatch(/\d\s?%/);
});
