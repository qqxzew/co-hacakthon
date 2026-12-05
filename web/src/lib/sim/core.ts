/**
 * Engine core in TypeScript, ported line by line from the Rust crate (`engine/src/lib.rs`, `rng.rs`),
 * so the TS simulator gives the same numbers as the WASM build for the same config (checked by
 * `parity.check.ts`). No imports, so `node golden.check.ts` can run it.
 *
 * - 6 arms (triggers), one Beta(α, β) per arm per kid, stored from Beta(1, 1).
 * - Outcome value s: fell 1 · partial 0.5 · resisted 0 · verified 0 · timeout → no update.
 * - Weight: probe 1.0, quiz 0.5. Update α += w·s, β += w·(1−s).
 * - Class prior: sample from (α + S·m, β + S·(1−m)), m = class mean of the arm, S = 2.
 * - Pick: warm-up (first untouched arm in ARMS order), else argmax of θ; never the same arm 3× in a row.
 */

export const ARMS = ['urgency', 'reward', 'authority', 'lossFear', 'friend', 'crowd'] as const;
export type Arm = (typeof ARMS)[number];
export const ARM_COUNT = ARMS.length;

export type Outcome = 'fell' | 'partial' | 'resisted' | 'verified' | 'timeout';
export const OUTCOMES: readonly Outcome[] = ['fell', 'partial', 'resisted', 'verified', 'timeout'];
export const OUTCOME_VALUE: Record<Outcome, number | null> = {
	fell: 1,
	partial: 0.5,
	resisted: 0,
	verified: 0,
	timeout: null
};

export type EventKind = 'quiz' | 'probe';
export const WEIGHT: Record<EventKind, number> = { probe: 1, quiz: 0.5 };

export const START_ALPHA = 1;
export const START_BETA = 1;
/** S in α0 = 1 + S·m. */
export const PRIOR_STRENGTH = 2;
/** Class mean of an arm nobody has touched yet. */
export const DEFAULT_CLASS_MEAN = 0.5;
/** Tie-break weight of the class mean in the rule policy's score. */
export const RULE_TIE_EPS = 1e-9;
/** mainTrick needs at least this many non-timeout events on the arm. */
export const MAIN_TRICK_MIN_EVENTS = 2;

/** One kid's posterior, flat: index = arm. Used by the golden fixture check. */
export interface ArmState {
	alpha: number[];
	beta: number[];
	touched: boolean[];
}

export function freshArms(alpha0 = START_ALPHA, beta0 = START_BETA): ArmState {
	return {
		alpha: Array(ARM_COUNT).fill(alpha0),
		beta: Array(ARM_COUNT).fill(beta0),
		touched: Array(ARM_COUNT).fill(false)
	};
}

/** Bayesian update. Timeout changes nothing (and does not count as touched). */
export function update(arms: ArmState, arm: number, outcome: Outcome, weight: number): void {
	const s = OUTCOME_VALUE[outcome];
	if (s === null) return;
	arms.alpha[arm] += weight * s;
	arms.beta[arm] += weight * (1 - s);
	arms.touched[arm] = true;
}

/** True if picking `arm` now would make it 3× in a row. */
export function blocked(arm: number, lastPicks: readonly number[]): boolean {
	const n = lastPicks.length;
	return n >= 2 && lastPicks[n - 1] === arm && lastPicks[n - 2] === arm;
}

/** Policy step with θ given (sampling kept outside), as in the Rust `pick`. */
export function pick(
	touched: readonly boolean[],
	theta: readonly number[],
	lastPicks: readonly number[]
): number {
	for (let a = 0; a < ARM_COUNT; a++) if (!touched[a] && !blocked(a, lastPicks)) return a;
	let best = -1;
	let bestV = -Infinity;
	for (let a = 0; a < ARM_COUNT; a++) {
		if (blocked(a, lastPicks)) continue;
		const v = Number.isNaN(theta[a]) ? -Infinity : theta[a];
		if (best < 0 || v > bestV) {
			best = a;
			bestV = v;
		}
	}
	return best;
}

export function clamp01(x: number): number {
	return Number.isNaN(x) ? DEFAULT_CLASS_MEAN : Math.min(1, Math.max(0, x));
}

/** The reveal's main trick: argmax posterior mean among arms with ≥ 2 events; −1 if none qualifies. */
export function mainArm(means: ArrayLike<number>, events: ArrayLike<number>): number {
	let best = -1;
	for (let i = 0; i < ARM_COUNT; i++) {
		if (events[i] < MAIN_TRICK_MIN_EVENTS || Number.isNaN(means[i])) continue;
		if (best < 0 || means[i] > means[best]) best = i;
	}
	return best;
}

// ───────────── randomness: xoshiro256** seeded by splitmix64, as in rng.rs ─────────────

const TWO_POW_32 = 4294967296;
const TWO_POW_21 = 2097152;
const TWO_POW_M53 = 1 / 9007199254740992;
const TAU = 2 * Math.PI;
const MASK64 = (1n << 64n) - 1n;

/**
 * xoshiro256**, bit-identical to the Rust `Rng`. The 64-bit words are kept as hi/lo uint32 pairs
 * (BigInt only for seeding), so a draw costs a handful of 32-bit operations.
 */
