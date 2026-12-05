/** Helpers shared by the portal content pages (articles, stats, news). */
import type { ArticleSummary, World } from '$lib/api/types';
import { nbsp } from '$lib/ui/portal/nbsp';

/** Czech URL slugs for `?svet=` so a filtered list is shareable and readable. */
export const worldSlugs: Record<World, string> = {
	gaming: 'hry',
	marketplace: 'bazar',
	social: 'socialni-site',
	family: 'rodina',
	easyMoney: 'rychly-vydelek',
	sms: 'sms'
};

export const worldOrder = Object.keys(worldSlugs) as World[];

/** Accepts the Czech slug or the contract value (`?svet=hry` and `?svet=gaming` both work). */
export function worldFromParam(value: string | null | undefined): World | null {
	if (!value) return null;
	const v = value.trim();
	const bySlug = worldOrder.find((w) => worldSlugs[w] === v.toLowerCase());
	if (bySlug) return bySlug;
	return worldOrder.find((w) => w === v) ?? null;
}

export function worldHref(world: World | null): string {
	return world ? `/clanky?svet=${worldSlugs[world]}` : '/clanky';
}

/**
 * Up to `max` articles that share the world (first) or the trick with `current`. When nothing
 * matches, falls back to the newest others so the reader is never left at a dead end.
 */
export function relatedArticles(
	all: ArticleSummary[],
	current: Pick<ArticleSummary, 'slug' | 'world' | 'trick'>,
	max = 3
): (ArticleSummary & { reason: 'world' | 'trick' | 'other' })[] {
	const others = all.filter((a) => a.slug !== current.slug);
	const sameWorld = others.filter((a) => a.world === current.world);
	const sameTrick = others.filter((a) => a.world !== current.world && a.trick === current.trick);
	const matches = [
		...sameWorld.map((a) => ({ ...a, reason: 'world' as const })),
		...sameTrick.map((a) => ({ ...a, reason: 'trick' as const }))
	];
	if (matches.length) return matches.slice(0, max);
	return others.slice(0, Math.min(2, max)).map((a) => ({ ...a, reason: 'other' as const }));
}

const SOURCES: [RegExp, string][] = [
	[/(^|\.)policie\.gov\.cz$/, 'Policie ČR'],
	[/(^|\.)ceskenoviny\.cz$/, 'ČTK / České noviny'],
	[/(^|\.)seznamzpravy\.cz$/, 'Seznam Zprávy'],
	[/(^|\.)ct24\.ceskatelevize\.cz$/, 'ČT24'],
	[/(^|\.)ceskatelevize\.cz$/, 'Česká televize'],
	[/(^|\.)e15\.cz$/, 'E15'],
	[/(^|\.)novinky\.cz$/, 'Novinky.cz'],
	[/(^|\.)denik\.cz$/, 'Deník'],
	[/(^|\.)lupa\.cz$/, 'Lupa.cz'],
	[/(^|\.)irozhlas\.cz$/, 'iROZHLAS'],
	[/(^|\.)idnes\.cz$/, 'iDNES.cz'],
	[/(^|\.)iprima\.cz$/, 'iPrima'],
	[/(^|\.)echo24\.cz$/, 'Echo24'],
	[/(^|\.)nukib\.gov\.cz$/, 'NÚKIB'],
	[/(^|\.)csirt\.cz$/, 'CSIRT.CZ'],
	[/(^|\.)linkabezpeci\.cz$/, 'Linka bezpečí'],
	[/(^|\.)e-bezpeci\.cz$/, 'E-Bezpečí'],
	[/(^|\.)cnb\.cz$/, 'Česká národní banka'],
	[/(^|\.)cbaonline\.cz$/, 'Česká bankovní asociace']
];

export function hostOf(url: string): string {
	try {
		return new URL(url).hostname.replace(/^www\./, '');
	} catch {
		return url;
	}
}

/** A readable publisher name for a source URL ("Policie ČR"), or its bare host name. */
export function sourceName(url: string): string {
	const host = hostOf(url);
	return SOURCES.find(([re]) => re.test(host))?.[1] ?? host;
}

const longDate = new Intl.DateTimeFormat('cs-CZ', {
	day: 'numeric',
	month: 'long',
	year: 'numeric',
	timeZone: 'UTC'
});
const dayMonth = new Intl.DateTimeFormat('cs-CZ', { day: 'numeric', month: 'long', timeZone: 'UTC' });

function toUtcDate(value: string): Date | null {
	const d = new Date(/^\d{4}-\d{2}-\d{2}$/.test(value) ? `${value}T00:00:00Z` : value);
	return Number.isNaN(d.getTime()) ? null : d;
}

/** "25. listopadu 2026". Formatted in UTC so server and browser agree. */
export function formatDate(value: string): string {
	const d = toUtcDate(value);
	return d ? longDate.format(d) : value;
}

/** "25. listopadu" (the year is shown separately in the news timeline). */
export function formatDayMonth(value: string): string {
	const d = toUtcDate(value);
	return d ? dayMonth.format(d) : value;
}

/**
 * Splits a stat value into a small prefix, the big numeral and a small suffix:
 * "přes 75 000" → ["přes ", "75 000", ""], "2,13 mld. Kč" → ["", "2,13", " mld. Kč"], "26 %" → ["", "26 %", ""].
 * Spaces inside the numeral become non-breaking so "21 137" never wraps.
 */
export function splitStatValue(value: string): { pre: string; big: string; post: string } {
	const m = /\d(?:[\d\s.,]*\d)?(?:\s?%)?/.exec(value);
	if (!m) return { pre: '', big: value, post: '' };
	return {
		pre: value.slice(0, m.index),
		big: m[0].replace(/\s/g, '\u00a0'),
		post: value.slice(m.index + m[0].length)
	};
}

/**
 * Czech typography for portal text: `nbsp()` from the portal, plus digit groups glued together so
 * "10 000 Kč" or "1 284" never breaks inside the number, and "e-šmejdi" never breaks after "e-".
 */
export function typo(text: string): string {
	return nbsp(text)
		.replace(/(\d)[ \u00a0](?=\d{3}(?!\d))/g, '$1\u00a0')
		.replace(/(^|[\s(\u201e])([eE])-(?=\p{L})/gu, '$1$2\u2011');
}
