/**
 * Form actions shared by the "new" and "edit" pages. Every save goes: form → draft → contract body →
 * BFF https check → admin API. Failures come back with the user's draft and per-field errors.
 */
import { fail, redirect, type RequestEvent } from '@sveltejs/kit';
import {
	applyArticleOp,
	applyScenarioOp,
	articleDraftToInput,
	decodeOp,
	scenarioDraftToInput,
	type ArticleDraft
} from '$lib/admin/draft';
import { articleDraftFromForm, scenarioDraftFromForm, statFromForm } from '$lib/admin/form';
import { httpsErrors } from '$lib/admin/rules';
import type { ArticleInput } from '$lib/api/types';
import { admin as t } from '$lib/i18n/cs/admin';
import { confirmed, saveFailure } from './bff';
import { getAdminClient } from './client';

type Ev = RequestEvent;

// ───────────── Scenarios ─────────────

export async function saveScenario(event: Ev, lockedId?: string) {
	const fd = await event.request.formData();
	const draft = scenarioDraftFromForm(fd, lockedId);
	const body = scenarioDraftToInput(draft);
	const client = await getAdminClient(event.fetch);
	try {
		if (lockedId) await client.updateScenario(lockedId, body);
		else await client.createScenario(body);
	} catch (e) {
		return saveFailure(e, draft, 'id', t.errors.duplicateId);
	}
	redirect(303, `/admin/scenarios/${encodeURIComponent(body.id)}?${lockedId ? 'saved' : 'created'}=1`);
}

/** No-JS structural edit (add/remove/reorder): apply and re-render, nothing is saved. */
export async function scenarioOp(event: Ev, lockedId?: string) {
	const fd = await event.request.formData();
	const draft = scenarioDraftFromForm(fd, lockedId);
	const op = decodeOp(String(fd.get('_op') ?? ''));
	if (op) applyScenarioOp(draft, op);
	return { values: draft, errors: {}, message: null };
}

// ───────────── Articles ─────────────

async function resolveExample(event: Ev, draft: ArticleDraft, exampleId: string): Promise<ArticleDraft> {
	if (!exampleId || exampleId === draft.example?.scenarioId) return draft;
	try {
		const rec = await (await getAdminClient(event.fetch)).getScenario(exampleId);
		return { ...draft, example: rec.scenario, flagZoneIds: [...rec.flagZoneIds] };
	} catch {
		return draft;
	}
}

export async function saveArticle(event: Ev, lockedSlug?: string) {
	const fd = await event.request.formData();
	const parsed = articleDraftFromForm(fd, lockedSlug);
	const draft = await resolveExample(event, parsed.draft, parsed.exampleId);
	const body = articleDraftToInput(draft);

	// BFF rule, enforced here as well as in the browser: sources are https only.
	const errors = body.realCase ? httpsErrors([['realCase.sourceUrl', body.realCase.sourceUrl]]) : {};
	if (!body.example) errors.example = [t.errors.required];
	if (Object.keys(errors).length) return fail(400, { values: draft, errors, message: null });

	const client = await getAdminClient(event.fetch);
	try {
		if (lockedSlug) await client.updateArticle(lockedSlug, body as ArticleInput);
		else await client.createArticle(body as ArticleInput);
	} catch (e) {
		return saveFailure(e, draft, 'slug', t.errors.duplicateSlug);
	}
	redirect(303, `/admin/articles/${encodeURIComponent(body.slug)}?${lockedSlug ? 'saved' : 'created'}=1`);
}

export async function articleOp(event: Ev, lockedSlug?: string) {
	const fd = await event.request.formData();
	const parsed = articleDraftFromForm(fd, lockedSlug);
	const draft = await resolveExample(event, parsed.draft, parsed.exampleId);
	const op = decodeOp(String(fd.get('_op') ?? ''));
	if (op) applyArticleOp(draft, op);
	return { values: draft, errors: {}, message: null };
}

// ───────────── Approve (all three) ─────────────

export async function approve(
	event: Ev,
	kind: 'scenario' | 'article' | 'stat',
	id: string,
	checks: number,
	back: string
) {
	const fd = await event.request.formData();
	const approved = fd.get('approved') === 'true';
	if (approved && !confirmed(fd, checks)) {
		return fail(400, { values: null, errors: {}, message: t.approve.confirmMissing, approveId: id });
	}
	const client = await getAdminClient(event.fetch);
	try {
		if (kind === 'scenario') await client.approveScenario(id, approved);
		else if (kind === 'article') await client.approveArticle(id, approved);
		else await client.approveStat(id, approved);
	} catch (e) {
		const failure = saveFailure(e, null, 'id', '');
		return fail(failure.status, { ...failure.data, approveId: id });
	}
	redirect(303, `${back}${back.includes('?') ? '&' : '?'}done=${approved ? 'approved' : 'unapproved'}`);
}

// ───────────── Stats ─────────────

export async function saveStat(event: Ev) {
	const fd = await event.request.formData();
	const existing = String(fd.get('_id') ?? '') || undefined;
	const stat = statFromForm(fd, existing);
	const errors = httpsErrors([['sourceUrl', stat.sourceUrl]]);
	if (Object.keys(errors).length)
		return fail(400, { values: stat, errors, message: null, statId: existing ?? '' });
	const client = await getAdminClient(event.fetch);
	try {
		if (existing) await client.updateStat(existing, stat);
		else await client.createStat(stat);
	} catch (e) {
		const failure = saveFailure(e, stat, 'id', t.errors.duplicateId);
		return fail(failure.status, { ...failure.data, statId: existing ?? '' });
	}
	redirect(
		303,
		`/admin/stats?stat=${encodeURIComponent(stat.id)}&${existing ? 'saved' : 'created'}=1#stat-${stat.id}`
	);
}
