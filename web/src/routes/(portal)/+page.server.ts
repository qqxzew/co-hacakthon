import { serverRest } from '$lib/server/api';
import type { FaqItem } from '$lib/api/types';

export async function load({ fetch }) {
	const rest = await serverRest(fetch);
	// The landing must render even when the API is down: the FAQ section just hides.
	const faq = await rest.listFaq().catch((): FaqItem[] => []);
	return { faq: [...faq].sort((a, b) => a.order - b.order) };
}
