/** Helpers for /kontrola: client-side image rules, error mapping, quote highlighting. */
import { RestError } from '$lib/api/errors';
import type { CheckFinding } from '$lib/api/types';

export const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
export const MAX_TEXT = 4000;
export const IMAGE_TYPES = ['image/png', 'image/jpeg'];

export type CheckErrorKind =
	'tooLarge' | 'unsupported' | 'rateLimited' | 'aiUnavailable' | 'network' | 'invalid' | 'generic';

export interface CheckErrorState {
	kind: CheckErrorKind;
	/** Seconds until a retry makes sense (429), when the server says so. */
	retryAfter: number | null;
}

/** Same rules as the API (413/415), checked before anything leaves the browser. */
export function validateImage(file: File): CheckErrorKind | null {
	if (!IMAGE_TYPES.includes(file.type)) return 'unsupported';
	if (file.size > MAX_IMAGE_BYTES) return 'tooLarge';
	return null;
}

export function toCheckError(err: unknown): CheckErrorState {
	if (!(err instanceof RestError)) return { kind: 'generic', retryAfter: null };
	const { status, code } = err;
	// The contract has no Retry-After header; accept a numeric `retryAfter` extension if the API adds one.
	const extra = (err.problem as unknown as Record<string, unknown>).retryAfter;
	const retryAfter = typeof extra === 'number' && extra > 0 ? Math.ceil(extra) : null;
	if (status === 413 || code === 'tooLarge') return { kind: 'tooLarge', retryAfter: null };
	if (status === 415 || code === 'unsupportedMedia') return { kind: 'unsupported', retryAfter: null };
	if (status === 429 || code === 'rateLimited') return { kind: 'rateLimited', retryAfter };
	if (status === 503 || code === 'aiUnavailable') return { kind: 'aiUnavailable', retryAfter: null };
	if (status === 0 || code === 'network') return { kind: 'network', retryAfter: null };
	if (status === 400) return { kind: 'invalid', retryAfter: null };
	return { kind: 'generic', retryAfter: null };
}

export interface Segment {
	text: string;
	/** 1-based finding number when this segment is a highlighted quote. */
	n?: number;
}

/**
 * Splits `text` into plain and highlighted parts. Each finding's quote is matched once (exact first,
 * then case-insensitive); overlaps keep the earlier finding.
 */
export function highlight(text: string, findings: readonly CheckFinding[]): Segment[] {
	const lower = text.toLocaleLowerCase('cs');
	const ranges: { start: number; end: number; n: number }[] = [];
	findings.forEach((f, i) => {
		const q = f.quote.trim();
		if (!q) return;
		let start = text.indexOf(q);
		if (start < 0) start = lower.indexOf(q.toLocaleLowerCase('cs'));
		if (start < 0) return;
		const end = start + q.length;
		if (ranges.some((r) => start < r.end && end > r.start)) return;
		ranges.push({ start, end, n: i + 1 });
	});
	ranges.sort((a, b) => a.start - b.start);
	const out: Segment[] = [];
	let at = 0;
	for (const r of ranges) {
		if (r.start > at) out.push({ text: text.slice(at, r.start) });
		out.push({ text: text.slice(r.start, r.end), n: r.n });
		at = r.end;
	}
	if (at < text.length) out.push({ text: text.slice(at) });
	return out;
}

export function formatBytes(n: number): string {
	if (n < 1024 * 1024) return `${Math.max(1, Math.round(n / 1024))} kB`;
	return `${(n / 1024 / 1024).toLocaleString('cs-CZ', { maximumFractionDigits: 1 })} MB`;
}
