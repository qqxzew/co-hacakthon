/**
 * TypeScript port of the Rust synthetic-class simulator (`engine/src/sim.rs`), with the same surface as
 * the WASM build (`Simulator.new(cfg)`, `step(n)`, `snapshot()`, `reset()`, `free()`). Same model, same
 * PRNG, same order of draws, so it returns the same snapshots as WASM for the same config
 * (`node src/lib/sim/parity.check.ts`). On top of that it exposes per-kid state (`view()`), which the
 * WASM snapshot does not.
 *
 * Model: each kid has one weakest arm (drawn from WEAKEST_DIST) with P(fall) ~ U(0.55, 0.85), the
 * other arms ~ U(0.05, 0.40). One round = one event per kid: timeout 5 %, else FELL with P(fall),
 * else PARTIAL 10 %, else RESISTED; probe (weight 1) with probability 0.35, else quiz (weight 0.5).
 */
import {
	ARM_COUNT,
	ARMS,
	DEFAULT_CLASS_MEAN,
	MAIN_TRICK_MIN_EVENTS,
	PRIOR_STRENGTH,
	RULE_TIE_EPS,
	Rng,
	START_ALPHA,
	START_BETA,
	clamp01,
	mainArm
} from './core.ts';
import type { ClassView, SimArm, SimConfig, SimPolicy, SimRound, SimSnapshot } from './types.ts';

export const WEAKEST_DIST = [0.22, 0.24, 0.1, 0.14, 0.2, 0.1];
export const WEAK_P_RANGE: [number, number] = [0.55, 0.85];
export const OTHER_P_RANGE: [number, number] = [0.05, 0.4];
export const PROBE_SHARE = 0.35;
export const TIMEOUT_SHARE = 0.05;
export const PARTIAL_SHARE = 0.1;
export const MAX_KIDS = 1_000_000;
export const MAX_EVENTS = 1000;
export const DEFAULT_EVENTS = 13;

const POLICIES: readonly SimPolicy[] = ['thompson', 'random', 'rule'];
/** Indices into OUTCOMES. */
const FELL = 0;
const PARTIAL = 1;
const RESISTED = 2;
const TIMEOUT = 4;
const NONE = 255;

function whole(x: unknown, name: string): number {
	if (typeof x === 'number' && Number.isInteger(x) && x >= 0 && x <= Number.MAX_SAFE_INTEGER) return x;
	throw new Error(`SimConfig.${name} must be a non-negative integer`);
}

export class Simulator {
	private readonly n: number;
	private readonly policy: SimPolicy;
	private readonly seed: number;
	private readonly eventsPerKid: number;
	private readonly classPrior: boolean;

	private rng!: Rng;
	/** Stored state from Beta(1, 1), without the prior. */
	private alpha!: Float64Array;
	private beta!: Float64Array;
	private touched!: Uint8Array;
	private events!: Uint8Array;
	/** Last two picks per kid, oldest first; 255 = none. */
	private last!: Uint8Array;
	private trueP!: Float32Array;
	private weakest!: Uint8Array;
	private classMean = new Float64Array(ARM_COUNT);
	private round = 0;
	private perArmPicks = new Float64Array(ARM_COUNT);
	private picksTotal = 0;
	private hitsTotal = 0;
	private current!: SimRound;
	private history: SimRound[] = [];

	// per-kid extras for view(); they never touch the PRNG
	private lastOutcome!: Int8Array;
	private lastProbe!: Uint8Array;
	private tries!: Uint16Array;

	private constructor(cfg: Required<SimConfig>) {
		this.n = cfg.kids;
		this.policy = cfg.policy;
		this.seed = cfg.seed;
		this.eventsPerKid = cfg.eventsPerKid;
		this.classPrior = cfg.classPrior;
		this.reset();
	}

	/** Throws on an invalid config, like the WASM build. */
	static new(cfg: SimConfig): Simulator {
		if (!POLICIES.includes(cfg.policy))
			throw new Error("SimConfig.policy must be 'thompson' | 'random' | 'rule'");
		const kids = whole(cfg.kids, 'kids');
		const seed = cfg.seed === undefined ? 42 : whole(cfg.seed, 'seed');
		const eventsPerKid =
			cfg.eventsPerKid === undefined ? DEFAULT_EVENTS : whole(cfg.eventsPerKid, 'eventsPerKid');
		if (kids < 1 || kids > MAX_KIDS) throw new Error(`SimConfig.kids must be 1..${MAX_KIDS}`);
		if (eventsPerKid < 1 || eventsPerKid > MAX_EVENTS)
			throw new Error(`SimConfig.eventsPerKid must be 1..${MAX_EVENTS}`);
		return new Simulator({
			kids,
			policy: cfg.policy,
			seed,
			eventsPerKid,
			classPrior: cfg.classPrior ?? true
		});
	}

