import type { ArticleSummary, Scenario, World } from '$lib/api/types';
import { serverRest } from '$lib/server/api';
import { worldFromParam, worldOrder } from '$lib/ui/articles/util';

export interface ArticleEntry extends ArticleSummary {
	/** The example message for the preview; null when the detail could not be loaded. */
	example: Scenario | null;
}

export async function load({ fetch, url }) {
	const rest = await serverRest(fetch);
	const world = worldFromParam(url.searchParams.get('svet'));
	const counts = Object.fromEntries(worldOrder.map((w) => [w, 0])) as Record<World, number>;

	let all: ArticleSummary[];
	try {
		all = await rest.listArticles();
	} catch {
		return { failed: true, world, counts, total: 0, entries: [] as ArticleEntry[] };
	}

	for (const a of all) counts[a.world] = (counts[a.world] ?? 0) + 1;
	const list = world ? all.filter((a) => a.world === world) : all;

	// The list endpoint has no example; fetch details for the previews. A failed detail only drops its preview.
	const examples = await Promise.all(
		list.map((a) =>
			rest
				.getArticle(a.slug)
				.then((d) => d.example)
				.catch(() => null)
		)
	);

	return {
		failed: false,
		world,
		counts,
		total: all.length,
		entries: list.map((a, i): ArticleEntry => ({ ...a, example: examples[i] }))
	};
}
