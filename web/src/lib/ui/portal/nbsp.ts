const NBSP = '\u00a0';
const WJ = '\u2060';

/**
 * Czech typography: a one-letter preposition or conjunction (v, s, k, z, o, u, a, i) must not end a
 * line, a number stays on the line with its unit ("15 h", "5 sekund“", "po 3 hodinách"), digit groups
 * and dates stay whole ("116 111", "1 284", "26. 4. 2025"), a number range doesn't break at its dash
 * ("15–19 h"), "e-mail" doesn't break at its hyphen and "Policie ČR" stays together. Glue them with
 * no-break characters (a word joiner where the visible character must stay as it is).
 */
export function nbsp(text: string): string {
	return (
		text
			.replace(/(?<=^|[\s(„])([aiouvszkAIOUVSZK])\s+/g, `$1${NBSP}`)
			.replace(
				/(\d)\s+(h|min|Kč|let|dní|dnů|minut|sekund|sekundy|hodin|hodiny|hodinách)(?=[\s.,;)“"]|$)/g,
				`$1${NBSP}$2`
			)
			.replace(/(\d)\s+pracovních\s+(dnů|dní)/g, `$1${NBSP}pracovních${NBSP}$2`)
			.replace(/(\d)\s(?=\d{3}(?!\d))/g, `$1${NBSP}`)
			// A phone number ("116 111") doesn't start a line on its own: keep it with the word before.
			.replace(/\s(?=\d{3}\u00a0\d{3}(?!\d))/g, NBSP)
			.replace(/(\d\.)\s(?=\d)/g, `$1${NBSP}`)
			.replace(/(\d)\s*–\s*(\d)/g, `$1${WJ}–${WJ}$2`)
			.replace(/\b([eE])-mail/g, `$1-${WJ}mail`)
			.replace(/(Polici[eií])\s+ČR/g, `$1${NBSP}ČR`)
	);
}
