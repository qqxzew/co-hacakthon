/**
 * Mock RestClient backed by contracts/fixtures. A few magic inputs exercise the error paths:
 * - room code ZZZZZZ → 404, report for MALAQQ → small class (no numbers), report for HHHHHH → 409 not finished
 * - check text containing "chyba503" → 503 aiUnavailable, "chyba429" → 429, "vyhrožuje" → helpAlert
 */
import { RestError } from '../errors';
import type { CheckInput, RestClient } from '../rest-client';
import type {
	Article,
	ArticleSummary,
	CheckAskChunk,
	CheckResult,
	FaqItem,
	NewsItem,
	Problem,
	Report,
	RoomCreated,
	Stat
} from '../types';
import { mockArticles, mockStats } from './content';
import { fixture } from './fixtures';

const wait = (ms: number) => new Promise((r) => setTimeout(r, ms));

function problem(status: number, code: string, title: string, extra: Partial<Problem> = {}): RestError {
	return new RestError({ status, code, title, ...extra });
}

export function createMockRestClient(): RestClient {
	return {
		async createRoom(body) {
			await wait(250);
			if (body.dpaAccepted !== true) throw new RestError(fixture<Problem>('problem-validation'));
			if (![7, 8, 9].includes(body.grade) || body.quizMinutes < 10 || body.quizMinutes > 25)
				throw problem(400, 'invalid', 'Neplatný požadavek');
			return fixture<RoomCreated>('room-created');
		},
		async getRoom(code) {
			await wait(120);
			if (code === 'ZZZZZZ' || !/^[A-HJ-NP-Z2-9]{6}$/.test(code))
				throw problem(404, 'notFound', 'Nenalezeno');
			return { ...fixture('room-info'), code } as Awaited<ReturnType<RestClient['getRoom']>>;
		},
		async getReport(code, hostToken) {
			await wait(200);
			if (!hostToken) throw problem(403, 'badToken', 'Zakázáno');
			if (code === 'ZZZZZZ') throw problem(404, 'notFound', 'Nenalezeno');
			if (code === 'HHHHHH') throw problem(409, 'notFinished', 'Hodina ještě neskončila');
			return fixture<Report>(code === 'MALAQQ' ? 'report-small' : 'report');
		},
		async listArticles(world) {
			await wait(80);
			const list: ArticleSummary[] = mockArticles().map(({ slug, world, title, lead, trick }) => ({
				slug,
				world,
				title,
				lead,
				trick
			}));
			return world ? list.filter((a) => a.world === world) : list;
		},
		async getArticle(slug) {
			await wait(80);
			const a = mockArticles().find((x) => x.slug === slug);
			if (!a) throw problem(404, 'notFound', 'Nenalezeno');
			return structuredClone(a) as Article;
		},
		async listStats() {
			await wait(80);
			return mockStats() as Stat[];
		},
		async listNews(limit) {
			await wait(80);
			const items = fixture<NewsItem[]>('news-items').sort((a, b) =>
				b.publishedAt.localeCompare(a.publishedAt)
			);
			return limit ? items.slice(0, limit) : items;
		},
		async listFaq(audience) {
			await wait(80);
			const items = fixture<FaqItem[]>('faq-items').sort((a, b) => a.order - b.order);
			return audience ? items.filter((f) => f.audience === audience) : items;
		},
		async check(input: CheckInput) {
			await wait(1400);
			const text = input.text ?? '';
			if (!input.image && !text.trim()) throw problem(400, 'invalid', 'Neplatný požadavek');
			if (input.image && input.image.size > 5 * 1024 * 1024)
				throw problem(413, 'tooLarge', 'Obrázek je moc velký');
			if (input.image && !['image/png', 'image/jpeg'].includes(input.image.type))
				throw problem(415, 'unsupportedMedia', 'Nepodporovaný formát');
			if (text.includes('chyba503')) throw new RestError(fixture<Problem>('problem-ai-unavailable'));
			if (text.includes('chyba429')) throw problem(429, 'rateLimited', 'Moc požadavků');
			if (/trénink|trenér/i.test(text)) return fixture<CheckResult>('check-result-none');
			const result = fixture<CheckResult>('check-result');
			if (/vyhrožuje|vydírá/i.test(text)) result.helpAlert = true;
			if (text.trim() && !input.image) {
				// Highlight against what the user actually pasted when the fixture's quotes appear in it.
				const hits = result.findings.filter((f) => text.includes(f.quote));
				if (hits.length) {
					result.findings = hits;
					result.extractedText = text;
				}
			}
			return result;
		},
		async *checkAsk(req, signal) {
			if (req.messages.some((m) => m.content.includes('chyba503'))) {
				yield fixture<CheckAskChunk>('check-ask-chunk-error');
				return;
			}
			const parts = [
				fixture<CheckAskChunk>('check-ask-chunk'),
				fixture<CheckAskChunk>('check-ask-chunk-final')
			];
			for (const part of parts) {
				const words = part.delta.split(/(?<=\s)/);
				for (let i = 0; i < words.length; i++) {
					if (signal?.aborted) return;
					await wait(45 + Math.random() * 60);
					const last = i === words.length - 1;
					yield last && part.done ? { ...part, delta: words[i] } : { delta: words[i], done: false };
				}
			}
		}
	};
}
