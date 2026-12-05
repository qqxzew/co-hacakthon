/**
 * Content rules for the admin area, shared by the editor (live hints) and the server (BFF checks and
 * the mock API). They mirror the contract (openapi.yaml ScenarioInput / ArticleInput / Stat) plus the
 * content rules in CLAUDE.md: fake brands only, sources over https.
 *
 * Error keys are camelCase JSON paths, e.g. `scenario.items[0].parts[1].text`, `realCase.sourceUrl`.
 */
import type { ArticleInput, Scenario, ScenarioInput, Stat, Trigger, World } from '$lib/api/types';
import { brands } from '$lib/content/catalog';
import { admin as t } from '$lib/i18n/cs/admin';

export type FieldErrors = Record<string, string[]>;

export const WORLDS: World[] = ['gaming', 'marketplace', 'social', 'family', 'easyMoney', 'sms'];
export const TRIGGERS: Trigger[] = ['urgency', 'reward', 'authority', 'lossFear', 'friend', 'crowd'];
export const KINDS = ['tapFlag', 'liveChat', 'var', 'blitz', 'bet', 'team'] as const;
export type ScenarioKind = (typeof KINDS)[number];
export const OPTION_KINDS: ScenarioKind[] = ['liveChat', 'bet', 'team'];
export const CHANNELS: Scenario['channel'][] = ['chat', 'sms', 'email', 'web', 'notification'];
export const FROMS = ['them', 'me', 'system'] as const;
export const ZONE_KINDS = ['text', 'link', 'button', 'image'] as const;

export const ID_RE = /^[a-z0-9][a-z0-9-]{2,63}$/;
export const SLUG_RE = /^[a-z0-9-]+$/;

export const FAKE_BRAND_NAMES = brands.map((b) => b.name);

/**
 * Real brands kids know. Any of these in a scenario text or sender fails with `realBrand`.
 * Whole-word, case-insensitive. Kept short and obvious; the fake list in content/brands.json is the
 * positive rule, this only catches slips.
 */
export const REAL_BRANDS = [
	'Instagram',
	'Facebook',
	'Messenger',
	'WhatsApp',
	'TikTok',
	'Snapchat',
	'Telegram',
	'Discord',
	'YouTube',
	'Twitch',
	'Steam',
	'Roblox',
	'Robux',
	'Fortnite',
	'V-Bucks',
	'Minecraft',
	'Counter-Strike',
	'Valorant',
	'Brawl Stars',
	'Epic Games',
	'PlayStation',
	'Xbox',
	'Nintendo',
	'Netflix',
	'Spotify',
	'PayPal',
	'Revolut',
	'Vinted',
	'Bazoš',
	'Sbazar',
	'Aukro',
	'Temu',
	'Shein',
	'Alza',
	'Zásilkovna',
	'Packeta',
	'Česká pošta',
	'PPL',
	'DPD',
	'GLS',
	'ČSOB',
	'Komerční banka',
	'Česká spořitelna',
	'Moneta',
	'Air Bank',
	'Fio banka',
	'Raiffeisenbank',
	'UniCredit',
	'mBank',
	'Google',
	'Apple',
	'iCloud',
	'Microsoft'
];

const escape = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const REAL_RE = new RegExp(
	`(?<![\\p{L}\\p{N}])(${REAL_BRANDS.map(escape).join('|')})(?![\\p{L}\\p{N}])`,
	'giu'
);

/** Real brand names found in `text` (as written in the list, de-duplicated). */
export function findRealBrands(text: string | undefined | null): string[] {
	if (!text) return [];
	const found = new Set<string>();
	for (const m of text.matchAll(REAL_RE)) {
		const hit = REAL_BRANDS.find((b) => b.toLowerCase() === m[1].toLowerCase());
		if (hit) found.add(hit);
	}
	return [...found];
}

/** https only, with a real-looking host. Used client- and server-side for every source link. */
export function isHttpsUrl(value: string | undefined | null): boolean {
	if (!value) return false;
	try {
		const u = new URL(value.trim());
		return u.protocol === 'https:' && u.hostname.includes('.') && !u.username && !u.password;
	} catch {
		return false;
	}
}

