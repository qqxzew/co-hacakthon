/**
 * Glue between SvelteKit actions/loads and the admin API: maps RestError → form failure or error page.
 * Messages are generic on purpose; nothing is logged.
 */
import { error, fail } from '@sveltejs/kit';
import { RestError } from '$lib/api/errors';
import type { FieldErrors } from '$lib/admin/rules';
import { normaliseErrorKey } from '$lib/admin/form';
import { admin as t } from '$lib/i18n/cs/admin';

export interface FormFailure<V> {
	values: V;
	errors: FieldErrors;
	message: string | null;
}

function normalise(errors: Record<string, string[]> | undefined): FieldErrors {
	const out: FieldErrors = {};
	for (const [k, v] of Object.entries(errors ?? {})) {
		const key = normaliseErrorKey(k);
		(out[key] ??= []).push(...(Array.isArray(v) ? v : [String(v)]));
	}
	return out;
}

/** A failed save → `fail()` with the user's values kept, or the error page for 404. */
export function saveFailure<V>(e: unknown, values: V, conflictKey: string, conflictMessage: string) {
	if (!(e instanceof RestError)) {
		return fail(500, { values, errors: {}, message: t.errors.unknown } satisfies FormFailure<V>);
	}
	const errors = normalise(e.problem.errors);
	if (e.status === 400) {
		const fallback = { '': [e.problem.detail ?? e.problem.title] };
		return fail(400, {
			values,
			errors: Object.keys(errors).length ? errors : fallback,
			message: null
		} satisfies FormFailure<V>);
	}
	if (e.status === 409) {
		const fallback = { [conflictKey]: [conflictMessage] };
		return fail(409, {
			values,
			errors: Object.keys(errors).length ? errors : fallback,
			message: null
		} satisfies FormFailure<V>);
	}
	if (e.status === 404) error(404, t.errors.notFound);
	if (e.status === 401 || e.status === 403) {
		return fail(502, { values, errors: {}, message: t.errors.unauthorized } satisfies FormFailure<V>);
	}
	return fail(503, { values, errors: {}, message: t.errors.network } satisfies FormFailure<V>);
}

/** Loads: turn API failures into the admin error page with a useful message. */
export async function loadOr<T>(fn: () => Promise<T>): Promise<T> {
	try {
		return await fn();
	} catch (e) {
		if (e instanceof RestError) {
			if (e.status === 404) error(404, t.errors.notFound);
			if (e.status === 401 || e.status === 403) error(502, t.errors.unauthorized);
			error(503, t.errors.networkLoad);
		}
		throw e;
	}
}

/** Approve/unapprove forms require every sign-off checkbox (the no-JS confirm). */
export function confirmed(fd: FormData, count: number): boolean {
	for (let i = 0; i < count; i++) if (fd.get(`_check${i}`) !== 'on') return false;
	return true;
}
