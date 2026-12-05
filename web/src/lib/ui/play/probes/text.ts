/**
 * Text helpers for the phone UI.
 * Probe links are rendered as styled text only, never as <a> (hard rule: scam links are never links).
 */
const LINK =
	/((?:https?:\/\/)?[a-z0-9-]+(?:\.[a-z0-9-]+)*\.(?:cz|sk|net|com|gg|info|xyz|ru|gift|io|eu|org)(?:\/[^\s,)]*)?)/gi;

const NBSP = ' ';

/**
 * Czech typography for server text: a one-letter preposition or conjunction never ends a line, a
 * grouped number ("1 200", "482 913") stays in one piece and so does "40 %".
 */
export function glue(text: string): string {
	return text
		.replace(/(?<=^|[\s(„])([aiouvszkAIOUVSZK])\s+/g, `$1${NBSP}`)
		.replace(/(\d) (?=\d{3}(?!\d))/g, `$1${NBSP}`)
		.replace(/(\d) %/g, `$1${NBSP}%`);
}

/** Splits probe text into plain parts (glued, see above) and link-looking parts (hosts, host/path). */
export function splitLinks(text: string): { text: string; link: boolean }[] {
	const out: { text: string; link: boolean }[] = [];
	let last = 0;
	for (const m of text.matchAll(LINK)) {
		const i = m.index ?? 0;
		if (i > last) out.push({ text: glue(text.slice(last, i)), link: false });
		out.push({ text: m[0], link: true });
		last = i + m[0].length;
	}
	if (last < text.length) out.push({ text: glue(text.slice(last)), link: false });
	return out;
}

/** A link cut after "-", "." and "/", so it wraps only there (render a <wbr> between the chunks). */
export function linkChunks(link: string): string[] {
	return link.split(/(?<=[-./])/);
}
