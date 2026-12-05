import { firstLine } from '$lib/admin/format';
import { loadOr } from '$lib/server/admin/bff';
import { getAdminClient } from '$lib/server/admin/client';
import type { PageServerLoad } from './$types';

export interface DeskRow {
	kind: 'scenario' | 'article' | 'stat';
	href: string;
	title: string;
	sub: string;
	approved: boolean;
	updatedAt: string;
}

export const load: PageServerLoad = async ({ fetch }) => {
	const client = await getAdminClient(fetch);
	const [scenarios, articles, stats] = await loadOr(() =>
		Promise.all([client.listScenarios(), client.listArticles(), client.listStats()])
	);
	const rows: DeskRow[] = [
		...scenarios.map((s) => ({
			kind: 'scenario' as const,
			href: `/admin/scenarios/${encodeURIComponent(s.id)}`,
			title: s.scenario.sender.name,
			sub: firstLine(s.scenario.items, 80),
			approved: s.approved,
			updatedAt: s.updatedAt
		})),
		...articles.map((a) => ({
			kind: 'article' as const,
			href: `/admin/articles/${encodeURIComponent(a.slug)}`,
			title: a.title,
			sub: a.lead.length > 80 ? `${a.lead.slice(0, 79).trimEnd()}…` : a.lead,
			approved: a.approved,
			updatedAt: a.updatedAt
		})),
		...stats.map((s) => ({
			kind: 'stat' as const,
			href: `/admin/stats#stat-${s.id}`,
			title: s.value,
			sub: s.label,
			approved: s.approved,
			updatedAt: s.updatedAt
		}))
	].sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));

	const count = <T extends { approved: boolean }>(list: T[]) => ({
		approved: list.filter((x) => x.approved).length,
		drafts: list.filter((x) => !x.approved).length
	});
	return {
		queue: rows.filter((r) => !r.approved),
		recent: rows.slice(0, 8),
		counts: { scenario: count(scenarios), article: count(articles), stat: count(stats) },
		now: Date.now()
	};
};
