import { error } from '@sveltejs/kit';
import { RestError } from '$lib/api/errors';
import type { Article, ArticleSummary } from '$lib/api/types';
import { serverRest } from '$lib/server/api';
import { relatedArticles } from '$lib/ui/articles/util';

export async function load({ fetch, params }) {
	// Slugs are ^[a-z0-9-]+$ by contract; anything else cannot exist.
	if (!/^[a-z0-9-]+$/.test(params.slug)) error(404, 'notFound');

	const rest = await serverRest(fetch);
	const [article, all] = await Promise.all([
		rest.getArticle(params.slug).catch((e: unknown): never => {
			if (e instanceof RestError && e.status === 404) error(404, 'notFound');
			error(503, 'unavailable');
		}),
		rest.listArticles().catch((): ArticleSummary[] => [])
	]);

	return { article: article as Article, related: relatedArticles(all, article) };
}
