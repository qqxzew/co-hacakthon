//! Synthetic-class simulator shared by the WASM `Simulator` and the `sim` binary.
//!
//! Each synthetic kid has a hidden true P(fall) per arm with one clearly weakest
//! arm. One round = one event (probe or quiz) per kid, arm chosen by the policy,
//! outcome drawn from the hidden P. The engine code used here is the same code the
//! API runs (`choose`, `ArmState::update`, `class_mean`).
//!
//! Model constants (documented in engine/README.md § Simulator):
//! - weakest arm ~ `WEAKEST_DIST` (class-level skew, so the class prior helps);
//! - P(fall) on the weakest arm ~ U(0.55, 0.85), other arms ~ U(0.05, 0.40);
//! - per event: probe with prob 0.35 (weight 1.0), else quiz (weight 0.5);
//! - timeout with prob 0.05 (no update); otherwise FELL with P(fall), else
//!   PARTIAL with prob 0.10, else RESISTED.

use crate::{
    choose, class_mean, main_arm, Arm, Outcome, PlayerArms, Policy, Prior, Rng, ARM_COUNT, DEFAULT_CLASS_MEAN,
    PRIOR_STRENGTH, START_ALPHA, START_BETA,
};

/// Share of kids whose true weakest arm is each arm (sums to 1).
pub const WEAKEST_DIST: [f64; ARM_COUNT] = [0.22, 0.24, 0.10, 0.14, 0.20, 0.10];
pub const WEAK_P_RANGE: (f64, f64) = (0.55, 0.85);
pub const OTHER_P_RANGE: (f64, f64) = (0.05, 0.40);
pub const PROBE_SHARE: f64 = 0.35;
pub const TIMEOUT_SHARE: f64 = 0.05;
pub const PARTIAL_SHARE: f64 = 0.10;

/// Upper bound on synthetic kids (~180 B per kid: 1M ≈ 180 MB of WASM memory, which never shrinks).
pub const MAX_KIDS: u32 = 1_000_000;
pub const MAX_EVENTS: u32 = 1000;
pub const DEFAULT_EVENTS: u32 = 13;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct SimConfig {
    pub kids: u32,
    pub policy: Policy,
    pub seed: u64,
    /// Lesson length: rounds after which `step` stops (1..=MAX_EVENTS).
    pub events_per_kid: u32,
    /// Blend the live class mean into the prior (α0 = 1 + S·m).
    pub class_prior: bool,
    /// S in α0 = 1 + S·m. Default `PRIOR_STRENGTH`; the CLI can tune it.
    pub prior_strength: f64,
    /// Experiment only (`sim --pooled`): class mean m = pooled evidence Σw·s / Σw instead of the
    /// engine's mean of per-player posterior means. Not what the API runs.
    pub pooled_class_mean: bool,
}

impl Default for SimConfig {
    fn default() -> Self {
        SimConfig {
            kids: 1000,
            policy: Policy::Thompson,
            seed: 42,
            events_per_kid: DEFAULT_EVENTS,
            class_prior: true,
            prior_strength: PRIOR_STRENGTH,
            pooled_class_mean: false,
        }
    }
}

impl SimConfig {
    /// Reject out-of-range values (used by the WASM `Simulator.new` and the CLI).
    pub fn validate(&self) -> Result<(), String> {
        if !(1..=MAX_KIDS).contains(&self.kids) {
            return Err(format!("kids must be 1..{MAX_KIDS}"));
        }
        if !(1..=MAX_EVENTS).contains(&self.events_per_kid) {
            return Err(format!("eventsPerKid must be 1..{MAX_EVENTS}"));
        }
        if !(self.prior_strength >= 0.0 && self.prior_strength.is_finite()) {
            return Err("prior strength must be finite and ≥ 0".into());
        }
        Ok(())
    }

    /// Clamp out-of-range values instead of rejecting them. `Simulation::new` applies this
    /// defensively; callers that should fail loudly call `validate` first.
    pub fn sanitized(mut self) -> Self {
        self.kids = self.kids.clamp(1, MAX_KIDS);
        self.events_per_kid = self.events_per_kid.clamp(1, MAX_EVENTS);
        if !(self.prior_strength >= 0.0 && self.prior_strength.is_finite()) {
            self.prior_strength = PRIOR_STRENGTH;
        }
        self
    }
}

