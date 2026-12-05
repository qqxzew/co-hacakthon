/** POST /admin/logout: end the session, delete the cookie, back to login. Plain form post, no JS needed. */
import { redirect } from '@sveltejs/kit';
import { dev } from '$app/env';
import { SESSION_COOKIE, destroySession } from '$lib/server/admin/session';
import type { RequestHandler } from './$types';

export const POST: RequestHandler = ({ cookies }) => {
	destroySession(cookies.get(SESSION_COOKIE));
	cookies.delete(SESSION_COOKIE, { path: '/admin', httpOnly: true, sameSite: 'strict', secure: !dev });
	redirect(303, '/admin/login?bye=1');
};

export const GET: RequestHandler = () => redirect(303, '/admin');
