/**
 * Admin (BFF over the mock API): login, create and edit a scenario, the real-brand validation, approve,
 * logout. The admin session cookie is the only cookie the app may set. Each run uses a fresh scenario
 * id, because the mock API keeps its records in the dev server's memory.
 */
import { expect, test, type Page } from '@playwright/test';
import { watch } from './helpers';

const PASSWORD = process.env.E2E_ADMIN_PASSWORD ?? 'change-me';

test.use({ viewport: { width: 1440, height: 900 } });

/**
 * The form-action failures this test triggers on purpose (wrong password, validation) answer 400, and
 * Chrome logs every 4xx fetch as a console error. Those lines are expected; anything else is not.
 */
const EXPECTED_400 = [/Failed to load resource: the server responded with a status of 400/];

/** Waits for hydration: a <select> changed before it is reset (see the bug test below). */
const open = (page: Page, url: string) => page.goto(url, { waitUntil: 'networkidle' });

async function login(page: Page) {
	await open(page, '/admin/login');
	await page.locator('#password').fill(PASSWORD);
	await Promise.all([
		page.waitForURL((u) => u.pathname === '/admin'),
		page.locator('button[type=submit]').click()
	]);
}

const path = (page: Page) => new URL(page.url()).pathname;
const params = (page: Page) => new URL(page.url()).searchParams;

async function submitScenario(page: Page) {
	await Promise.all([
		page.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/admin/scenarios/')),
		page.locator('button[form="scenario-form"][type=submit]').click()
	]);
}

