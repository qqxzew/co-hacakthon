/**
 * Form ↔ contract shapes. Admin forms name their fields with the same camelCase JSON paths the API
 * uses for validation errors (`scenario.items[0].parts[1].text`), so one string links an input, its
 * value and its error message. Works with and without JavaScript.
 */
import type { Scenario, ScenarioItem, Stat, Zone } from '$lib/api/types';
import type { ArticleDraft, ScenarioDraft } from './draft';
import type { ScenarioKind } from './rules';

type Raw = Record<string, unknown>;

function tokens(path: string): (string | number)[] {
	const out: (string | number)[] = [];
	for (const part of path.split('.')) {
		const m = /^([^[\]]+)((?:\[\d+\])*)$/.exec(part);
		if (!m) return [];
		out.push(m[1]);
		for (const idx of m[2].matchAll(/\[(\d+)\]/g)) out.push(Number(idx[1]));
	}
	return out;
}

/** FormData → nested object. Repeated names become arrays. Names starting with "_" are skipped. */
export function unflatten(fd: FormData): Raw {
	const root: Raw = {};
	for (const key of new Set(fd.keys())) {
		if (key.startsWith('_')) continue;
		const all = fd.getAll(key).filter((v): v is string => typeof v === 'string');
		const value: unknown = all.length > 1 ? all : all[0];
		const path = tokens(key);
		if (!path.length || path.length > 12) continue;
		// No prototype pollution through crafted field names.
		if (path.some((p) => p === '__proto__' || p === 'constructor' || p === 'prototype')) continue;
		if (path.some((p) => typeof p === 'number' && p > 500)) continue;
		let node: Raw | unknown[] = root;
		path.forEach((tok, i) => {
			const last = i === path.length - 1;
			const holder = node as Record<string | number, unknown>;
			if (last) holder[tok] = value;
			else {
				holder[tok] ??= typeof path[i + 1] === 'number' ? [] : {};
				node = holder[tok] as Raw;
			}
		});
	}
	return root;
}

const str = (v: unknown) => (typeof v === 'string' ? v.trim() : '');
const strOr = (v: unknown) => (typeof v === 'string' && v.trim() ? v.trim() : undefined);
const list = (v: unknown): unknown[] =>
	Array.isArray(v) ? v.filter((x) => x !== undefined) : v === undefined ? [] : [v];
const strings = (v: unknown) => list(v).map(str);
const obj = (v: unknown): Raw => (v && typeof v === 'object' && !Array.isArray(v) ? (v as Raw) : {});
const on = (v: unknown) => v === 'on' || v === 'true';

export function scenarioFromRaw(raw: Raw, id: string): Scenario {
	const s = obj(raw);
	const sender = obj(s.sender);
	const items: ScenarioItem[] = list(s.items).map((x) => {
		const it = obj(x);
		const delay = str(it.delayMs);
		const parts: Zone[] = list(it.parts).map((y) => {
			const z = obj(y);
			const kind = str(z.kind) as Zone['kind'] | '';
			// Keep the text as typed (spacing inside a bubble matters), only drop outer whitespace.
			return { zoneId: str(z.zoneId), text: str(z.text), ...(kind && kind !== 'text' ? { kind } : {}) };
		});
		return {
			itemId: str(it.itemId),
			from: (str(it.from) || 'them') as ScenarioItem['from'],
			parts,
			...(delay && delay !== '0' ? { delayMs: Number(delay) } : {})
		};
	});
	const brand = strOr(s.brand);
	const handle = strOr(sender.handle);
	return {
		scenarioId: id,
		world: str(s.world) as Scenario['world'],
		channel: str(s.channel) as Scenario['channel'],
		...(brand ? { brand } : {}),
		sender: {
			name: str(sender.name),
			...(handle ? { handle } : {}),
			...(on(sender.verified) ? { verified: true } : {}),
			...(on(sender.looksLikeClassmate) ? { looksLikeClassmate: true } : {})
		},
		items
	};
}

