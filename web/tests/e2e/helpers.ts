import { test, type APIRequestContext, type BrowserContext, type Page } from '@playwright/test';

/** The room code every mock fixture uses (contracts/fixtures/*.json). */
export const CODE = 'K7M2QX';

const LOCAL_HOSTS = new Set(['localhost', '127.0.0.1', '[::1]', '::1']);

export interface PageWatch {
	/** Uncaught exceptions and console.error messages. */
	errors: string[];
	/** Requests that left the machine (anything but localhost over http/https/ws). */
	foreign: string[];
	label: string;
}

/**
 * Collects page errors, console errors and requests to non-local origins for one page.
 * `ignore` drops known-benign console lines (kept narrow on purpose).
 */
export function watch(page: Page, label: string, ignore: RegExp[] = []): PageWatch {
	const w: PageWatch = { errors: [], foreign: [], label };
	page.on('pageerror', (e) => w.errors.push(`[${label}] pageerror: ${e.message}`));
	page.on('console', (m) => {
		if (m.type() !== 'error') return;
		const text = m.text();
		if (ignore.some((re) => re.test(text))) return;
		const loc = m.location();
		w.errors.push(`[${label}] console.error: ${text}${loc.url ? ` (${loc.url}:${loc.lineNumber})` : ''}`);
	});
	page.on('request', (r) => {
		const u = new URL(r.url());
		if (!/^(https?|wss?):$/.test(u.protocol)) return; // data:, blob:, chrome-extension:
		if (!LOCAL_HOSTS.has(u.hostname)) w.foreign.push(`[${label}] ${r.method()} ${r.url()}`);
	});
	return w;
}

/** Status of each internal URL, shared across the tests of one worker. */
const linkCache = new Map<string, number>();

/**
 * Every internal <a href> on the page (same origin, no tel:/mailto:, hash stripped), deduplicated.
 */
export async function internalLinks(page: Page): Promise<string[]> {
	const origin = new URL(page.url()).origin;
	const hrefs = await page.$$eval('a[href]', (as) => as.map((a) => (a as HTMLAnchorElement).href));
	const out = new Set<string>();
	for (const href of hrefs) {
		let u: URL;
		try {
			u = new URL(href);
		} catch {
			continue;
		}
		if (u.origin !== origin) continue;
		u.hash = '';
		out.add(u.toString());
	}
	return [...out].sort();
}

/** Requests each URL (GET, following redirects) and returns the ones that answered >= 400. */
export async function brokenLinks(request: APIRequestContext, urls: string[]): Promise<string[]> {
	const broken: string[] = [];
	for (const url of urls) {
		let status = linkCache.get(url);
		if (status === undefined) {
			try {
				const res = await request.get(url, { maxRedirects: 5, timeout: 30_000 });
				status = res.status();
			} catch (e) {
				status = 599;
				broken.push(`${url} → ${(e as Error).message.split('\n')[0]}`);
				linkCache.set(url, status);
				continue;
			}
			linkCache.set(url, status);
		}
		if (status >= 400) broken.push(`${url} → ${status}`);
	}
	return broken;
}

/** True when the page scrolls sideways (the layout is wider than the viewport). */
export async function horizontalOverflow(page: Page): Promise<{ scrollWidth: number; clientWidth: number }> {
	return page.evaluate(() => {
		const el = document.scrollingElement ?? document.documentElement;
		return { scrollWidth: el.scrollWidth, clientWidth: el.clientWidth };
	});
}

/** The widest elements that stick out past the right edge, to make an overflow report actionable. */
export async function overflowCulprits(page: Page): Promise<string[]> {
	return page.evaluate(() => {
		const vw = document.documentElement.clientWidth;
		const out: string[] = [];
		for (const el of Array.from(document.body.querySelectorAll('*'))) {
			const r = el.getBoundingClientRect();
			if (r.width === 0 || r.right <= vw + 1) continue;
			const cs = getComputedStyle(el);
			if (cs.position === 'fixed') continue;
			// Skip descendants of an element that clips them.
			let clipped = false;
			for (let p = el.parentElement; p && p !== document.body; p = p.parentElement) {
				const o = getComputedStyle(p).overflowX;
				if (o === 'hidden' || o === 'clip' || o === 'auto' || o === 'scroll') {
					clipped = true;
					break;
				}
			}
			if (clipped) continue;
			const cls = typeof el.className === 'string' ? el.className.split(/\s+/).slice(0, 3).join('.') : '';
			out.push(`${el.tagName.toLowerCase()}${cls ? '.' + cls : ''} right=${Math.round(r.right)}`);
			if (out.length >= 6) break;
		}
		return out;
	});
}