	/** Regenerate the class from the same seed and start over. */
	reset(): void {
		const n = this.n;
		const A = ARM_COUNT;
		this.rng = new Rng(this.seed);
		this.alpha = new Float64Array(n * A).fill(START_ALPHA);
		this.beta = new Float64Array(n * A).fill(START_BETA);
		this.touched = new Uint8Array(n * A);
		this.events = new Uint8Array(n * A);
		this.last = new Uint8Array(n * 2).fill(NONE);
		this.trueP = new Float32Array(n * A);
		this.weakest = new Uint8Array(n);
		this.lastOutcome = new Int8Array(n).fill(-1);
		this.lastProbe = new Uint8Array(n);
		this.tries = new Uint16Array(n * A);
		for (let k = 0; k < n; k++) {
			const u = this.rng.nextF64();
			let acc = 0;
			let w = A - 1;
			for (let i = 0; i < A; i++) {
				acc += WEAKEST_DIST[i];
				if (u < acc) {
					w = i;
					break;
				}
			}
			for (let i = 0; i < A; i++) {
				const [lo, hi] = i === w ? WEAK_P_RANGE : OTHER_P_RANGE;
				this.trueP[k * A + i] = lo + (hi - lo) * this.rng.nextF64(); // stored as f32, like Rust
			}
			this.weakest[k] = w;
		}
		this.classMean.fill(DEFAULT_CLASS_MEAN);
		this.round = 0;
		this.perArmPicks.fill(0);
		this.picksTotal = 0;
		this.hitsTotal = 0;
		this.current = {
			round: 0,
			weakFoundPct: this.weakFoundPct(),
			hitWeakestPct: 0,
			hitWeakestCumPct: 0,
			fellPct: 0
		};
		this.history = [this.current];
	}

	get done(): boolean {
		return this.round >= this.eventsPerKid;
	}

	/** Play `n` rounds (stops at eventsPerKid) and return the snapshot. */
	step(n: number): SimSnapshot {
		for (let i = 0; i < n; i++) {
			if (this.done) break;
			this.stepOne();
		}
		return this.snapshot();
	}

	snapshot(): SimSnapshot {
		const c = this.current;
		return {
			round: c.round,
			kids: this.n,
			policy: this.policy,
			done: this.done,
			eventsPerKid: this.eventsPerKid,
			weakFoundPct: c.weakFoundPct,
			hitWeakestPct: c.hitWeakestPct,
			hitWeakestCumPct: c.hitWeakestCumPct,
			fellPct: c.fellPct,
			perArmPicks: Array.from(this.perArmPicks),
			armOrder: [...ARMS] as SimArm[],
			history: this.history.map((r) => ({ ...r }))
		};
	}

	free(): void {}

	/** Per-kid state (TS port only). Effective α, β include the class prior when it is on. */
	view(): ClassView {
		const A = ARM_COUNT;
		const n = this.n;
		const alpha = new Float64Array(n * A);
		const beta = new Float64Array(n * A);
		const estimate = new Int8Array(n);
		const lastPick = new Int8Array(n);
		const means = new Float64Array(A);
		for (let k = 0; k < n; k++) {
			for (let i = 0; i < A; i++) {
				const [a, b] = this.effective(k * A + i, i);
				alpha[k * A + i] = a;
				beta[k * A + i] = b;
				means[i] = a / (a + b);
			}
			estimate[k] = mainArm(means, this.events.subarray(k * A, k * A + A));
			const lp = this.last[k * 2 + 1];
			lastPick[k] = lp === NONE ? -1 : lp;
		}
		return {
			kids: n,
			round: this.round,
			alpha,
			beta,
			truth: this.trueP,
			weakest: this.weakest,
			estimate,
			lastPick,
			lastOutcome: this.lastOutcome,
			lastProbe: this.lastProbe,
			tries: this.tries
		};
	}

	// ───────────── internals (mirror sim.rs / lib.rs) ─────────────

	/** (α + S·m, β + S·(1−m)) with the class prior, else the stored (α, β). */
	private effective(j: number, arm: number): [number, number] {
		if (!this.classPrior) return [this.alpha[j], this.beta[j]];
		const m = clamp01(this.classMean[arm]);
		return [this.alpha[j] + PRIOR_STRENGTH * m, this.beta[j] + PRIOR_STRENGTH * (1 - m)];
	}

