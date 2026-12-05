/**
 * Simulator types. SimConfig, SimRound, SimSnapshot and the Simulator surface copy
 * `engine/pkg/hacek_engine.d.ts` (the wasm-bindgen output, authoritative), so the WASM build and the
 * TypeScript port are interchangeable. `ClassView` exists only in the TS port: the WASM snapshot is
 * aggregate-level and exposes no per-kid state.
 */

export type SimPolicy = 'thompson' | 'random' | 'rule';
export type SimArm = 'urgency' | 'reward' | 'authority' | 'lossFear' | 'friend' | 'crowd';

export interface SimConfig {
	/** Number of synthetic kids, 1..1 000 000 (integer). */
	kids: number;
	policy: SimPolicy;
	/** PRNG seed (integer ≥ 0). Default 42. */
	seed?: number;
	/** Lesson length in rounds (1 event per kid per round), integer 1..1000. Default 13. */
	eventsPerKid?: number;
	/** Blend the live class mean into the prior. Default true. */
	classPrior?: boolean;
}

export interface SimRound {
	round: number;
	weakFoundPct: number;
	hitWeakestPct: number;
	hitWeakestCumPct: number;
	fellPct: number;
}

export interface SimSnapshot {
	/** Rounds played so far (0 = nothing played). */
	round: number;
	kids: number;
	policy: SimPolicy;
	/** round >= eventsPerKid; further step() calls are no-ops. */
	done: boolean;
	eventsPerKid: number;
	/** 0–100: kids whose mainTrick (argmax posterior mean among arms with ≥ 2 events) is their true weakest trick. */
	weakFoundPct: number;
	/** 0–100: picks in the latest round that hit the kid's true weakest trick. */
	hitWeakestPct: number;
	/** 0–100: same, over all rounds so far. */
	hitWeakestCumPct: number;
	/** 0–100: events in the latest round that ended FELL. */
	fellPct: number;
	/** Cumulative picks per arm, in armOrder. */
	perArmPicks: number[];
	armOrder: SimArm[];
	/** One entry per round, starting with round 0. */
	history: SimRound[];
}

export interface SimulatorInstance {
	/** Play `n` rounds (one event per kid each) and return the snapshot. */
	step(n: number): SimSnapshot;
	snapshot(): SimSnapshot;
	/** Regenerate the same class (same seed) and start from round 0. */
	reset(): void;
	/** Releases WASM memory; a no-op in TS. */
	free(): void;
}

/** wasm-bindgen exposes a `static new(cfg)` factory, not a JS constructor. */
export interface SimulatorClass {
	'new'(cfg: SimConfig): SimulatorInstance;
}

export type EngineBackend = 'wasm' | 'ts';

/** Per-kid state of a TS simulation (flat typed arrays, kid-major: index = kid · 6 + arm). */
export interface ClassView {
	kids: number;
	round: number;
	/** Effective Beta parameters the policy samples from (own evidence + class prior). */
	alpha: Float64Array;
	beta: Float64Array;
	/** Hidden truth, never seen by the policy: P(fall) per kid × arm. */
	truth: Float32Array;
	/** Each kid's true weakest arm. */
	weakest: Uint8Array;
	/** The reveal's main trick per kid, −1 = none yet. */
	estimate: Int8Array;
	/** Arm picked in the latest round, −1 before the first one. */
	lastPick: Int8Array;
	/** Index into OUTCOMES for the latest round, −1 before the first one. */
	lastOutcome: Int8Array;
	/** 1 if the latest event was a probe (weight 1), 0 for a quiz round. */
	lastProbe: Uint8Array;
	/** Picks so far per kid × arm, timeouts included. */
	tries: Uint16Array;
}
