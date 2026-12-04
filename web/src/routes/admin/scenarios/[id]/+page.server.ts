import { scenarioDraft } from '$lib/admin/draft';
import { approve, saveScenario, scenarioOp } from '$lib/server/admin/actions';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import { admin as t } from '$lib/i18n/cs/admin';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ params, fetch }) => {
	const record = await loadOr(async () => (await getAdminClient(fetch)).getScenario(params.id));
	return { record, start: scenarioDraft(record) };
};

export const actions: Actions = {
	save: (event) => saveScenario(event, event.params.id),
	op: (event) => scenarioOp(event, event.params.id),
	approve: (event) =>
		approve(
			event,
			'scenario',
			event.params.id,
			t.approve.checks.scenario.length,
			`/admin/scenarios/${encodeURIComponent(event.params.id)}`
		)
};
