const NBSP = ' ';
const WJ = '⁠';

/**
 * Czech typography: a one-letter preposition or conjunction (v, s, k, z, o, u, a, i) must not end a
 * line, a number stays on the line with its unit ("15 h", "45 minut"), a number range doesn't break
 * at its dash ("15–19 h") and "Policie ČR" stays together. Glue them with no-break characters.
 */
export function nbsp(text: string): string {
	return text
		.replace(/(?<=^|[\s(„])([aiouvszkAIOUVSZK])\s+/g, `$1${NBSP}`)
		.replace(/(\d)\s+(h|min|Kč|let|dní|minut|sekund|sekundy)(?=[\s.,;)]|$)/g, `$1${NBSP}$2`)
		.replace(/(\d)\s*–\s*(\d)/g, `$1${WJ}–${WJ}$2`)
		.replace(/(Polici[eií])\s+ČR/g, `$1${NBSP}ČR`);
}
