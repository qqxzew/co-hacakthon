/**
 * Loads ../contracts/fixtures/*.json and resolves `{ "$ref": "file.json" }` values.
 * Only imported by mock code, so production bundles never contain fixtures.
 */
const files = import.meta.glob('../../../../../contracts/fixtures/*.json', {
	eager: true,
	import: 'default'
}) as Record<string, unknown>;

const byName = new Map<string, unknown>();
for (const [path, value] of Object.entries(files)) byName.set(path.split('/').pop()!, value);

function isRef(v: unknown): v is { $ref: string } {
	return !!v && typeof v === 'object' && !Array.isArray(v) && Object.keys(v).length === 1 && '$ref' in v;
}

export function resolveRefs<T>(value: T): T {
	if (isRef(value)) {
		const target = byName.get(value.$ref);
		if (target === undefined) throw new Error(`fixture not found: ${value.$ref}`);
		return resolveRefs(structuredClone(target)) as T;
	}
	if (Array.isArray(value)) return value.map((v) => resolveRefs(v)) as T;
	if (value && typeof value === 'object') {
		const out: Record<string, unknown> = {};
		for (const [k, v] of Object.entries(value)) out[k] = resolveRefs(v);
		return out as T;
	}
	return value;
}

/** A deep copy of a fixture file with refs resolved. `name` without or with `.json`. */
export function fixture<T>(name: string): T {
	const file = name.endsWith('.json') ? name : `${name}.json`;
	const value = byName.get(file);
	if (value === undefined) throw new Error(`fixture not found: ${file}`);
	return resolveRefs(structuredClone(value)) as T;
}

export function hasFixture(name: string): boolean {
	return byName.has(name.endsWith('.json') ? name : `${name}.json`);
}

/** Keys that carry `Iso` times in the contract. In mock-lesson.json they are relative ("+N" / "-N"). */
const TIME_KEYS = new Set(['serverNow', 'endsAt', 'unlockAt', 'expiresAt', 'until', 'at', 'phaseEndsAt']);
const REL = /^[+-]\d+$/;
const DURATION_KEYS = new Set([
	'spinnerMs',
	'autoResumeAfterMs',
	'delayMs',
	'verifyCostMs',
	'seconds',
	'countdownSec'
]);

/**
 * Turns relative times into absolute ISO strings.
 * `baseReal` = the wall-clock ms the event happens at; `speed` compresses durations (2 = twice as fast).
 */
export function materialize<T>(value: T, baseReal: number, speed = 1): T {
	const walk = (v: unknown, key: string | null): unknown => {
		if (typeof v === 'string' && key && TIME_KEYS.has(key) && REL.test(v)) {
			return new Date(baseReal + Number(v) / speed).toISOString();
		}
		// Durations shrink with the clock, so a sped-up lesson stays internally consistent.
		if (typeof v === 'number' && key && speed !== 1 && DURATION_KEYS.has(key)) {
			return Math.max(key.endsWith('Sec') || key === 'seconds' ? 1 : 0, Math.round(v / speed));
		}
		if (Array.isArray(v)) return v.map((x) => walk(x, null));
		if (v && typeof v === 'object') {
			const out: Record<string, unknown> = {};
			for (const [k, x] of Object.entries(v)) out[k] = walk(x, k);
			return out;
		}
		return v;
	};
	return walk(value, null) as T;
}

/** Shifts absolute ISO times (in TIME_KEYS) by `ms`. Used to re-time static fixtures to "now". */
export function shiftTimes<T>(value: T, ms: number): T {
	const walk = (v: unknown, key: string | null): unknown => {
		if (typeof v === 'string' && key && TIME_KEYS.has(key) && !REL.test(v) && !Number.isNaN(Date.parse(v))) {
			return new Date(Date.parse(v) + ms).toISOString();
		}
		if (Array.isArray(v)) return v.map((x) => walk(x, null));
		if (v && typeof v === 'object') {
			const out: Record<string, unknown> = {};
			for (const [k, x] of Object.entries(v)) out[k] = walk(x, k);
			return out;
		}
		return v;
	};
	return walk(value, null) as T;
}
