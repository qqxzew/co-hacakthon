import { fail, redirect } from '@sveltejs/kit';
import { dev } from '$app/env';
import { PRIVATE_ADMIN_PASSWORD } from '$app/env/private';
import {
	SESSION_COOKIE,
	SESSION_TTL_MS,
	clearLoginFailures,
	createSession,
	loginLimit,
	passwordMatches,
	recordLoginFailure,
	safeNext
} from '$lib/server/admin/session';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = ({ locals, url }) => {
	if (locals.admin) redirect(303, safeNext(url.searchParams.get('next')));
	return { bye: url.searchParams.has('bye'), configured: !!PRIVATE_ADMIN_PASSWORD };
};

const minutes = (ms: number) => Math.max(1, Math.ceil(ms / 60_000));

export const actions: Actions = {
	default: async ({ request, cookies, getClientAddress, url }) => {
		const address = getClientAddress();
		const limit = loginLimit(address);
		if (limit.blocked)
			return fail(429, { error: 'rateLimited' as const, retryMin: minutes(limit.retryAfterMs) });
		if (!PRIVATE_ADMIN_PASSWORD) return fail(503, { error: 'notConfigured' as const });

		const fd = await request.formData();
		const password = String(fd.get('password') ?? '');
		if (password.length > 256 || !passwordMatches(password, PRIVATE_ADMIN_PASSWORD)) {
			recordLoginFailure(address);
			const after = loginLimit(address);
			if (after.blocked)
				return fail(429, { error: 'rateLimited' as const, retryMin: minutes(after.retryAfterMs) });
			return fail(400, { error: 'wrong' as const, left: after.left });
		}

		clearLoginFailures(address);
		const session = createSession();
		cookies.set(SESSION_COOKIE, session.id, {
			path: '/admin',
			httpOnly: true,
			sameSite: 'strict',
			secure: !dev,
			maxAge: Math.floor(SESSION_TTL_MS / 1000)
		});
		redirect(303, safeNext(url.searchParams.get('next')));
	}
};
