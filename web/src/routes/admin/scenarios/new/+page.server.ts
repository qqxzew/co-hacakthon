import { blankScenarioDraft } from '$lib/admin/draft';
import { saveScenario, scenarioOp } from '$lib/server/admin/actions';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = () => ({ start: blankScenarioDraft() });

export const actions: Actions = {
	save: (event) => saveScenario(event),
	op: (event) => scenarioOp(event)
};
