import type { HubErrorCode, Problem } from './types';

const HUB_CODES: readonly HubErrorCode[] = [
	'roomNotFound',
	'roomEnded',
	'notAccepting',
	'kicked',
	'badToken',
	'wrongPhase',
	'paused',
	'roundOver',
	'notUnlocked',
	'locked',
	'alreadyAnswered',
	'expired',
	'noRerollsLeft',
	'notEnoughPoints',
	'shopClosed',
	'rateLimited',
	'invalid'
];

/** A rejected hub call. `code` is always a known HubErrorCode (unknown → 'invalid'). */
export class HubError extends Error {
	readonly code: HubErrorCode;
	constructor(code: HubErrorCode) {
		super(code);
		this.name = 'HubError';
		this.code = code;
	}
	get terminal() {
		return this.code === 'kicked' || this.code === 'roomEnded';
	}
}

/**
 * SignalR surfaces a HubException as
 * "An unexpected error occurred invoking 'Join' on the server. HubException: roomNotFound".
 * We take the last word and check it against the contract list.
 */
export function toHubError(err: unknown): HubError {
	if (err instanceof HubError) return err;
	const message = err instanceof Error ? err.message : String(err ?? '');
	const tail =
		/HubException:\s*([A-Za-z]+)\s*$/.exec(message)?.[1] ?? message.trim().split(/\s+/).pop() ?? '';
	const code = (HUB_CODES as readonly string[]).includes(tail) ? (tail as HubErrorCode) : 'invalid';
	return new HubError(code);
}

export function isHubError(err: unknown, ...codes: HubErrorCode[]): err is HubError {
	return err instanceof HubError && (codes.length === 0 || codes.includes(err.code));
}

/** A failed REST call. `problem` is the parsed application/problem+json body (or a synthetic one). */
export class RestError extends Error {
	readonly status: number;
	readonly problem: Problem;
	constructor(problem: Problem) {
		super(problem.code ?? problem.title);
		this.name = 'RestError';
		this.status = problem.status;
		this.problem = problem;
	}
	get code(): string {
		return this.problem.code ?? 'unknown';
	}
}

export async function toRestError(res: Response): Promise<RestError> {
	let problem: Problem = { status: res.status, title: res.statusText || 'Error' };
	try {
		const body = (await res.json()) as Partial<Problem>;
		if (body && typeof body === 'object') problem = { ...problem, ...body, status: res.status };
	} catch {
		/* not JSON */
	}
	return new RestError(problem);
}