test('admin: login, scenario edit with brand validation, approve, logout', async ({ page, context }) => {
	test.setTimeout(90_000);
	const w = watch(page, 'admin', EXPECTED_400);
	const id = `sc-e2e-${Date.now().toString(36)}`;

	await test.step('logged out → login page with next', async () => {
		await open(page, '/admin/scenarios');
		await expect(page).toHaveURL(/\/admin\/login\?next=%2Fadmin%2Fscenarios$/);
		expect(await context.cookies()).toEqual([]);
	});

	await test.step('wrong password, then the right one', async () => {
		await page.locator('#password').fill('nope-nope');
		await page.locator('button[type=submit]').click();
		const msg = page.locator('#login-msg');
		await expect(msg).not.toBeEmpty();
		test.skip(
			/Příliš mnoho|zkuste to za/i.test(await msg.innerText()),
			'Admin login is rate-limited for this client (another run locked it for 15 min).'
		);
		await expect(msg).toContainText('Heslo nesedí');
		expect(await context.cookies()).toEqual([]);

		await page.locator('#password').fill(PASSWORD);
		await Promise.all([
			page.waitForURL((u) => u.pathname === '/admin/scenarios'),
			page.locator('button[type=submit]').click()
		]);
		const cookies = await context.cookies();
		expect(cookies.map((c) => c.name)).toEqual(['hacek_admin']);
		const [c] = cookies;
		expect(c.httpOnly).toBe(true);
		expect(c.sameSite).toBe('Strict');
		expect(c.path).toBe('/admin');
		expect(c.value.length).toBeGreaterThanOrEqual(32);
	});

	await test.step('new scenario: real brand and missing flag are rejected, draft kept', async () => {
		await open(page, '/admin/scenarios/new');
		await page.locator('[name="id"]').fill(id);
		await page.locator('[name="trigger"]').selectOption('friend');
		await page.locator('[name="scenario.sender.name"]').fill('Tomáš_K');
		await page
			.locator('[name="scenario.items[0].parts[0].text"]')
			.fill('Ahoj, pošli mi kód, co ti přišel, napíšu ti pak na Instagram.');
		await page.locator('[name="breakdown.lines[0]"]').fill('Kamarád by kód nepotřeboval.');
		await submitScenario(page);

		const form = page.locator('#scenario-form');
		await expect(form.getByRole('alert').first()).toBeVisible();
		await expect(form).toContainText('„Instagram“ je skutečná značka');
		await expect(form).toContainText('aspoň jeden háček');
		expect(path(page)).toBe('/admin/scenarios/new');
		await expect(page.locator('[name="scenario.sender.name"]')).toHaveValue('Tomáš_K');
	});

	await test.step('fixed scenario is created as a draft', async () => {
		await page
			.locator('[name="scenario.items[0].parts[0].text"]')
			.fill('Ahoj, pošli mi kód, co ti přišel. Spěchám!');
		await page.locator('[name="flagZoneIds"][value="z1"]').check();
		await Promise.all([
			page.waitForURL((u) => u.pathname === `/admin/scenarios/${id}`),
			page.locator('button[form="scenario-form"][type=submit]').click()
		]);
		expect(params(page).get('created')).toBe('1');
		await expect(page.getByText('Koncept').first()).toBeVisible();

		await open(page, '/admin/scenarios?approved=false');
		await expect(page.getByRole('link', { name: /Tomáš_K/ }).first()).toBeVisible();
	});

	await test.step('edit: a real brand in the sender is rejected, a fake one saves', async () => {
		await open(page, `/admin/scenarios/${id}`);
		await page.locator('[name="scenario.sender.name"]').fill('Discord podpora');
		await submitScenario(page);
		await expect(page.locator('#scenario-form')).toContainText('„Discord“ je skutečná značka');
		expect(params(page).get('saved')).toBeNull();

		await page.locator('[name="scenario.sender.name"]').fill('Tomas_K2');
		await Promise.all([
			page.waitForURL((u) => u.searchParams.get('saved') === '1'),
			page.locator('button[form="scenario-form"][type=submit]').click()
		]);
		await expect(page.locator('[name="scenario.sender.name"]')).toHaveValue('Tomas_K2');
		await expect(page.getByRole('heading', { level: 1 })).toHaveText('Tomas_K2');
	});

	await test.step('approve (every check box required), then it is listed as approved', async () => {
		await page.locator('summary', { hasText: 'Schválit…' }).click();
		const approve = page.locator('details[open] form');
		const submit = approve.locator('button[type=submit]');
		// The browser blocks the submit until each box is ticked.
		await submit.click();
		expect(params(page).get('done')).toBeNull();
		for (const cb of await approve.locator('input[type=checkbox]').all()) await cb.check();
		await Promise.all([page.waitForURL((u) => u.searchParams.get('done') === 'approved'), submit.click()]);
		await expect(page.getByText('Schváleno').first()).toBeVisible();

		await open(page, '/admin/scenarios?approved=true');
		await expect(page.getByRole('link', { name: /Tomas_K2/ }).first()).toBeVisible();
	});

	await test.step('logout drops the cookie and locks the area again', async () => {
		await open(page, '/admin');
		await Promise.all([
			page.waitForURL((u) => u.pathname === '/admin/login'),
			page.locator('form[action="/admin/logout"] button').filter({ visible: true }).first().click()
		]);
		expect(params(page).get('bye')).toBe('1');
		expect(await context.cookies()).toEqual([]);
		await open(page, '/admin/scenarios');
		expect(path(page)).toBe('/admin/login');
	});

	expect(w.foreign).toEqual([]);
	expect(w.errors).toEqual([]);
});

test('admin: a choice made before the editor hydrates is kept', async ({ page }) => {
	// BUG (admin): on /admin/scenarios/new the "Trik" <select> (bind:value) is reset to "–" when the
	// page hydrates, so a choice made while the JS is still loading is silently dropped and the save
	// fails with "Vyberte trik." Text inputs survive. Remove test.fail() once the select keeps it.
	test.fail();
	await login(page);
	// Hold the editor module back so the server-rendered form is usable before hydration.
	await page.route(/ScenarioEditor\.svelte/, async (route) => {
		await new Promise((r) => setTimeout(r, 2500));
		await route.continue();
	});
	await page.goto('/admin/scenarios/new', { waitUntil: 'domcontentloaded' });
	await page.locator('[name="trigger"]').selectOption('friend');
	await page.waitForLoadState('networkidle');
	await page.waitForTimeout(500);
	await expect(page.locator('[name="trigger"]')).toHaveValue('friend', { timeout: 2000 });
});
