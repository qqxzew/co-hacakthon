/**
 * sessionStorage only (no cookies, no localStorage, hard rule 10). Every access is wrapped:
 * private mode or a blocked storage must never break the game.
 */
function get(key: string): string | null {
	try {
		return sessionStorage.getItem(key);
	} catch {
		return null;
	}
}
function set(key: string, value: string) {
	try {
		sessionStorage.setItem(key, value);
	} catch {
		/* storage blocked: the value lives for this page only */
	}
}
function del(key: string) {
	try {
		sessionStorage.removeItem(key);
	} catch {
		/* ignore */
	}
}

/** RFC 4122 v4. crypto.randomUUID needs a secure context, which a school LAN over http isn't. */
export function uuid(): string {
	if (typeof crypto !== 'undefined' && 'randomUUID' in crypto && window.isSecureContext)
		return crypto.randomUUID();
	const b = new Uint8Array(16);
	crypto.getRandomValues(b);
	b[6] = (b[6] & 0x0f) | 0x40;
	b[8] = (b[8] & 0x3f) | 0x80;
	const h = [...b].map((x) => x.toString(16).padStart(2, '0')).join('');
	return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}

const memory = new Map<string, string>();

/** One sessionId per room, reused on reload so Join resumes the same player. */
export function sessionId(code: string): string {
	const key = `hacek.sid.${code}`;
	const existing = get(key) ?? memory.get(key);
	if (existing) return existing;
	const id = uuid();
	set(key, id);
	memory.set(key, id);
	return id;
}

export const hostToken = {
	get: (code: string) => get(`hacek.host.${code}`),
	set: (code: string, token: string) => set(`hacek.host.${code}`, token)
};

export const teacherToken = {
	get: (code: string) => get(`hacek.teacher.${code}`),
	set: (code: string, token: string) => set(`hacek.teacher.${code}`, token)
};

/** Small UI progress flags (e.g. onboarding step) so a reload doesn't restart the join flow. */
export const uiState = {
	get: (code: string, name: string) => get(`hacek.ui.${code}.${name}`),
	set: (code: string, name: string, value: string) => set(`hacek.ui.${code}.${name}`, value),
	clear: (code: string, name: string) => del(`hacek.ui.${code}.${name}`)
};