export class Rng {
	private h0 = 0;
	private l0 = 0;
	private h1 = 0;
	private l1 = 0;
	private h2 = 0;
	private l2 = 0;
	private h3 = 0;
	private l3 = 0;

	constructor(seed: number) {
		let sm = BigInt(Math.max(0, Math.floor(seed))) & MASK64;
		const words: number[] = [];
		for (let i = 0; i < 4; i++) {
			sm = (sm + 0x9e3779b97f4a7c15n) & MASK64;
			let z = sm;
			z = ((z ^ (z >> 30n)) * 0xbf58476d1ce4e5b9n) & MASK64;
			z = ((z ^ (z >> 27n)) * 0x94d049bb133111ebn) & MASK64;
			z ^= z >> 31n;
			words.push(Number(z >> 32n), Number(z & 0xffffffffn));
		}
		[this.h0, this.l0, this.h1, this.l1, this.h2, this.l2, this.h3, this.l3] = words;
	}

	/** One xoshiro step; returns the top 53 bits of the result as an integer. */
	private next53(): number {
		// result = rotl(s1 · 5, 7) · 9
		let p = this.l1 * 5;
		let lo = p >>> 0;
		let hi = (Math.imul(this.h1, 5) + Math.floor(p / TWO_POW_32)) >>> 0;
		const rh = ((hi << 7) | (lo >>> 25)) >>> 0;
		const rl = ((lo << 7) | (hi >>> 25)) >>> 0;
		p = rl * 9;
		lo = p >>> 0;
		hi = (Math.imul(rh, 9) + Math.floor(p / TWO_POW_32)) >>> 0;

		const th = ((this.h1 << 17) | (this.l1 >>> 15)) >>> 0;
		const tl = (this.l1 << 17) >>> 0;
		this.h2 = (this.h2 ^ this.h0) >>> 0;
		this.l2 = (this.l2 ^ this.l0) >>> 0;
		this.h3 = (this.h3 ^ this.h1) >>> 0;
		this.l3 = (this.l3 ^ this.l1) >>> 0;
		this.h1 = (this.h1 ^ this.h2) >>> 0;
		this.l1 = (this.l1 ^ this.l2) >>> 0;
		this.h0 = (this.h0 ^ this.h3) >>> 0;
		this.l0 = (this.l0 ^ this.l3) >>> 0;
		this.h2 = (this.h2 ^ th) >>> 0;
		this.l2 = (this.l2 ^ tl) >>> 0;
		// s3 = rotl(s3, 45) = swap halves, then rotl 13
		const h3 = this.h3;
		this.h3 = ((this.l3 << 13) | (h3 >>> 19)) >>> 0;
		this.l3 = ((h3 << 13) | (this.l3 >>> 19)) >>> 0;

		return hi * TWO_POW_21 + (lo >>> 11);
	}

	/** Uniform in [0, 1). */
	nextF64(): number {
		return this.next53() * TWO_POW_M53;
	}

	/** Uniform in (0, 1), safe to take ln of. */
	nextF64Open(): number {
		return (this.next53() + 0.5) * TWO_POW_M53;
	}

	/** Standard normal, Box–Muller, one draw per call (no cached spare). */
	normal(): number {
		const u1 = this.nextF64Open();
		const u2 = this.nextF64();
		return Math.sqrt(-2 * Math.log(u1)) * Math.cos(TAU * u2);
	}

	/** Gamma(shape, 1), Marsaglia–Tsang; shape < 1 boosted with U^(1/shape). */
	gamma(shape: number): number {
		if (!(shape > 0 && Number.isFinite(shape))) return 0;
		if (shape < 1) {
			const u = this.nextF64Open();
			return this.gamma(shape + 1) * Math.pow(u, 1 / shape);
		}
		const d = shape - 1 / 3;
		const c = 1 / Math.sqrt(9 * d);
		for (;;) {
			const x = this.normal();
			let v = 1 + c * x;
			if (v <= 0) continue;
			v = v * v * v;
			const u = this.nextF64Open();
			const x2 = x * x;
			if (u < 1 - 0.0331 * x2 * x2) return d * v;
			if (Math.log(u) < 0.5 * x2 + d * (1 - v + Math.log(v))) return d * v;
		}
	}

	beta(a: number, b: number): number {
		const x = this.gamma(a);
		const y = this.gamma(b);
		const s = x + y;
		return s > 0 ? x / s : 0.5;
	}
}

// ───────────── Beta density (for the posterior curves) ─────────────

/** ln Γ(x) (Lanczos, g = 7). */
export function lnGamma(x: number): number {
	const g = [
		0.99999999999980993, 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059,
		12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7
	];
	if (x < 0.5) return Math.log(Math.PI / Math.sin(Math.PI * x)) - lnGamma(1 - x);
	x -= 1;
	let a = g[0];
	const t = x + 7.5;
	for (let i = 1; i < 9; i++) a += g[i] / (x + i);
	return 0.5 * Math.log(2 * Math.PI) + (x + 0.5) * Math.log(t) - t + Math.log(a);
}

export function betaPdf(x: number, a: number, b: number): number {
	if (x <= 0 || x >= 1) return 0;
	const lnB = lnGamma(a) + lnGamma(b) - lnGamma(a + b);
	return Math.exp((a - 1) * Math.log(x) + (b - 1) * Math.log(1 - x) - lnB);
}