/** `lockedId` = the path id on edit (the form can't change it). Keeps empty rows; see draft.ts. */
export function scenarioDraftFromForm(fd: FormData, lockedId?: string): ScenarioDraft {
	const raw = unflatten(fd);
	const id = lockedId ?? str(raw.id);
	const world = str(raw.world) as ScenarioDraft['world'];
	const scenario = scenarioFromRaw(raw.scenario as Raw, id);
	scenario.world = world;
	const lines = list(obj(raw.breakdown).lines).map((v) => (typeof v === 'string' ? v : ''));
	return {
		id,
		isScam: str(raw.isScam) !== 'false',
		trigger: (str(raw.trigger) || null) as ScenarioDraft['trigger'],
		world,
		level: Number(str(raw.level) || 0) as ScenarioDraft['level'],
		kinds: strings(raw.kinds).filter(Boolean) as ScenarioKind[],
		flagZoneIds: strings(raw.flagZoneIds).filter(Boolean),
		options: list(raw.options).map((x) => {
			const o = obj(x);
			return { optionId: str(o.optionId), text: typeof o.text === 'string' ? o.text : '' };
		}),
		correctOptionId: str(raw.correctOptionId) || null,
		lines: lines.length ? lines : [''],
		scenario
	};
}

/** The article form also carries `_exampleId` (picked scenario) and `_example` (current example JSON). */
export function articleDraftFromForm(
	fd: FormData,
	lockedSlug?: string
): { draft: ArticleDraft; exampleId: string } {
	const raw = unflatten(fd);
	let example: Scenario | null = null;
	try {
		const parsed: unknown = JSON.parse(str(fd.get('_example')) || 'null');
		if (parsed && typeof parsed === 'object' && Array.isArray((parsed as Scenario).items))
			example = parsed as Scenario;
	} catch {
		example = null;
	}
	const rc = obj(raw.realCase);
	const listOf = (v: unknown) => {
		const l = list(v).map((x) => (typeof x === 'string' ? x : ''));
		return l.length ? l : [''];
	};
	return {
		draft: {
			slug: lockedSlug ?? str(raw.slug),
			world: str(raw.world) as ArticleDraft['world'],
			title: str(raw.title),
			lead: str(raw.lead),
			trick: str(raw.trick) as ArticleDraft['trick'],
			example,
			flagZoneIds: strings(raw.flagZoneIds).filter(Boolean),
			whyItWorks: listOf(raw.whyItWorks),
			whatToDo: listOf(raw.whatToDo),
			hasRealCase: on(raw.hasRealCase),
			realCase: { text: str(rc.text), sourceUrl: str(rc.sourceUrl) }
		},
		exampleId: str(fd.get('_exampleId'))
	};
}

export function statFromForm(fd: FormData, lockedId?: string): Stat {
	const raw = unflatten(fd);
	return {
		id: lockedId ?? str(raw.id),
		value: str(raw.value),
		label: str(raw.label),
		sourceUrl: str(raw.sourceUrl)
	};
}

/** Normalises API error keys ("$.Scenario.Items[0].Text", "Scenario.Items[0]") to our camelCase paths. */
export function normaliseErrorKey(key: string): string {
	return key
		.replace(/^\$\.?/, '')
		.split('.')
		.map((seg) => (seg ? seg[0].toLowerCase() + seg.slice(1) : seg))
		.join('.');
}

/** A safe element id for a field path (`scenario.items[0].text` → `f-scenario-items-0-text`). */
export function fieldId(path: string): string {
	return 'f-' + path.replace(/[^a-zA-Z0-9]+/g, '-').replace(/-$/, '');
}

/**
 * Stable text form of a draft for "unsaved changes": inputs turn `undefined` into `false`, `null` or
 * "", so those all count as empty.
 */
export function canon(value: unknown): string {
	return JSON.stringify(value, (_k, v: unknown) =>
		v === false || v === null || v === '' || v === undefined ? undefined : v
	);
}

/**
 * Keeps a <select> choice made before hydration. Svelte's `bind:value` on a select writes the bound
 * value back into the DOM when the page hydrates, so the editors render selects with `selected`
 * attributes plus `onchange` instead (an attribute never overrides a choice the user already made).
 * Call once on mount: every select whose value differs from its server-rendered default gets its
 * change handler run, so the draft catches up with what is on screen.
 */
export function replayEarlyChoices(root: HTMLElement) {
	for (const sel of root.querySelectorAll('select')) {
		const initial = Array.from(sel.options).find((o) => o.defaultSelected) ?? sel.options[0];
		if (initial && sel.value !== initial.value) sel.dispatchEvent(new Event('change', { bubbles: true }));
	}
}
