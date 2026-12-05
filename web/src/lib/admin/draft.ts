/**
 * Editor model. A draft is the contract shape with the optional bits kept around (options, breakdown
 * lines, the real case), so hiding a section never throws away what was typed. `*ToInput` turns a draft
 * into the exact contract body. Structural ops (add/remove/reorder) work on the client ($state proxy)
 * and on the server (no-JS form posts) alike.
 */
import type {
	ArticleInput,
	Option,
	Scenario,
	ScenarioInput,
	ScenarioRecord,
	Trigger,
	World
} from '$lib/api/types';
import { OPTION_KINDS, type ScenarioKind } from './rules';

export interface ScenarioDraft {
	id: string;
	isScam: boolean;
	trigger: Trigger | null;
	world: World;
	level: 1 | 2 | 3;
	kinds: ScenarioKind[];
	flagZoneIds: string[];
	options: Option[];
	correctOptionId: string | null;
	lines: string[];
	scenario: Scenario;
}

export interface ArticleDraft {
	slug: string;
	world: World;
	title: string;
	lead: string;
	trick: Trigger;
	example: Scenario | null;
	flagZoneIds: string[];
	whyItWorks: string[];
	whatToDo: string[];
	hasRealCase: boolean;
	realCase: { text: string; sourceUrl: string };
}

export function scenarioDraft(s: ScenarioInput | ScenarioRecord): ScenarioDraft {
	return {
		id: s.id,
		isScam: s.isScam,
		trigger: s.trigger,
		world: s.world,
		level: s.level,
		kinds: [...s.kinds],
		flagZoneIds: [...s.flagZoneIds],
		options: structuredClone(s.options ?? []),
		correctOptionId: s.correctOptionId,
		lines: s.breakdown?.lines.length ? [...s.breakdown.lines] : [''],
		scenario: structuredClone(s.scenario)
	};
}

export function blankScenarioDraft(): ScenarioDraft {
	return {
		id: '',
		isScam: true,
		trigger: null,
		world: 'gaming',
		level: 2,
		kinds: ['tapFlag'],
		flagZoneIds: [],
		options: [],
		correctOptionId: null,
		lines: [''],
		scenario: {
			scenarioId: '',
			world: 'gaming',
			channel: 'chat',
			sender: { name: '' },
			items: [{ itemId: 'i1', from: 'them', parts: [{ zoneId: 'z1', text: '' }] }]
		}
	};
}

export const needsOptions = (kinds: readonly string[]) =>
	kinds.some((k) => (OPTION_KINDS as readonly string[]).includes(k));

const clean = (v: string) => v.trim();

export function scenarioDraftToInput(d: ScenarioDraft): ScenarioInput {
	const opts = needsOptions(d.kinds);
	const scenario: Scenario = plain(d.scenario);
	scenario.scenarioId = d.id;
	scenario.world = d.world;
	const lines = d.lines.map(clean).filter(Boolean);
	return {
		id: d.id,
		isScam: d.isScam,
		trigger: d.isScam ? d.trigger : null,
		world: d.world,
		level: d.level,
		kinds: [...d.kinds],
		flagZoneIds: d.isScam ? [...d.flagZoneIds] : [],
		options: opts ? d.options.map((o) => ({ optionId: o.optionId, text: clean(o.text) })) : null,
		correctOptionId: opts ? d.correctOptionId : null,
		breakdown: d.isScam && d.trigger ? { trick: d.trigger, lines } : null,
		scenario
	};
}

/** What the article editor's example picker needs from each scenario record. */
export interface PickableScenario {
	id: string;
	name: string;
	world: World;
	approved: boolean;
	scenario: Scenario;
	flagZoneIds: string[];
}

export function pickable(list: ScenarioRecord[]): PickableScenario[] {
	return list
		.map((s) => ({
			id: s.id,
			name: s.scenario.sender.name,
			world: s.world,
			approved: s.approved,
			scenario: s.scenario,
			flagZoneIds: s.flagZoneIds
		}))
		.sort((a, b) => Number(b.approved) - Number(a.approved) || a.name.localeCompare(b.name, 'cs'));
}

export function articleDraft(a: ArticleInput): ArticleDraft {
	return {
		slug: a.slug,
		world: a.world,
		title: a.title,
		lead: a.lead,
		trick: a.trick,
		example: structuredClone(a.example),
		flagZoneIds: [...a.flagZoneIds],
		whyItWorks: a.whyItWorks.length ? [...a.whyItWorks] : [''],
		whatToDo: a.whatToDo.length ? [...a.whatToDo] : [''],
		hasRealCase: !!a.realCase,
		realCase: a.realCase ? { ...a.realCase } : { text: '', sourceUrl: '' }
	};
}

export function blankArticleDraft(): ArticleDraft {
	return {
		slug: '',
		world: 'gaming',
		title: '',
		lead: '',
		trick: 'urgency',
		example: null,
		flagZoneIds: [],
		whyItWorks: [''],
		whatToDo: [''],
		hasRealCase: false,
		realCase: { text: '', sourceUrl: 'https://' }
	};
}

/** `example` may still be null here; the caller resolves it (or validation reports it). */
export function articleDraftToInput(
	d: ArticleDraft
): Omit<ArticleInput, 'example'> & { example: Scenario | null } {
	return {
		slug: d.slug,
		world: d.world,
		title: clean(d.title),
		lead: clean(d.lead),
		trick: d.trick,
		example: d.example ? plain(d.example) : null,
		flagZoneIds: [...d.flagZoneIds],
		whyItWorks: d.whyItWorks.map(clean).filter(Boolean),
		whatToDo: d.whatToDo.map(clean).filter(Boolean),
		realCase: d.hasRealCase ? { text: clean(d.realCase.text), sourceUrl: clean(d.realCase.sourceUrl) } : null
	};
}