export function sourceHost(value: string): string {
	try {
		return new URL(value).hostname.replace(/^www\./, '');
	} catch {
		return value;
	}
}

class Collector {
	errors: FieldErrors = {};
	add(key: string, msg: string) {
		const list = (this.errors[key] ??= []);
		if (!list.includes(msg)) list.push(msg);
	}
	get empty() {
		return Object.keys(this.errors).length === 0;
	}
}

const blank = (s: unknown) => typeof s !== 'string' || s.trim() === '';

/** Validates a Scenario (shared by scenarios and article examples). `p` = key prefix. */
function checkScenario(s: Scenario | undefined, p: string, c: Collector): Set<string> {
	const zones = new Set<string>();
	if (!s || typeof s !== 'object') {
		c.add(p, t.errors.required);
		return zones;
	}
	if (!CHANNELS.includes(s.channel)) c.add(`${p}.channel`, t.errors.badValue);
	if (s.brand !== undefined && !FAKE_BRAND_NAMES.includes(s.brand))
		c.add(`${p}.brand`, t.errors.fakeBrandOnly);
	if (blank(s.sender?.name)) c.add(`${p}.sender.name`, t.errors.required);
	for (const b of findRealBrands(s.sender?.name)) c.add(`${p}.sender.name`, t.errors.realBrand(b));
	for (const b of findRealBrands(s.sender?.handle)) c.add(`${p}.sender.handle`, t.errors.realBrand(b));
	if (!Array.isArray(s.items) || s.items.length === 0) {
		c.add(`${p}.items`, t.errors.needItems);
		return zones;
	}
	const itemIds = new Set<string>();
	s.items.forEach((it, i) => {
		const ip = `${p}.items[${i}]`;
		if (blank(it.itemId) || itemIds.has(it.itemId)) c.add(`${ip}.itemId`, t.errors.badValue);
		itemIds.add(it.itemId);
		if (!FROMS.includes(it.from)) c.add(`${ip}.from`, t.errors.badValue);
		if (it.delayMs !== undefined && (!Number.isInteger(it.delayMs) || it.delayMs < 0))
			c.add(`${ip}.delayMs`, t.errors.delay);
		if (!Array.isArray(it.parts) || it.parts.length === 0) {
			c.add(`${ip}.parts`, t.errors.needParts);
			return;
		}
		it.parts.forEach((z, j) => {
			const zp = `${ip}.parts[${j}]`;
			if (blank(z.zoneId)) c.add(`${zp}.zoneId`, t.errors.badValue);
			else if (zones.has(z.zoneId)) c.add(`${zp}.zoneId`, t.errors.duplicateZone);
			zones.add(z.zoneId);
			if (blank(z.text)) c.add(`${zp}.text`, t.errors.required);
			for (const b of findRealBrands(z.text)) c.add(`${zp}.text`, t.errors.realBrand(b));
			if (z.kind !== undefined && !ZONE_KINDS.includes(z.kind)) c.add(`${zp}.kind`, t.errors.badValue);
		});
	});
	return zones;
}