/// Metrics after one round. Percentages are 0–100.
#[derive(Clone, Copy, Debug, PartialEq, Default)]
pub struct RoundStats {
    /// Rounds played so far (0 = before any event).
    pub round: u32,
    /// Share of kids whose `mainTrick` (see `crate::main_arm`) is their true weakest arm.
    pub weak_found_pct: f64,
    /// Share of this round's picks that hit the kid's true weakest arm.
    pub hit_weakest_pct: f64,
    /// Same, over all rounds so far.
    pub hit_weakest_cum_pct: f64,
    /// Share of this round's events that ended FELL.
    pub fell_pct: f64,
}

pub struct Simulation {
    cfg: SimConfig,
    rng: Rng,
    arms: Vec<PlayerArms>,
    true_p: Vec<[f32; ARM_COUNT]>,
    weakest: Vec<u8>,
    /// Non-timeout events per kid and arm, saturating at 255 (only ≥ `MAIN_TRICK_MIN_EVENTS` matters).
    events: Vec<[u8; ARM_COUNT]>,
    /// Last two picks per kid, oldest first; 255 = none.
    last: Vec<[u8; 2]>,
    /// Class mean m, recomputed after every round (frozen during a round).
    class_mean: [f64; ARM_COUNT],
    round: u32,
    per_arm_picks: [u64; ARM_COUNT],
    picks_total: u64,
    hits_total: u64,
    current: RoundStats,
    history: Vec<RoundStats>,
}

/// Pooled class mean Σ(α−1) / Σ((α−1)+(β−1)) per arm (= Σw·s / Σw); `DEFAULT_CLASS_MEAN` without evidence.
/// Simulator experiment only (`SimConfig::pooled_class_mean`).
pub fn class_mean_pooled(players: &[PlayerArms]) -> [f64; ARM_COUNT] {
    let mut ws = [0.0f64; ARM_COUNT];
    let mut w = [0.0f64; ARM_COUNT];
    for p in players {
        for (i, a) in p.arms.iter().enumerate() {
            ws[i] += a.alpha - START_ALPHA;
            w[i] += (a.alpha - START_ALPHA) + (a.beta - START_BETA);
        }
    }
    core::array::from_fn(|i| if w[i] > 0.0 { ws[i] / w[i] } else { DEFAULT_CLASS_MEAN })
}

#[inline]
fn uniform(rng: &mut Rng, (lo, hi): (f64, f64)) -> f64 {
    lo + (hi - lo) * rng.next_f64()
}

impl Simulation {
    pub fn new(cfg: SimConfig) -> Self {
        let cfg = cfg.sanitized();
        let mut sim = Simulation {
            cfg,
            rng: Rng::seed_from_u64(cfg.seed),
            arms: Vec::new(),
            true_p: Vec::new(),
            weakest: Vec::new(),
            events: Vec::new(),
            last: Vec::new(),
            class_mean: [DEFAULT_CLASS_MEAN; ARM_COUNT],
            round: 0,
            per_arm_picks: [0; ARM_COUNT],
            picks_total: 0,
            hits_total: 0,
            current: RoundStats::default(),
            history: Vec::new(),
        };
        sim.reset();
        sim
    }

    /// Regenerate the class from the same seed and start over.
    pub fn reset(&mut self) {
        let n = self.cfg.kids as usize;
        self.rng = Rng::seed_from_u64(self.cfg.seed);
        self.arms = vec![PlayerArms::new(); n];
        self.last = vec![[u8::MAX; 2]; n];
        self.events = vec![[0; ARM_COUNT]; n];
        self.true_p = Vec::with_capacity(n);
        self.weakest = Vec::with_capacity(n);
        for _ in 0..n {
            let u = self.rng.next_f64();
            let mut acc = 0.0;
            let mut w = ARM_COUNT - 1;
            for (i, p) in WEAKEST_DIST.iter().enumerate() {
                acc += p;
                if u < acc {
                    w = i;
                    break;
                }
            }
            let mut p = [0f32; ARM_COUNT];
            for (i, slot) in p.iter_mut().enumerate() {
                let r = if i == w { WEAK_P_RANGE } else { OTHER_P_RANGE };
                *slot = uniform(&mut self.rng, r) as f32;
            }
            self.true_p.push(p);
            self.weakest.push(w as u8);
        }
        self.class_mean = [DEFAULT_CLASS_MEAN; ARM_COUNT];
        self.round = 0;
        self.per_arm_picks = [0; ARM_COUNT];
        self.picks_total = 0;
        self.hits_total = 0;
        self.current = RoundStats { round: 0, weak_found_pct: self.weak_found_pct(), ..Default::default() };
        self.history = vec![self.current];
    }

