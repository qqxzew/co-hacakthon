/**
 * Mock admin API for PUBLIC_MOCK=true. An in-memory store seeded from the admin fixtures, the mock
 * portal content ($lib/api/mock/content.ts) and two scenarios from mock-lesson.json. It validates like
 * the contract says (400 Problem with `errors`, 404, 409 duplicate) using the shared admin rules.
 *
 * The store lives on globalThis, so dev-server HMR keeps your edits; a restart resets them.
 */
import { RestError } from '$lib/api/errors';
import { mockArticles, mockStats } from '$lib/api/mock/content';
import { fixture } from '$lib/api/mock/fixtures';
import type {
	Article,
	ArticleInput,
	ArticleRecord,
	Breakdown,
	Option,
	Problem,
	RoundContent,
	ScenarioInput,
	ScenarioRecord,
	Stat,
	StatRecord
} from '$lib/api/types';
import { admin as t } from '$lib/i18n/cs/admin';
import {
	type FieldErrors,
	validateArticleInput,
	validateScenarioInput,
	validateStat
} from '$lib/admin/rules';
import type { AdminClient } from './client';

interface Store {
	scenarios: Map<string, ScenarioRecord>;
	articles: Map<string, ArticleRecord>;
	stats: Map<string, StatRecord>;
}

const SEEDED = '2026-12-04T20:30:00.000Z';

/** Scenarios that the mock lesson plays, with their flags/breakdown from the matching RoundEndedHost. */
function lessonScenarios(): ScenarioRecord[] {
	type Entry = { event: string; payload: Record<string, unknown> };
	const lesson = fixture<{ timeline: Entry[] }>('mock-lesson');
	const out: ScenarioRecord[] = [];
	const wanted: Record<string, { level: 1 | 2 | 3; approved: boolean; updatedAt: string }> = {
		'sc-mkt-crowd-01': { level: 2, approved: true, updatedAt: '2026-12-04T19:15:00.000Z' },
		'sc-fam-friend-02': { level: 1, approved: false, updatedAt: '2026-12-04T23:05:00.000Z' }
	};
	for (const e of lesson.timeline) {
		if (e.event !== 'RoundStartedHost') continue;
		const content = e.payload.content as RoundContent;
		if (!content || typeof content !== 'object' || !('scenario' in content)) continue;
		const meta = wanted[content.scenario.scenarioId];
		if (!meta || out.some((s) => s.id === content.scenario.scenarioId)) continue;
		const ended = lesson.timeline.find(
			(x) => x.event === 'RoundEndedHost' && x.payload.roundId === e.payload.roundId
		)?.payload;
		if (!ended) continue;
		const breakdown = ended.breakdown as Breakdown | null;
		const options = 'options' in content ? (content.options as Option[]) : null;
		out.push({
			id: content.scenario.scenarioId,
			isScam: true,
			trigger: breakdown?.trick ?? null,
			world: content.scenario.world,
			level: meta.level,
			kinds: [content.kind as ScenarioInput['kinds'][number]],
			flagZoneIds: (ended.flagZoneIds as string[]) ?? [],
			options,
			correctOptionId: options ? ((ended.correctOptionId as string | null) ?? null) : null,
			breakdown,
			scenario: content.scenario,
			approved: meta.approved,
			updatedAt: meta.updatedAt
		});
	}
	return out;
}

function seed(): Store {
	const scenarios: ScenarioRecord[] = [
		fixture<ScenarioRecord>('admin-scenario'),
		fixture<ScenarioRecord>('admin-scenario-legit'),
		{
			...fixture<ScenarioInput>('admin-scenario-input'),
			approved: false,
			updatedAt: '2026-12-04T22:40:00.000Z'
		},
		...lessonScenarios()
	];
	const draft = fixture<ArticleRecord>('admin-article');
	const articles: ArticleRecord[] = [
		...mockArticles()
			.filter((a) => a.slug !== draft.slug)
			.map((a: Article) => ({ ...a, approved: true })),
		draft
	];
	const bank = fixture<StatRecord>('admin-stat');
	const stats: StatRecord[] = mockStats().map((s) =>
		s.id === bank.id ? bank : { ...s, approved: true, updatedAt: '2026-12-04T19:40:00.000Z' }
	);
	return {
		scenarios: new Map(scenarios.map((s) => [s.id, s])),
		articles: new Map(articles.map((a) => [a.slug, { ...a, updatedAt: a.updatedAt ?? SEEDED }])),
		stats: new Map(stats.map((s) => [s.id, s]))
	};
}

