import type { NewsItem } from '$lib/api/types';
import { serverRest } from '$lib/server/api';

export async function load({ fetch }) {
	const rest = await serverRest(fetch);
	try {
		const items = await rest.listNews(50);
		// The API returns newest first; sort again so a misordered response can't break the timeline.
		return { failed: false, items: [...items].sort((a, b) => b.publishedAt.localeCompare(a.publishedAt)) };
	} catch {
		return { failed: true, items: [] as NewsItem[] };
	}
}