    pub fn config(&self) -> &SimConfig {
        &self.cfg
    }

    pub fn round(&self) -> u32 {
        self.round
    }

    pub fn done(&self) -> bool {
        self.round >= self.cfg.events_per_kid
    }

    pub fn current(&self) -> RoundStats {
        self.current
    }

    pub fn history(&self) -> &[RoundStats] {
        &self.history
    }

    pub fn per_arm_picks(&self) -> [u64; ARM_COUNT] {
        self.per_arm_picks
    }

    fn prior(&self) -> Option<Prior> {
        self.cfg.class_prior.then_some(Prior { class_mean: self.class_mean, strength: self.cfg.prior_strength })
    }

    /// Play `n` rounds (stops at `events_per_kid`). Returns the latest stats.
    pub fn step(&mut self, n: u32) -> RoundStats {
        for _ in 0..n {
            if self.done() {
                break;
            }
            self.step_one();
        }
        self.current
    }

    fn step_one(&mut self) {
        // The prior is frozen at round start, so the kid order does not matter.
        let prior = self.prior();
        let prior = prior.as_ref();
        let policy = self.cfg.policy;
        let mut hits = 0u64;
        let mut fell = 0u64;
        let mut picks = 0u64;
        let mut last_buf = [0usize; 2];

        for k in 0..self.arms.len() {
            let l = self.last[k];
            let mut len = 0;
            for &x in &l {
                if x != u8::MAX {
                    last_buf[len] = x as usize;
                    len += 1;
                }
            }
            let a = choose(policy, &self.arms[k], prior, &last_buf[..len], &mut self.rng);

            let p = self.true_p[k][a] as f64;
            let outcome = if self.rng.next_f64() < TIMEOUT_SHARE {
                Outcome::Timeout
            } else if self.rng.next_f64() < p {
                Outcome::Fell
            } else if self.rng.next_f64() < PARTIAL_SHARE {
                Outcome::Partial
            } else {
                Outcome::Resisted
            };
            let weight = if self.rng.next_f64() < PROBE_SHARE { crate::WEIGHT_PROBE } else { crate::WEIGHT_QUIZ };
            let arm = Arm::ALL[a];
            if self.arms[k].update(arm, outcome, weight) {
                self.events[k][a] = self.events[k][a].saturating_add(1);
            }

            self.last[k] = [l[1], a as u8];
            self.per_arm_picks[a] += 1;
            picks += 1;
            if a == self.weakest[k] as usize {
                hits += 1;
            }
            if outcome == Outcome::Fell {
                fell += 1;
            }
        }

        self.class_mean =
            if self.cfg.pooled_class_mean { class_mean_pooled(&self.arms) } else { class_mean(&self.arms) };
        self.round += 1;
        self.picks_total += picks;
        self.hits_total += hits;
        let pct = |num: u64, den: u64| if den == 0 { 0.0 } else { 100.0 * num as f64 / den as f64 };
        self.current = RoundStats {
            round: self.round,
            weak_found_pct: self.weak_found_pct(),
            hit_weakest_pct: pct(hits, picks),
            hit_weakest_cum_pct: pct(self.hits_total, self.picks_total),
            fell_pct: pct(fell, picks),
        };
        if self.history.len() <= MAX_EVENTS as usize {
            self.history.push(self.current);
        }
    }

    /// Share of kids whose reveal would name their true weakest arm: `main_arm` (argmax of the
    /// posterior mean over all arms, named only if that arm has ≥ `MAIN_TRICK_MIN_EVENTS` events,
    /// the same rule as the reveal's `mainTrick`) equals the true weakest arm. An untested arm never
    /// counts, so the class prior alone cannot score; round 0 is 0 %.
    fn weak_found_pct(&self) -> f64 {
        let prior = self.prior();
        let prior = prior.as_ref();
        let mut found = 0u64;
        for (k, arms) in self.arms.iter().enumerate() {
            let means = arms.posterior_means(prior);
            let ev: [u32; ARM_COUNT] = core::array::from_fn(|i| self.events[k][i] as u32);
            if main_arm(&means, &ev) == Some(self.weakest[k] as usize) {
                found += 1;
            }
        }
        100.0 * found as f64 / self.arms.len().max(1) as f64
    }
}
