/**
 * Server hooks. The only job today: the admin session.
 *
 * - `/admin/**` reads the `hacek_admin` cookie and sets `locals.admin`. Every admin page except the
 *   login page redirects to `/admin/login` without a valid session.
 * - Portal, game and every other route never read or set a cookie. The admin session cookie is the
 *   only cookie in the app (httpOnly, SameSite=Strict, Path=/admin).
 * - Nothing here logs: no IPs, no session ids, no request bodies.
 */
import type { Handle } from '@sveltejs/kit/hooks';
import { redirect } from '@sveltejs/kit';
import { dev } from '$app/env';
import { SESSION_COOKIE, readSession } from '$lib/server/admin/session';

const ADMIN = /^\/admin(\/|$)/;
const PUBLIC_ADMIN = /^\/admin\/login\/?$/;

export const handle: Handle = async ({ event, resolve }) => {
	event.locals.admin = false;

	const path = event.url.pathname;
	if (!ADMIN.test(path)) return resolve(event);

	const id = event.cookies.get(SESSION_COOKIE);
	if (readSession(id)) {
		event.locals.admin = true;
	} else if (id) {
		// Stale or forged cookie: drop it (same name, path and flags it was set with).
		event.cookies.delete(SESSION_COOKIE, {
			path: '/admin',
			httpOnly: true,
			sameSite: 'strict',
			secure: !dev
		});
	}

	if (!event.locals.admin && !PUBLIC_ADMIN.test(path)) {
		const next = path + event.url.search;
		redirect(303, `/admin/login${next !== '/admin' ? `?next=${encodeURIComponent(next)}` : ''}`);
	}

	const response = await resolve(event);
	response.headers.set('cache-control', 'no-store');
	response.headers.set('x-robots-tag', 'noindex, nofollow');
	response.headers.set('referrer-policy', 'same-origin');
	return response;
};
