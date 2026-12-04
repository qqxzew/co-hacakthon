/** Real admin client: PRIVATE_API_URL + X-Admin-Token (security scheme `AdminToken`). */
import { RestError, toRestError } from '$lib/api/errors';
import type { AdminClient } from './client';

export function createHttpAdminClient(fetchFn: typeof fetch, baseUrl: string, token: string): AdminClient {
	const base = baseUrl.replace(/\/?$/, '/');
	const enc = encodeURIComponent;

	async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
		let res: Response;
		try {
			res = await fetchFn(`${base}api/admin/${path}`, {
				method,
				headers: {
					accept: 'application/json',
					'X-Admin-Token': token,
					...(body === undefined ? {} : { 'content-type': 'application/json' })
				},
				body: body === undefined ? undefined : JSON.stringify(body)
			});
		} catch {
			throw new RestError({ status: 0, title: 'Network error', code: 'network' });
		}
		if (!res.ok) throw await toRestError(res);
		return (await res.json()) as T;
	}

	const qs = (q: Record<string, string | boolean | undefined> = {}) => {
		const p = new URLSearchParams();
		for (const [k, v] of Object.entries(q)) if (v !== undefined) p.set(k, String(v));
		const s = p.toString();
		return s ? `?${s}` : '';
	};

	return {
		listScenarios: (q) => call('GET', `scenarios${qs(q)}`),
		getScenario: (id) => call('GET', `scenarios/${enc(id)}`),
		createScenario: (body) => call('POST', 'scenarios', body),
		updateScenario: (id, body) => call('PUT', `scenarios/${enc(id)}`, body),
		approveScenario: (id, approved) => call('POST', `scenarios/${enc(id)}/approve`, { approved }),

		listArticles: (q) => call('GET', `articles${qs(q)}`),
		getArticle: (slug) => call('GET', `articles/${enc(slug)}`),
		createArticle: (body) => call('POST', 'articles', body),
		updateArticle: (slug, body) => call('PUT', `articles/${enc(slug)}`, body),
		approveArticle: (slug, approved) => call('POST', `articles/${enc(slug)}/approve`, { approved }),

		listStats: (q) => call('GET', `stats${qs(q)}`),
		createStat: (body) => call('POST', 'stats', body),
		updateStat: (id, body) => call('PUT', `stats/${enc(id)}`, body),
		approveStat: (id, approved) => call('POST', `stats/${enc(id)}/approve`, { approved })
	};
}
