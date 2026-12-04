import { serverRest } from '$lib/server/api';
import type { FaqItem, Stat } from '$lib/api/types';

export async function load({ fetch }) {
	const rest = await serverRest(fetch);
	// The landing must render even when the API is down: sections without data just hide.
	const [stats, faq] = await Promise.all([
		rest.listStats().catch((): Stat[] => []),
		rest.listFaq().catch((): FaqItem[] => [])
	]);
	return { stats: stats.slice(0, 3), faq: [...faq].sort((a, b) => a.order - b.order) };
}
