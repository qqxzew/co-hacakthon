import { blankArticleDraft, pickable } from '$lib/admin/draft';
import { articleOp, saveArticle } from '$lib/server/admin/actions';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ fetch }) => {
	const scenarios = await loadOr(async () => (await getAdminClient(fetch)).listScenarios());
	return { start: blankArticleDraft(), scenarios: pickable(scenarios) };
};

export const actions: Actions = {
	save: (event) => saveArticle(event),
	op: (event) => articleOp(event)
};