/** A plain deep copy (also of a Svelte $state proxy, which structuredClone refuses). */
function plain<T>(v: T): T {
	return JSON.parse(JSON.stringify(v)) as T;
}

// ───────────── Ids ─────────────

export function nextId(prefix: string, existing: Iterable<string>): string {
	const taken = new Set(existing);
	let n = 0;
	const re = new RegExp(`^${prefix}(\\d+)$`);
	for (const id of taken) {
		const m = re.exec(id);
		if (m) n = Math.max(n, Number(m[1]));
	}
	let id = `${prefix}${n + 1}`;
	while (taken.has(id)) id = `${prefix}${++n + 1}`;
	return id;
}

export const zoneIds = (s: Scenario) => s.items.flatMap((i) => i.parts.map((p) => p.zoneId));

// ───────────── Ops ─────────────

export type ListKey = 'lines' | 'whyItWorks' | 'whatToDo';

export type Op =
	| { op: 'addItem' }
	| { op: 'removeItem'; i: number }
	| { op: 'moveItem'; i: number; d: number }
	| { op: 'addPart'; i: number }
	| { op: 'removePart'; i: number; j: number }
	| { op: 'movePart'; i: number; j: number; d: number }
	| { op: 'addOption' }
	| { op: 'removeOption'; i: number }
	| { op: 'listAdd'; key: ListKey }
	| { op: 'listRemove'; key: ListKey; i: number }
	| { op: 'listMove'; key: ListKey; i: number; d: number };

/** "movePart:1:2:-1" etc. Used as the value of no-JS op buttons. */
export function encodeOp(o: Op): string {
	return [
		o.op,
		...Object.entries(o)
			.filter(([k]) => k !== 'op')
			.map(([, v]) => v)
	].join(':');
}

export function decodeOp(raw: string | null): Op | null {
	if (!raw) return null;
	const [op, ...a] = raw.split(':');
	const n = a.map(Number);
	const keyOk = (k: string): k is ListKey => k === 'lines' || k === 'whyItWorks' || k === 'whatToDo';
	switch (op) {
		case 'addItem':
		case 'addOption':
			return { op };
		case 'removeItem':
		case 'addPart':
		case 'removeOption':
			return Number.isInteger(n[0]) ? ({ op, i: n[0] } as Op) : null;
		case 'moveItem':
			return { op, i: n[0], d: n[1] };
		case 'removePart':
			return { op, i: n[0], j: n[1] };
		case 'movePart':
			return { op, i: n[0], j: n[1], d: n[2] };
		case 'listAdd':
			return keyOk(a[0]) ? { op, key: a[0] } : null;
		case 'listRemove':
			return keyOk(a[0]) ? { op, key: a[0], i: n[1] } : null;
		case 'listMove':
			return keyOk(a[0]) ? { op, key: a[0], i: n[1], d: n[2] } : null;
		default:
			return null;
	}
}

function move<T>(arr: T[], i: number, d: number) {
	const j = i + d;
	if (i < 0 || j < 0 || i >= arr.length || j >= arr.length) return;
	const [x] = arr.splice(i, 1);
	arr.splice(j, 0, x);
}

/** Mutates the draft (works on a Svelte $state proxy). */
export function applyScenarioOp(d: ScenarioDraft, o: Op) {
	const items = d.scenario.items;
	const dropFlags = (ids: string[]) => (d.flagZoneIds = d.flagZoneIds.filter((z) => !ids.includes(z)));
	switch (o.op) {
		case 'addItem': {
			const zid = nextId('z', zoneIds(d.scenario));
			const last = items.at(-1);
			items.push({
				itemId: nextId(
					'i',
					items.map((i) => i.itemId)
				),
				from: 'them',
				parts: [{ zoneId: zid, text: '' }],
				...(last?.delayMs ? { delayMs: last.delayMs + 1500 } : {})
			});
			break;
		}
		case 'removeItem':
			if (items.length > 1 && items[o.i]) dropFlags(items.splice(o.i, 1)[0].parts.map((p) => p.zoneId));
			break;
		case 'moveItem':
			move(items, o.i, o.d);
			break;
		case 'addPart':
			items[o.i]?.parts.push({ zoneId: nextId('z', zoneIds(d.scenario)), text: '' });
			break;
		case 'removePart': {
			const parts = items[o.i]?.parts;
			if (parts && parts.length > 1 && parts[o.j]) dropFlags([parts.splice(o.j, 1)[0].zoneId]);
			break;
		}
		case 'movePart':
			if (items[o.i]) move(items[o.i].parts, o.j, o.d);
			break;
		case 'addOption':
			d.options.push({
				optionId: nextId(
					'o',
					d.options.map((x) => x.optionId)
				),
				text: ''
			});
			break;
		case 'removeOption': {
			const [gone] = d.options.splice(o.i, 1);
			if (gone && d.correctOptionId === gone.optionId) d.correctOptionId = null;
			break;
		}
		case 'listAdd':
		case 'listRemove':
		case 'listMove':
			if (o.key === 'lines') applyListOp(d.lines, o, 3);
			break;
	}
}

export function applyArticleOp(d: ArticleDraft, o: Op) {
	if (o.op !== 'listAdd' && o.op !== 'listRemove' && o.op !== 'listMove') return;
	if (o.key === 'whyItWorks' || o.key === 'whatToDo') applyListOp(d[o.key], o, 8);
}

function applyListOp(list: string[], o: Op, max: number) {
	if (o.op === 'listAdd' && list.length < max) list.push('');
	else if (o.op === 'listRemove' && list.length > 1) list.splice(o.i, 1);
	else if (o.op === 'listMove') move(list, o.i, o.d);
}
