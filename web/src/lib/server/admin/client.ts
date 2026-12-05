/**
 * Typed admin REST client (contracts/openapi.yaml, `/api/admin/*`). Server-only: the SvelteKit
 * server is the BFF and adds `X-Admin-Token`; a browser never sees the token or calls these paths.
 */
import { PUBLIC_MOCK } from '$app/env/public';
import { PRIVATE_ADMIN_TOKEN, PRIVATE_API_URL } from '$app/env/private';
import type {
	ArticleInput,
	ArticleRecord,
	ScenarioInput,
	ScenarioRecord,
	Stat,
	StatRecord,
	World
} from '$lib/api/types';
import { createHttpAdminClient } from './http';

export interface AdminClient {
	listScenarios(q?: { approved?: boolean; world?: World }): Promise<ScenarioRecord[]>;
	getScenario(id: string): Promise<ScenarioRecord>;
	createScenario(body: ScenarioInput): Promise<ScenarioRecord>;
	updateScenario(id: string, body: ScenarioInput): Promise<ScenarioRecord>;
	approveScenario(id: string, approved: boolean): Promise<ScenarioRecord>;

	listArticles(q?: { approved?: boolean }): Promise<ArticleRecord[]>;
	getArticle(slug: string): Promise<ArticleRecord>;
	createArticle(body: ArticleInput): Promise<ArticleRecord>;
	updateArticle(slug: string, body: ArticleInput): Promise<ArticleRecord>;
	approveArticle(slug: string, approved: boolean): Promise<ArticleRecord>;

	listStats(q?: { approved?: boolean }): Promise<StatRecord[]>;
	createStat(body: Stat): Promise<StatRecord>;
	updateStat(id: string, body: Stat): Promise<StatRecord>;
	approveStat(id: string, approved: boolean): Promise<StatRecord>;
}

export async function getAdminClient(fetchFn: typeof fetch): Promise<AdminClient> {
	if (PUBLIC_MOCK) {
		const { mockAdminClient } = await import('./mock');
		return mockAdminClient();
	}
	return createHttpAdminClient(fetchFn, PRIVATE_API_URL, PRIVATE_ADMIN_TOKEN);
}