export function validateScenarioInput(input: ScenarioInput): FieldErrors {
	const c = new Collector();
	if (blank(input.id)) c.add('id', t.errors.required);
	else if (!ID_RE.test(input.id)) c.add('id', t.errors.idPattern);
	else if (input.scenario?.scenarioId !== input.id) c.add('id', t.errors.idMismatch);
	if (!WORLDS.includes(input.world)) c.add('world', t.errors.badValue);
	if (![1, 2, 3].includes(input.level)) c.add('level', t.errors.badValue);
	if (!Array.isArray(input.kinds) || input.kinds.length === 0) c.add('kinds', t.errors.pickOne);
	else if (input.kinds.some((k) => !KINDS.includes(k))) c.add('kinds', t.errors.badValue);

	const zones = checkScenario(input.scenario, 'scenario', c);

	if (input.isScam) {
		if (!input.trigger || !TRIGGERS.includes(input.trigger)) c.add('trigger', t.errors.pickTrigger);
		if (!input.flagZoneIds?.length) c.add('flagZoneIds', t.errors.needFlag);
		const lines = input.breakdown?.lines ?? [];
		if (!input.breakdown || lines.length === 0) c.add('breakdown.lines', t.errors.breakdown);
		if (lines.length > 3) c.add('breakdown.lines', t.errors.maxLines);
		lines.forEach((l, i) => blank(l) && c.add(`breakdown.lines[${i}]`, t.errors.required));
	} else if (input.trigger !== null || input.flagZoneIds?.length) {
		c.add('isScam', t.errors.legitNoFlags);
	}
	for (const z of input.flagZoneIds ?? []) if (!zones.has(z)) c.add('flagZoneIds', t.errors.unknownZone);

	const needsOptions = (input.kinds ?? []).some((k) => OPTION_KINDS.includes(k));
	if (needsOptions) {
		const opts = input.options ?? [];
		if (opts.length < 2) c.add('options', t.errors.needOptions);
		opts.forEach((o, i) => blank(o.text) && c.add(`options[${i}].text`, t.errors.required));
		if (!input.correctOptionId || !opts.some((o) => o.optionId === input.correctOptionId))
			c.add('correctOptionId', t.errors.needCorrect);
	}
	return c.errors;
}

export function validateArticleInput(input: ArticleInput): FieldErrors {
	const c = new Collector();
	if (blank(input.slug)) c.add('slug', t.errors.required);
	else if (!SLUG_RE.test(input.slug)) c.add('slug', t.errors.slugPattern);
	if (!WORLDS.includes(input.world)) c.add('world', t.errors.badValue);
	if (!TRIGGERS.includes(input.trick)) c.add('trick', t.errors.pickTrigger);
	if (blank(input.title)) c.add('title', t.errors.required);
	if (blank(input.lead)) c.add('lead', t.errors.required);
	const zones = checkScenario(input.example, 'example', c);
	for (const z of input.flagZoneIds ?? []) if (!zones.has(z)) c.add('flagZoneIds', t.errors.unknownZone);
	for (const key of ['whyItWorks', 'whatToDo'] as const) {
		const list = input[key] ?? [];
		if (list.filter((s) => !blank(s)).length === 0) c.add(key, t.errors.needList);
		list.forEach((s, i) => blank(s) && c.add(`${key}[${i}]`, t.errors.required));
	}
	if (input.realCase) {
		if (blank(input.realCase.text)) c.add('realCase.text', t.errors.required);
		if (!isHttpsUrl(input.realCase.sourceUrl)) c.add('realCase.sourceUrl', t.errors.https);
	}
	return c.errors;
}

export function validateStat(input: Stat): FieldErrors {
	const c = new Collector();
	if (blank(input.id)) c.add('id', t.errors.required);
	else if (!ID_RE.test(input.id)) c.add('id', t.errors.idPattern);
	if (blank(input.value)) c.add('value', t.errors.required);
	if (blank(input.label)) c.add('label', t.errors.required);
	if (!isHttpsUrl(input.sourceUrl)) c.add('sourceUrl', t.errors.https);
	return c.errors;
}

/** Only the https rule: what the BFF enforces itself before calling the real API. */
export function httpsErrors(entries: [key: string, url: string | undefined | null][]): FieldErrors {
	const out: FieldErrors = {};
	for (const [k, url] of entries) if (!isHttpsUrl(url)) out[k] = [t.errors.https];
	return out;
}

/** Real-brand hits per zone, for the editor's live warnings. */
export function realBrandHints(s: Scenario): Record<string, string[]> {
	const out: Record<string, string[]> = {};
	for (const it of s.items)
		for (const z of it.parts) {
			const hits = findRealBrands(z.text);
			if (hits.length) out[z.zoneId] = hits;
		}
	return out;
}
