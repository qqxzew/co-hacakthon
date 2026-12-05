import type { Stat } from '$lib/api/types';
import { serverRest } from '$lib/server/api';

export async function load({ fetch }) {
	const rest = await serverRest(fetch);
	try {
		return { failed: false, stats: await rest.listStats() };
	} catch {
		return { failed: true, stats: [] as Stat[] };
	}
}
