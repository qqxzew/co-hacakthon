//! WASM bindings for the `/jak-to-funguje` live simulation.
//!
//! ```ts
//! import init, { Simulator } from '$engine';
//! await init();
//! const sim = Simulator.new({ kids: 10000, policy: 'thompson', seed: 42 });
//! const snap = sim.step(1);   // SimSnapshot
//! ```

use crate::sim::{RoundStats, SimConfig, Simulation, DEFAULT_EVENTS};
use crate::{Policy, ARM_COUNT, ARM_NAMES, PRIOR_STRENGTH};
use serde::{Deserialize, Serialize};
use wasm_bindgen::prelude::*;
use wasm_bindgen::JsCast;

#[wasm_bindgen(typescript_custom_section)]
const TS_TYPES: &'static str = r#"
export type SimPolicy = 'thompson' | 'random' | 'rule';
export type SimArm = 'urgency' | 'reward' | 'authority' | 'lossFear' | 'friend' | 'crowd';

export interface SimConfig {
  /** Number of synthetic kids, 1..1 000 000 (integer). Above ~100 000 run it in a Web Worker. */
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
  /** 0–100, same definitions as in SimSnapshot. */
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
  /** 0–100: kids whose mainTrick (argmax posterior mean over all arms, named only if it has ≥ 2 events) is their true weakest trick. */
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
  /** One entry per round, starting with round 0. At most eventsPerKid + 1 entries. */
  history: SimRound[];
}
"#;

#[wasm_bindgen]
extern "C" {
    #[wasm_bindgen(typescript_type = "SimConfig")]
    pub type JsSimConfig;
    #[wasm_bindgen(typescript_type = "SimSnapshot")]
    pub type JsSimSnapshot;
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct CfgIn {
    kids: f64,
    policy: String,
    seed: Option<f64>,
    events_per_kid: Option<f64>,
    class_prior: Option<bool>,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct RoundOut {
    round: u32,
    weak_found_pct: f64,
    hit_weakest_pct: f64,
    hit_weakest_cum_pct: f64,
    fell_pct: f64,
}

impl From<&RoundStats> for RoundOut {
    fn from(r: &RoundStats) -> Self {
        RoundOut {
            round: r.round,
            weak_found_pct: r.weak_found_pct,
            hit_weakest_pct: r.hit_weakest_pct,
            hit_weakest_cum_pct: r.hit_weakest_cum_pct,
            fell_pct: r.fell_pct,
        }
    }
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct SnapshotOut {
    round: u32,
    kids: u32,
    policy: &'static str,
    done: bool,
    events_per_kid: u32,
    weak_found_pct: f64,
    hit_weakest_pct: f64,
    hit_weakest_cum_pct: f64,
    fell_pct: f64,
    per_arm_picks: [f64; ARM_COUNT],
    arm_order: [&'static str; ARM_COUNT],
    history: Vec<RoundOut>,
}

fn whole(x: f64, name: &str) -> Result<u64, JsError> {
    if x.is_finite() && x >= 0.0 && x.fract() == 0.0 && x <= 9_007_199_254_740_991.0 {
        Ok(x as u64)
    } else {
        Err(JsError::new(&format!("SimConfig.{name} must be a non-negative integer")))
    }
}

/// Live simulation of a synthetic class (same engine code as the server).
#[wasm_bindgen]
pub struct Simulator {
    sim: Simulation,
}

#[wasm_bindgen]
impl Simulator {
    /// `Simulator.new(cfg)`. Throws on an invalid config.
    #[allow(clippy::new_ret_no_self)]
    pub fn new(cfg: JsSimConfig) -> Result<Simulator, JsError> {
        let raw: CfgIn = serde_wasm_bindgen::from_value(cfg.into())
            .map_err(|e| JsError::new(&format!("invalid SimConfig: {e}")))?;
        let policy = Policy::from_name(&raw.policy)
            .ok_or_else(|| JsError::new("SimConfig.policy must be 'thompson' | 'random' | 'rule'"))?;
        let kids = whole(raw.kids, "kids")?;
        let seed = raw.seed.map(|s| whole(s, "seed")).transpose()?.unwrap_or(42);
        let events = raw.events_per_kid.map(|e| whole(e, "eventsPerKid")).transpose()?.unwrap_or(DEFAULT_EVENTS as u64);
        let cfg = SimConfig {
            kids: u32::try_from(kids).unwrap_or(u32::MAX),
            policy,
            seed,
            events_per_kid: u32::try_from(events).unwrap_or(u32::MAX),
            class_prior: raw.class_prior.unwrap_or(true),
            prior_strength: PRIOR_STRENGTH,
            pooled_class_mean: false,
        };
        cfg.validate().map_err(|e| JsError::new(&format!("SimConfig.{e}")))?;
        Ok(Simulator { sim: Simulation::new(cfg) })
    }

    /// Play `n` rounds (one event per kid each) and return the snapshot.
    pub fn step(&mut self, n: u32) -> Result<JsSimSnapshot, JsError> {
        self.sim.step(n);
        self.snapshot()
    }

    /// Current snapshot without stepping.
    pub fn snapshot(&self) -> Result<JsSimSnapshot, JsError> {
        let c = self.sim.current();
        let cfg = self.sim.config();
        let picks = self.sim.per_arm_picks();
        let out = SnapshotOut {
            round: c.round,
            kids: cfg.kids,
            policy: cfg.policy.name(),
            done: self.sim.done(),
            events_per_kid: cfg.events_per_kid,
            weak_found_pct: c.weak_found_pct,
            hit_weakest_pct: c.hit_weakest_pct,
            hit_weakest_cum_pct: c.hit_weakest_cum_pct,
            fell_pct: c.fell_pct,
            per_arm_picks: core::array::from_fn(|i| picks[i] as f64),
            arm_order: ARM_NAMES,
            history: self.sim.history().iter().map(RoundOut::from).collect(),
        };
        let v = serde_wasm_bindgen::to_value(&out).map_err(|e| JsError::new(&e.to_string()))?;
        Ok(v.unchecked_into())
    }

    /// Regenerate the same class (same seed) and start from round 0.
    pub fn reset(&mut self) {
        self.sim.reset();
    }
}

/// C-ABI / engine version, for display and sanity checks.
#[wasm_bindgen(js_name = engineVersion)]
pub fn engine_version() -> String {
    env!("CARGO_PKG_VERSION").to_string()
}
