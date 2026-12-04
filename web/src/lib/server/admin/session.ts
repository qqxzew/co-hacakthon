/**
 * Admin session + login rate limit. Everything lives in this process's memory: a restart logs
 * everyone out, which is fine for a handful of editors. Nothing here is logged.
 *
 * The session cookie is the only cookie in the whole app (see hooks.server.ts).
 */
import { createHash, randomBytes, timingSafeEqual } from 'node:crypto';

export const SESSION_COOKIE = 'hacek_admin';
export const SESSION_TTL_MS = 8 * 60 * 60 * 1000;
const MAX_SESSIONS = 200;

const LIMIT_WINDOW_MS = 15 * 60 * 1000;
const LIMIT_PER_CLIENT = 5;
const LIMIT_GLOBAL = 100;

interface Store {
	sessions: Map<string, number>; // id → expiresAt
	attempts: Map<string, { failures: number; resetAt: number }>;
	global: { failures: number; resetAt: number };
	salt: Buffer;
}

// Kept on globalThis so a dev-server HMR reload of this module doesn't log everyone out.
const g = globalThis as typeof globalThis & { __hacekAdmin?: Store };
const store: Store = (g.__hacekAdmin ??= {
	sessions: new Map(),
	attempts: new Map(),
	global: { failures: 0, resetAt: 0 },
	salt: randomBytes(16)
});

function digest(value: string): Buffer {
	return createHash('sha256').update(value, 'utf8').digest();
}

/** Constant-time password check. Hashing first makes both sides the same length. */
export function passwordMatches(given: string, expected: string): boolean {
	if (!expected) return false;
	return timingSafeEqual(digest(given), digest(expected));
}

function prune(now: number) {
	for (const [id, exp] of store.sessions) if (exp <= now) store.sessions.delete(id);
	for (const [k, a] of store.attempts) if (a.resetAt <= now) store.attempts.delete(k);
}

export function createSession(now = Date.now()): { id: string; expiresAt: number } {
	prune(now);
	// Hard cap: drop the oldest sessions rather than grow without bound.
	while (store.sessions.size >= MAX_SESSIONS) {
		const oldest = store.sessions.keys().next().value;
		if (oldest === undefined) break;
		store.sessions.delete(oldest);
	}
	const id = randomBytes(32).toString('base64url');
	const expiresAt = now + SESSION_TTL_MS;
	store.sessions.set(id, expiresAt);
	return { id, expiresAt };
}

/** Returns the session's expiry (ms) or null when the id is unknown or expired. */
export function readSession(id: string | undefined, now = Date.now()): number | null {
	if (!id || id.length > 100) return null;
	const exp = store.sessions.get(id);
	if (exp === undefined) return null;
	if (exp <= now) {
		store.sessions.delete(id);
		return null;
	}
	return exp;
}

export function destroySession(id: string | undefined) {
	if (id) store.sessions.delete(id);
}

/** Client addresses are only ever kept as a salted hash, and only in memory. */
function clientKey(address: string): string {
	return createHash('sha256').update(store.salt).update(address).digest('base64url');
}

export interface LimitState {
	blocked: boolean;
	retryAfterMs: number;
	/** Failed attempts this client has left before the lock. */
	left: number;
}

export function loginLimit(address: string, now = Date.now()): LimitState {
	if (store.global.resetAt <= now) store.global = { failures: 0, resetAt: now + LIMIT_WINDOW_MS };
	const a = store.attempts.get(clientKey(address));
	const used = a && a.resetAt > now ? a.failures : 0;
	if (a && used >= LIMIT_PER_CLIENT) return { blocked: true, retryAfterMs: a.resetAt - now, left: 0 };
	if (store.global.failures >= LIMIT_GLOBAL) {
		return { blocked: true, retryAfterMs: store.global.resetAt - now, left: 0 };
	}
	return { blocked: false, retryAfterMs: 0, left: LIMIT_PER_CLIENT - used };
}

export function recordLoginFailure(address: string, now = Date.now()) {
	prune(now);
	const key = clientKey(address);
	const a = store.attempts.get(key);
	if (!a || a.resetAt <= now) store.attempts.set(key, { failures: 1, resetAt: now + LIMIT_WINDOW_MS });
	else a.failures += 1;
	if (store.global.resetAt <= now) store.global = { failures: 0, resetAt: now + LIMIT_WINDOW_MS };
	store.global.failures += 1;
}

export function clearLoginFailures(address: string) {
	store.attempts.delete(clientKey(address));
}

/** Only internal admin paths are accepted as a post-login target (no open redirect). */
export function safeNext(raw: string | null | undefined): string {
	if (!raw) return '/admin';
	if (!raw.startsWith('/admin') || raw.startsWith('//') || raw.includes('\\')) return '/admin';
	if (raw.startsWith('/admin/login') || raw.startsWith('/admin/logout')) return '/admin';
	return raw;
}