	private choose(k: number): number {
		const A = ARM_COUNT;
		const base = k * A;
		// allowed(): the same arm never 3× in a row (both last slots filled and equal)
		const l0 = this.last[k * 2];
		const l1 = this.last[k * 2 + 1];
		const blockedArm = l0 !== NONE && l0 === l1 ? l0 : -1;

		if (this.policy !== 'random') {
			for (let i = 0; i < A; i++) if (!this.touched[base + i] && i !== blockedArm) return i;
		}

		let best = -1;
		let bestV = -Infinity;
		for (let i = 0; i < A; i++) {
			let v: number;
			if (this.policy === 'thompson') {
				const [a, b] = this.effective(base + i, i);
				v = this.rng.beta(a, b);
			} else if (this.policy === 'random') {
				v = this.rng.nextF64();
			} else {
				const ws = this.alpha[base + i] - START_ALPHA;
				const w = ws + (this.beta[base + i] - START_BETA);
				const rate = w > 0 ? ws / w : 0;
				const m = this.classPrior ? clamp01(this.classMean[i]) : DEFAULT_CLASS_MEAN;
				v = rate + RULE_TIE_EPS * m;
			}
			// θ is sampled for every arm (blocked ones too), then argmax over the allowed ones
			if (i === blockedArm) continue;
			if (Number.isNaN(v)) v = -Infinity;
			if (best < 0 || v > bestV) {
				best = i;
				bestV = v;
			}
		}
		return best;
	}

	private stepOne(): void {
		const A = ARM_COUNT;
		let hits = 0;
		let fell = 0;
		let picks = 0;
		// The class mean is frozen during the round (it is only recomputed at the end).
		for (let k = 0; k < this.n; k++) {
			const a = this.choose(k);
			const j = k * A + a;
			const p = this.trueP[j];
			let outcome: number;
			if (this.rng.nextF64() < TIMEOUT_SHARE) outcome = TIMEOUT;
			else if (this.rng.nextF64() < p) outcome = FELL;
			else if (this.rng.nextF64() < PARTIAL_SHARE) outcome = PARTIAL;
			else outcome = RESISTED;
			const probe = this.rng.nextF64() < PROBE_SHARE;
			const weight = probe ? 1 : 0.5;
			if (outcome !== TIMEOUT) {
				const s = outcome === FELL ? 1 : outcome === PARTIAL ? 0.5 : 0;
				this.alpha[j] += weight * s;
				this.beta[j] += weight * (1 - s);
				this.touched[j] = 1;
				if (this.events[j] < 255) this.events[j]++;
			}
			this.last[k * 2] = this.last[k * 2 + 1];
			this.last[k * 2 + 1] = a;
			this.perArmPicks[a]++;
			picks++;
			if (a === this.weakest[k]) hits++;
			if (outcome === FELL) fell++;
			this.lastOutcome[k] = outcome;
			this.lastProbe[k] = probe ? 1 : 0;
			if (this.tries[j] < 65535) this.tries[j]++;
		}

		this.updateClassMean();
		this.round++;
		this.picksTotal += picks;
		this.hitsTotal += hits;
		const pct = (num: number, den: number) => (den === 0 ? 0 : (100 * num) / den);
		this.current = {
			round: this.round,
			weakFoundPct: this.weakFoundPct(),
			hitWeakestPct: pct(hits, picks),
			hitWeakestCumPct: pct(this.hitsTotal, this.picksTotal),
			fellPct: pct(fell, picks)
		};
		if (this.history.length <= MAX_EVENTS) this.history.push(this.current);
	}

	/** Mean of the raw posterior means α/(α+β) over kids who touched the arm; 0.5 if nobody did. */
	private updateClassMean(): void {
		const A = ARM_COUNT;
		const sum = new Float64Array(A);
		const cnt = new Float64Array(A);
		for (let k = 0; k < this.n; k++) {
			for (let i = 0; i < A; i++) {
				const j = k * A + i;
				if (this.touched[j]) {
					sum[i] += this.alpha[j] / (this.alpha[j] + this.beta[j]);
					cnt[i]++;
				}
			}
		}
		for (let i = 0; i < A; i++) this.classMean[i] = cnt[i] === 0 ? DEFAULT_CLASS_MEAN : sum[i] / cnt[i];
	}

	/** Share of kids whose main trick (≥ 2 events, posterior mean with the prior) is their true weakest. */
	private weakFoundPct(): number {
		const A = ARM_COUNT;
		let found = 0;
		for (let k = 0; k < this.n; k++) {
			let best = -1;
			let bestM = 0;
			for (let i = 0; i < A; i++) {
				const j = k * A + i;
				if (this.events[j] < MAIN_TRICK_MIN_EVENTS) continue;
				const [a, b] = this.effective(j, i);
				const m = a / (a + b);
				if (Number.isNaN(m)) continue;
				if (best < 0 || m > bestM) {
					best = i;
					bestM = m;
				}
			}
			if (best === this.weakest[k]) found++;
		}
		return (100 * found) / Math.max(this.n, 1);
	}
}

export const ENGINE_VERSION = 'ts-port';

/** Same shape as the wasm-bindgen `init`, so the adapter can treat both builds alike. */
export default async function init(): Promise<void> {}
