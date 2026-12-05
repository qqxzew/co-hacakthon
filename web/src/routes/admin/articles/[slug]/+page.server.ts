import { articleDraft, pickable } from '$lib/admin/draft';
import { approve, articleOp, saveArticle } from '$lib/server/admin/actions';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import { admin as t } from '$lib/i18n/cs/admin';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ params, fetch }) => {
	const client = await getAdminClient(fetch);
	const [record, scenarios] = await loadOr(() =>
		Promise.all([client.getArticle(params.slug), client.listScenarios()])
	);
	return { record, start: articleDraft(record), scenarios: pickable(scenarios) };
};

export const actions: Actions = {
	save: (event) => saveArticle(event, event.params.slug),
	op: (event) => articleOp(event, event.params.slug),
	approve: (event) =>
		approve(
			event,
			'article',
			event.params.slug,
			t.approve.checks.article.length,
			`/admin/articles/${encodeURIComponent(event.params.slug)}`
		)
};
