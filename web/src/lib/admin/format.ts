/** Date/time formatting for the admin. Fixed zone so server and browser render the same text. */
const TZ = 'Europe/Prague';
const time = new Intl.DateTimeFormat('cs-CZ', { hour: '2-digit', minute: '2-digit', timeZone: TZ });
const day = new Intl.DateTimeFormat('cs-CZ', { day: 'numeric', month: 'numeric', timeZone: TZ });
const long = new Intl.DateTimeFormat('cs-CZ', {
	weekday: 'long',
	day: 'numeric',
	month: 'long',
	timeZone: TZ
});

export const formatTime = (ms: number | string) => time.format(new Date(ms));

/** "4. 12. 22:40" */
export function formatStamp(iso: string): string {
	const d = new Date(iso);
	if (Number.isNaN(d.getTime())) return '';
	return `${day.format(d)} ${time.format(d)}`;
}

/** "sobota 5. prosince" */
export const formatLongDay = (ms: number) => long.format(new Date(ms));

/** First visible line of a scenario, for list rows. */
export function firstLine(items: { parts: { text: string }[] }[], max = 90): string {
	const text = items
		.flatMap((i) => i.parts.map((p) => p.text))
		.join(' ')
		.replace(/\s+/g, ' ')
		.trim();
	return text.length > max ? `${text.slice(0, max - 1).trimEnd()}…` : text;
}
