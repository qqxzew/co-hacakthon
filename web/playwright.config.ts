import { defineConfig, devices } from '@playwright/test';

/**
 * E2E suite against the mock dev server (PUBLIC_MOCK=true in web/.env). Reuses a dev server that is
 * already running on 5199; set E2E_BASE_URL to point the suite at another instance.
 */
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:5199';

export default defineConfig({
	testDir: 'tests/e2e',
	timeout: 60_000,
	expect: { timeout: 10_000 },
	fullyParallel: true,
	workers: process.env.CI ? 1 : 3,
	retries: 0,
	reporter: [['list']],
	use: {
		baseURL,
		trace: 'off',
		screenshot: 'off',
		video: 'off',
		actionTimeout: 15_000,
		navigationTimeout: 30_000,
		locale: 'cs-CZ',
		timezoneId: 'Europe/Prague'
	},
	projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
	webServer: {
		command: 'pnpm exec vite dev --port 5199 --strictPort',
		url: 'http://localhost:5199',
		reuseExistingServer: true,
		timeout: 120_000
	}
});
