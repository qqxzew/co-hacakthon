/**
 * Server-aligned clock. All deadlines from the server are absolute ISO times; a countdown is
 * `deadline - (Date.now() + offset)`, where offset comes from `serverNow` in JoinResult/HostState.
 * `clock.now` is reactive (ticks every 100 ms while the page is open).
 */
class Clock {
	offset = $state(0);
	now = $state(Date.now());
	private timer: ReturnType<typeof setInterval> | null = null;

	constructor() {
		if (typeof window !== 'undefined')
			this.timer = setInterval(() => (this.now = Date.now() + this.offset), 100);
	}

	sync(serverNowIso: string) {
		const t = Date.parse(serverNowIso);
		if (!Number.isNaN(t)) {
			this.offset = t - Date.now();
			this.now = Date.now() + this.offset;
		}
	}

	/** Non-reactive read of server time. */
	serverNow(): number {
		return Date.now() + this.offset;
	}

	/** Reactive ms until `iso` (negative when past). */
	until(iso: string | null | undefined): number {
		if (!iso) return Infinity;
		return Date.parse(iso) - this.now;
	}

	isPast(iso: string | null | undefined): boolean {
		return !!iso && Date.parse(iso) <= this.serverNow();
	}

	dispose() {
		if (this.timer) clearInterval(this.timer);
	}
}

export const clock = new Clock();

export function formatClock(ms: number): string {
	const s = Math.max(0, Math.ceil(ms / 1000));
	const m = Math.floor(s / 60);
	return m > 0 ? `${m}:${String(s % 60).padStart(2, '0')}` : String(s);
}