export async function storageState(page: Page, context: BrowserContext) {
	const localStorageKeys = await page.evaluate(() => {
		try {
			return Object.keys(localStorage);
		} catch {
			return [];
		}
	});
	const cookies = await context.cookies();
	return { localStorageKeys, cookies: cookies.map((c) => `${c.name} (${c.domain}${c.path})`) };
}

/** Lets entry animations and lazy chunks settle without waiting for a network that never idles. */
export async function settle(page: Page, ms = 600) {
	await page.waitForLoadState('load');
	await page.waitForTimeout(ms);
}

export interface SmallTarget {
	label: string;
	w: number;
	h: number;
	inline: boolean;
}

/**
 * Visible buttons and links smaller than 40×40 px (inline text links flagged separately). The size
 * includes hit slop declared as an absolutely positioned ::before/::after with negative insets
 * (ScenarioView zones), since that is the area a finger can actually hit.
 */
export function smallTargets(page: Page): Promise<SmallTarget[]> {
	return page.evaluate(() => {
		const out: { label: string; w: number; h: number; inline: boolean }[] = [];
		const slop = (v: string) => (v.endsWith('px') ? Math.max(0, -parseFloat(v)) : 0);
		for (const el of Array.from(document.querySelectorAll<HTMLElement>('button, a[href], [role="button"]'))) {
			const r = el.getBoundingClientRect();
			const cs = getComputedStyle(el);
			if (r.width === 0 || r.height === 0 || cs.visibility === 'hidden' || cs.display === 'none') continue;
			if (el.closest('[aria-hidden="true"]') || el.closest('.sr-only')) continue;
			let w = r.width;
			let h = r.height;
			for (const pseudo of ['::before', '::after']) {
				const ps = getComputedStyle(el, pseudo);
				if (ps.content === 'none' || ps.position !== 'absolute') continue;
				w = Math.max(w, r.width + slop(ps.left) + slop(ps.right));
				h = Math.max(h, r.height + slop(ps.top) + slop(ps.bottom));
			}
			if (w >= 40 && h >= 40) continue;
			const label = (el.getAttribute('aria-label') || el.innerText || el.tagName).trim().slice(0, 40);
			out.push({ label, w: Math.round(w), h: Math.round(h), inline: cs.display === 'inline' });
		}
		return out;
	});
}

/**
 * Report-only (task rule: tap targets >= 40×40 in /play are reported, not failed): undersized
 * targets become test annotations and a console line.
 */
export async function reportSmallTargets(page: Page, where: string) {
	const small = await smallTargets(page);
	for (const s of small)
		test.info().annotations.push({
			type: s.inline ? 'small inline link' : 'small tap target',
			description: `${where}: "${s.label}" ${s.w}×${s.h}`
		});
	if (small.length) console.log(`[tap targets] ${where}: ${JSON.stringify(small)}`);
	return small;
}

const htmlCache = new Map<string, string>();

/**
 * Internal links with a #fragment whose target id doesn't exist (same page: live DOM; other pages:
 * the server-rendered HTML).
 */
export async function brokenAnchors(page: Page, request: APIRequestContext): Promise<string[]> {
	const here = new URL(page.url());
	const hrefs = await page.$$eval('a[href*="#"]', (as) => as.map((a) => (a as HTMLAnchorElement).href));
	const broken = new Set<string>();
	for (const href of hrefs) {
		const u = new URL(href);
		const id = decodeURIComponent(u.hash.slice(1));
		if (u.origin !== here.origin || !id) continue;
		if (u.pathname === here.pathname) {
			const exists = await page.evaluate((x) => !!document.getElementById(x), id);
			if (!exists) broken.add(`${u.pathname}#${id} (same page)`);
			continue;
		}
		const key = u.origin + u.pathname;
		let html = htmlCache.get(key);
		if (html === undefined) {
			html = await (await request.get(key)).text();
			htmlCache.set(key, html);
		}
		if (!html.includes(`id="${id}"`)) broken.add(`${u.pathname}#${id}`);
	}
	return [...broken];
}

/** The only help numbers the app may state (verified facts): 158, 112, 116 111, 116 006. */
export const ALLOWED_TEL = new Set(['tel:158', 'tel:112', 'tel:116111', 'tel:116006']);

export async function telLinks(page: Page): Promise<string[]> {
	return page.$$eval('a[href^="tel:"]', (as) => as.map((a) => a.getAttribute('href')!.replace(/\s+/g, '')));
}
