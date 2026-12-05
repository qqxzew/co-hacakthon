import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ url, fetch }) => {
	const a = url.searchParams.get('approved');
	const approved = a === 'true' ? true : a === 'false' ? false : undefined;
	const list = await loadOr(async () => (await getAdminClient(fetch)).listArticles({ approved }));
	list.sort((x, y) => y.updatedAt.localeCompare(x.updatedAt));
	return {
		list: list.map(({ slug, title, lead, world, trick, approved, updatedAt, realCase }) => ({
			slug,
			title,
			lead,
			world,
			trick,
			approved,
			updatedAt,
			hasCase: !!realCase
		})),
		filtered: approved !== undefined
	};
};
