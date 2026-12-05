import type { World } from '$lib/api/types';
import { WORLDS } from '$lib/admin/rules';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ url, fetch }) => {
	const a = url.searchParams.get('approved');
	const w = url.searchParams.get('world');
	const approved = a === 'true' ? true : a === 'false' ? false : undefined;
	const world = WORLDS.includes(w as World) ? (w as World) : undefined;
	const list = await loadOr(async () => (await getAdminClient(fetch)).listScenarios({ approved, world }));
	list.sort((x, y) => y.updatedAt.localeCompare(x.updatedAt));
	return { list, filtered: approved !== undefined || world !== undefined };
};
