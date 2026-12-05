/**
 * RestClient: the public REST API (contracts/openapi.yaml), usable in the browser and in server loads.
 * The admin API is server-only and lives in $lib/server/admin-client.ts.
 */
import { PUBLIC_MOCK } from '$app/env/public';
import { RestError, toRestError } from './errors';
import type {
	Article,
	ArticleSummary,
	CheckAskChunk,
	CheckAskRequest,
	CheckResult,
	CreateRoom,
	FaqAudience,
	FaqItem,
	NewsItem,
	Report,
	RoomCreated,
	RoomInfo,
	Stat,
	World
} from './types';

export interface CheckInput {
	image?: Blob | null;
	text?: string | null;
}

export interface RestClient {
	createRoom(body: CreateRoom): Promise<RoomCreated>;
	getRoom(code: string): Promise<RoomInfo>;
	getReport(code: string, hostToken: string): Promise<Report>;
	listArticles(world?: World): Promise<ArticleSummary[]>;
	getArticle(slug: string): Promise<Article>;
	listStats(): Promise<Stat[]>;
	/** Newest first. */
	listNews(limit?: number): Promise<NewsItem[]>;
	listFaq(audience?: FaqAudience): Promise<FaqItem[]>;
	check(input: CheckInput): Promise<CheckResult>;
	/** Streams the follow-up answer. Yields chunks until one has done=true. */
	checkAsk(req: CheckAskRequest, signal?: AbortSignal): AsyncGenerator<CheckAskChunk>;
}

type Fetch = typeof fetch;

export function createHttpRestClient(fetchFn: Fetch, baseUrl: string): RestClient {
	const base = baseUrl.replace(/\/?$/, '/');
	const url = (path: string) => `${base}${path.replace(/^\//, '')}`;

	async function json<T>(path: string, init?: RequestInit): Promise<T> {
		let res: Response;
		try {
			res = await fetchFn(url(path), { ...init, headers: { accept: 'application/json', ...init?.headers } });
		} catch {
			throw new RestError({ status: 0, title: 'Network error', code: 'network' });
		}
		if (!res.ok) throw await toRestError(res);
		return (await res.json()) as T;
	}

	return {
		createRoom: (body) =>
			json('api/rooms', {
				method: 'POST',
				body: JSON.stringify(body),
				headers: { 'content-type': 'application/json' }
			}),
		getRoom: (code) => json(`api/rooms/${encodeURIComponent(code)}`),
		getReport: (code, hostToken) =>
			json(`api/rooms/${encodeURIComponent(code)}/report`, { headers: { 'X-Host-Token': hostToken } }),
		listArticles: (world) => json(`api/articles${world ? `?world=${encodeURIComponent(world)}` : ''}`),
		getArticle: (slug) => json(`api/articles/${encodeURIComponent(slug)}`),
		listStats: () => json('api/stats'),
		listNews: (limit) => json(`api/news${limit ? `?limit=${limit}` : ''}`),
		listFaq: (audience) => json(`api/faq${audience ? `?audience=${encodeURIComponent(audience)}` : ''}`),
		check: (input) => {
			const form = new FormData();
			if (input.image) form.append('image', input.image);
			if (input.text) form.append('text', input.text);
			return json('api/check', { method: 'POST', body: form });
		},
		async *checkAsk(req, signal) {
			let res: Response;
			try {
				res = await fetchFn(url('api/check/ask'), {
					method: 'POST',
					body: JSON.stringify(req),
					headers: { 'content-type': 'application/json', accept: 'text/event-stream' },
					signal
				});
			} catch {
				throw new RestError({ status: 0, title: 'Network error', code: 'network' });
			}
			if (!res.ok || !res.body) throw await toRestError(res);
			const reader = res.body.pipeThrough(new TextDecoderStream()).getReader();
			let buffer = '';
			for (;;) {
				const { value, done } = await reader.read();
				if (done) break;
				buffer += value;
				let idx: number;
				while ((idx = buffer.indexOf('\n')) >= 0) {
					const line = buffer.slice(0, idx).trim();
					buffer = buffer.slice(idx + 1);
					if (!line.startsWith('data:')) continue;
					const chunk = JSON.parse(line.slice(5).trim()) as CheckAskChunk;
					yield chunk;
					if (chunk.done) return;
				}
			}
		}
	};
}

/** Browser side: same-origin `PUBLIC_API_URL`. Server side: pass `PRIVATE_API_URL` (see $lib/server/api.ts). */
export async function getRestClient(fetchFn: Fetch, baseUrl: string): Promise<RestClient> {
	if (PUBLIC_MOCK) {
		const { createMockRestClient } = await import('./mock/rest-client.mock');
		return createMockRestClient();
	}
	return createHttpRestClient(fetchFn, baseUrl);
}
