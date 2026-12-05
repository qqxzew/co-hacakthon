/**
 * Splits probe text into plain parts and link-looking parts (hosts, host/path).
 * Link parts are rendered as styled text only, never as <a> (hard rule: scam links are never links).
 */
const LINK =
	/((?:https?:\/\/)?[a-z0-9-]+(?:\.[a-z0-9-]+)*\.(?:cz|sk|net|com|gg|info|xyz|ru|gift|io|eu|org)(?:\/[^\s,)]*)?)/gi;

export function splitLinks(text: string): { text: string; link: boolean }[] {
	const out: { text: string; link: boolean }[] = [];
	let last = 0;
	for (const m of text.matchAll(LINK)) {
		const i = m.index ?? 0;
		if (i > last) out.push({ text: text.slice(last, i), link: false });
		out.push({ text: m[0], link: true });
		last = i + m[0].length;
	}
	if (last < text.length) out.push({ text: text.slice(last), link: false });
	return out;
}
