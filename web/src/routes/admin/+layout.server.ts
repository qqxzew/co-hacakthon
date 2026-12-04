import { PUBLIC_MOCK } from '$app/env/public';
import { getAdminClient } from '$lib/server/admin/client';
import { SESSION_COOKIE, readSession } from '$lib/server/admin/session';
import type { LayoutServerLoad } from './$types';

export const load: LayoutServerLoad = async ({ locals, cookies, fetch }) => {
	if (!locals.admin) return { admin: false as const, until: null, drafts: null, mock: PUBLIC_MOCK };
	const until = readSession(cookies.get(SESSION_COOKIE));
	// Draft counts for the rail badges. Failure here must not break the page; the page shows its own error.
	const drafts = await getAdminClient(fetch)
		.then((c) =>
			Promise.all([
				c.listScenarios({ approved: false }),
				c.listArticles({ approved: false }),
				c.listStats({ approved: false })
			])
		)
		.then(([s, a, st]) => ({ scenarios: s.length, articles: a.length, stats: st.length }))
		.catch(() => null);
	return { admin: true as const, until, drafts, mock: PUBLIC_MOCK };
};
