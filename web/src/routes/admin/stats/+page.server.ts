import { approve, saveStat } from '$lib/server/admin/actions';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ url, fetch }) => {
	const a = url.searchParams.get('approved');
	const approved = a === 'true' ? true : a === 'false' ? false : undefined;
	const list = await loadOr(async () => (await getAdminClient(fetch)).listStats({ approved }));
	list.sort((x, y) => y.updatedAt.localeCompare(x.updatedAt));
	return { list, filtered: approved !== undefined };
};

export const actions: Actions = {
	save: (event) => saveStat(event),
	approve: async (event) => {
		const id = String((await event.request.clone().formData()).get('_id') ?? '');
		return approve(event, 'stat', id, 1, `/admin/stats?stat=${encodeURIComponent(id)}`);
	}
};