const g = globalThis as typeof globalThis & { __hacekAdminMock?: Store };
const store = (g.__hacekAdminMock ??= seed());

const wait = (ms = 60) => new Promise((r) => setTimeout(r, ms));
const now = () => new Date().toISOString();
const clone = <T>(v: T): T => structuredClone(v);

function invalid(errors: FieldErrors): RestError {
	const all = Object.values(errors).flat();
	const code = all.some((m) => m.includes('skutečná značka'))
		? 'realBrand'
		: all.includes(t.errors.unknownZone)
			? 'unknownZone'
			: 'invalid';
	const problem: Problem = {
		type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
		title: 'Neplatný požadavek',
		status: 400,
		code,
		errors
	};
	return new RestError(problem);
}
const notFound = () => new RestError({ status: 404, title: 'Nenalezeno', code: 'notFound' });
const duplicate = (key: string, msg: string) =>
	new RestError({ status: 409, title: 'Už existuje', code: 'duplicate', errors: { [key]: [msg] } });

function check(errors: FieldErrors) {
	if (Object.keys(errors).length) throw invalid(errors);
}

export function mockAdminClient(): AdminClient {
	return {
		async listScenarios(q = {}) {
			await wait();
			return clone(
				[...store.scenarios.values()].filter(
					(s) => (q.approved === undefined || s.approved === q.approved) && (!q.world || s.world === q.world)
				)
			);
		},
		async getScenario(id) {
			await wait();
			const s = store.scenarios.get(id);
			if (!s) throw notFound();
			return clone(s);
		},
		async createScenario(body) {
			await wait(120);
			check(validateScenarioInput(body));
			if (store.scenarios.has(body.id)) throw duplicate('id', t.errors.duplicateId);
			const rec: ScenarioRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.scenarios.set(rec.id, rec);
			return clone(rec);
		},
		async updateScenario(id, body) {
			await wait(120);
			if (!store.scenarios.has(id)) throw notFound();
			if (body.id !== id) throw invalid({ id: [t.errors.idMismatch] });
			check(validateScenarioInput(body));
			const rec: ScenarioRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.scenarios.set(id, rec);
			return clone(rec);
		},
		async approveScenario(id, approved) {
			await wait();
			const s = store.scenarios.get(id);
			if (!s) throw notFound();
			s.approved = approved;
			return clone(s);
		},

		async listArticles(q = {}) {
			await wait();
			return clone(
				[...store.articles.values()].filter((a) => q.approved === undefined || a.approved === q.approved)
			);
		},
		async getArticle(slug) {
			await wait();
			const a = store.articles.get(slug);
			if (!a) throw notFound();
			return clone(a);
		},
		async createArticle(body: ArticleInput) {
			await wait(120);
			check(validateArticleInput(body));
			if (store.articles.has(body.slug)) throw duplicate('slug', t.errors.duplicateSlug);
			const rec: ArticleRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.articles.set(rec.slug, rec);
			return clone(rec);
		},
		async updateArticle(slug, body) {
			await wait(120);
			if (!store.articles.has(slug)) throw notFound();
			if (body.slug !== slug) throw invalid({ slug: [t.errors.idMismatch] });
			check(validateArticleInput(body));
			const rec: ArticleRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.articles.set(slug, rec);
			return clone(rec);
		},
		async approveArticle(slug, approved) {
			await wait();
			const a = store.articles.get(slug);
			if (!a) throw notFound();
			a.approved = approved;
			return clone(a);
		},

		async listStats(q = {}) {
			await wait();
			return clone(
				[...store.stats.values()].filter((s) => q.approved === undefined || s.approved === q.approved)
			);
		},
		async createStat(body: Stat) {
			await wait(100);
			check(validateStat(body));
			if (store.stats.has(body.id)) throw duplicate('id', t.errors.duplicateId);
			const rec: StatRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.stats.set(rec.id, rec);
			return clone(rec);
		},
		async updateStat(id, body) {
			await wait(100);
			if (!store.stats.has(id)) throw notFound();
			if (body.id !== id) throw invalid({ id: [t.errors.idMismatch] });
			check(validateStat(body));
			const rec: StatRecord = { ...clone(body), approved: false, updatedAt: now() };
			store.stats.set(id, rec);
			return clone(rec);
		},
		async approveStat(id, approved) {
			await wait();
			const s = store.stats.get(id);
			if (!s) throw notFound();
			s.approved = approved;
			return clone(s);
		}
	};
}
