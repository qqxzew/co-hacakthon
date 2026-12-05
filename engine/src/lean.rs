//! LEAN: a per-kid probit model on top of frozen population priors.
//!
//! P(fall | kid, arm) = Φ(offset + μ_kid[arm]), where `offset` comes from the population prior
//! (`LeanPrior`: per-arm baseline, content-level effect, world-pick affinity) and only the kid's own
//! deviation μ (Gaussian, mean `mu`, variance `var`) is learned during the lesson, by an exact
//! closed-form ADF step per outcome (assumed-density filtering for a probit likelihood).
//!
//! The prior is learned offline from anonymous class aggregates of past lessons and stays frozen for
//! a lesson. Picking is the rule: warm-up (first untouched allowed arm), then the allowed arm with the
//! highest predicted P(fall). No randomness. Inputs stay discrete outcomes plus content metadata
//! (level of the scenario played, the worlds the kid picked); never timing or coordinates.
//!
//! Simulator (docs/decisions.md 2026-12-05): with a good prior this beats the Beta rule (64.1 vs 60.1
//! lesson score); without one it is worse (57.8). The API therefore runs it only once enough past
//! lessons exist (`Engine:LeanMinLessons`) and plays the Beta rule until then.

use crate::{allowed, Outcome, ARM_COUNT};

/// Worlds in contract order: gaming, marketplace, social, family, easyMoney, sms.
pub const WORLD_COUNT: usize = 6;
/// Content levels 1 (obvious) … 3 (subtle).
pub const LEVEL_COUNT: usize = 3;
/// Flat prior layout: theta[6], level[3], world_arm[6·6] (world-major).
pub const LEAN_PRIOR_LEN: usize = ARM_COUNT + LEVEL_COUNT + WORLD_COUNT * ARM_COUNT;
/// Prior variance of a kid's deviation μ per arm.
pub const LEAN_KID_VAR: f64 = 0.6;
/// Floor for a variance after an update (keeps the model able to move).
pub const LEAN_MIN_VAR: f64 = 1e-3;
/// Predictive variance added for the frozen population part.
pub const LEAN_SHARED_VAR: f64 = 0.05;
/// The level picker aims at this P(fall): likely enough to land, uncertain enough to teach the model.
pub const LEAN_TARGET_FALL: f64 = 0.6;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct LeanPrior {
    pub theta: [f64; ARM_COUNT],
    pub level: [f64; LEVEL_COUNT],
    pub world_arm: [[f64; ARM_COUNT]; WORLD_COUNT],
}

impl LeanPrior {
    pub fn neutral() -> Self {
        LeanPrior {
            theta: [0.0; ARM_COUNT],
            level: [0.0; LEVEL_COUNT],
            world_arm: [[0.0; ARM_COUNT]; WORLD_COUNT],
        }
    }

    pub fn from_flat(f: &[f64; LEAN_PRIOR_LEN]) -> Self {
        let mut p = Self::neutral();
        p.theta.copy_from_slice(&f[..ARM_COUNT]);
        p.level
            .copy_from_slice(&f[ARM_COUNT..ARM_COUNT + LEVEL_COUNT]);
        for (w, row) in p.world_arm.iter_mut().enumerate() {
            let s = ARM_COUNT + LEVEL_COUNT + w * ARM_COUNT;
            row.copy_from_slice(&f[s..s + ARM_COUNT]);
        }
        p
    }

    pub fn to_flat(&self) -> [f64; LEAN_PRIOR_LEN] {
        let mut f = [0.0; LEAN_PRIOR_LEN];
        f[..ARM_COUNT].copy_from_slice(&self.theta);
        f[ARM_COUNT..ARM_COUNT + LEVEL_COUNT].copy_from_slice(&self.level);
        for (w, row) in self.world_arm.iter().enumerate() {
            let s = ARM_COUNT + LEVEL_COUNT + w * ARM_COUNT;
            f[s..s + ARM_COUNT].copy_from_slice(row);
        }
        f
    }

    pub fn is_finite(&self) -> bool {
        self.to_flat().iter().all(|x| x.is_finite())
    }
}

/// One kid's learned deviation per arm.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct LeanKid {
    pub mu: [f64; ARM_COUNT],
    pub var: [f64; ARM_COUNT],
}

impl Default for LeanKid {
    fn default() -> Self {
        LeanKid {
            mu: [0.0; ARM_COUNT],
            var: [LEAN_KID_VAR; ARM_COUNT],
        }
    }
}

impl LeanKid {
    pub fn is_valid(&self) -> bool {
        self.mu.iter().all(|m| m.is_finite()) && self.var.iter().all(|v| *v > 0.0 && v.is_finite())
    }
}

// ---------------------------------------------------------------- normal distribution

/// Complementary error function, fractional error < 1.2e-7 everywhere (Numerical Recipes `erfcc`),
/// so the tails stay accurate for the ADF ratio φ/Φ.
pub fn erfc(x: f64) -> f64 {
    let z = x.abs();
    let t = 1.0 / (1.0 + 0.5 * z);
    let r = t
        * (-z * z - 1.265_512_23
            + t * (1.000_023_68
                + t * (0.374_091_96
                    + t * (0.096_784_18
                        + t * (-0.186_288_06
                            + t * (0.278_868_07
                                + t * (-1.135_203_98
                                    + t * (1.488_515_87
                                        + t * (-0.822_152_23 + t * 0.170_872_77)))))))))
            .exp();
    if x >= 0.0 {
        r
    } else {
        2.0 - r
    }
}

#[inline]
pub fn norm_cdf(x: f64) -> f64 {
    0.5 * erfc(-x / core::f64::consts::SQRT_2)
}

#[inline]
pub fn norm_pdf(x: f64) -> f64 {
    (-0.5 * x * x).exp() / (2.0 * core::f64::consts::PI).sqrt()
}

// ---------------------------------------------------------------- model

/// Bitmask of picked worlds (bit w = world w); bits ≥ WORLD_COUNT are invalid.
pub const WORLD_MASK_ALL: u32 = (1 << WORLD_COUNT) - 1;

/// Population part of the linear predictor for `arm`: baseline + level effect (level 1..=3; 0 = none)
/// + the mean affinity over the picked worlds (none picked = no world effect).
pub fn offset(prior: &LeanPrior, arm: usize, level: u8, worlds: u32) -> f64 {
    let mut o = prior.theta[arm];
    if (1..=LEVEL_COUNT as u8).contains(&level) {
        o += prior.level[level as usize - 1];
    }
    let picked = worlds & WORLD_MASK_ALL;
    let n = picked.count_ones();
    if n > 0 {
        let s: f64 = prior
            .world_arm
            .iter()
            .enumerate()
            .filter(|(w, _)| picked & (1 << w) != 0)
            .map(|(_, row)| row[arm])
            .sum();
        o += s / n as f64;
    }
    o
}

/// One ADF step for a probit observation y = ±1 with weight ω (tempered likelihood) on μ[arm].
fn adf_step(mu: &mut f64, var: &mut f64, offset: f64, y: f64, omega: f64) {
    let s2 = 1.0 + *var;
    let sd = s2.sqrt();
    let t = y * (offset + *mu) / sd;
    let v = norm_pdf(t) / norm_cdf(t).max(1e-300);
    let w = v * (v + t);
    let vv = *var;
    *mu += omega * y * vv / sd * v;
    *var = (vv * (1.0 - omega * vv / s2 * w)).max(LEAN_MIN_VAR);
}

/// Bayesian update of the kid's deviation on `arm` with outcome value s (FELL 1, PARTIAL 0.5,
/// RESISTED/VERIFIED 0) and weight w: a "fell" step with ω = w·s and a "resisted" step with
/// ω = w·(1−s). TIMEOUT or an invalid weight → no update (returns false).
pub fn update(
    kid: &mut LeanKid,
    prior: &LeanPrior,
    arm: usize,
    level: u8,
    worlds: u32,
    outcome: Outcome,
    weight: f64,
) -> bool {
    let Some(s) = outcome.value() else {
        return false;
    };
    if !(weight >= 0.0 && weight.is_finite()) {
        return false;
    }
    let off = offset(prior, arm, level, worlds);
    if s > 0.0 {
        adf_step(&mut kid.mu[arm], &mut kid.var[arm], off, 1.0, weight * s);
    }
    if s < 1.0 {
        adf_step(
            &mut kid.mu[arm],
            &mut kid.var[arm],
            off,
            -1.0,
            weight * (1.0 - s),
        );
    }
    true
}

/// Predicted P(fall) for `arm` at content `level` (0 = none/medium).
pub fn mean(prior: &LeanPrior, kid: &LeanKid, arm: usize, level: u8, worlds: u32) -> f64 {
    let m = offset(prior, arm, level, worlds) + kid.mu[arm];
    let v = kid.var[arm] + LEAN_SHARED_VAR;
    norm_cdf(m / (1.0 + v).sqrt())
}

/// Predicted P(fall) per arm with no level effect (used for picking, the reveal and the level).
pub fn means(prior: &LeanPrior, kid: &LeanKid, worlds: u32) -> [f64; ARM_COUNT] {
    core::array::from_fn(|a| mean(prior, kid, a, 0, worlds))
}

/// The rule on LEAN means: warm-up (first untouched allowed arm in arm order), else the allowed arm
/// with the highest predicted P(fall); ties and NaN → the earliest arm. Never the same arm 3× in a row.
pub fn pick(
    prior: &LeanPrior,
    kid: &LeanKid,
    worlds: u32,
    touched: &[bool; ARM_COUNT],
    last_picks: &[usize],
) -> usize {
    let ok = allowed(last_picks);
    if let Some(a) = (0..ARM_COUNT).find(|&a| !touched[a] && ok[a]) {
        return a;
    }
    let m = means(prior, kid, worlds);
    let mut best = usize::MAX;
    let mut best_v = f64::NEG_INFINITY;
    for a in 0..ARM_COUNT {
        if !ok[a] {
            continue;
        }
        let v = if m[a].is_nan() {
            f64::NEG_INFINITY
        } else {
            m[a]
        };
        if best == usize::MAX || v > best_v {
            best = a;
            best_v = v;
        }
    }
    best
}

/// Content level (1..=3) for the next round on `arm`: the one whose predicted P(fall) is closest to
/// `LEAN_TARGET_FALL`; ties → 2, then the lower level.
pub fn level_for(prior: &LeanPrior, kid: &LeanKid, arm: usize, worlds: u32) -> u8 {
    let mut best = 2u8;
    let mut best_d = f64::INFINITY;
    for l in [2u8, 1, 3] {
        let d = (mean(prior, kid, arm, l, worlds) - LEAN_TARGET_FALL).abs();
        if d < best_d {
            best = l;
            best_d = d;
        }
    }
    best
}

#[cfg(test)]
mod tests {
    use super::*;

    fn prior() -> LeanPrior {
        let mut p = LeanPrior::neutral();
        p.theta = [-0.5; ARM_COUNT];
        p.level = [-0.6, 0.0, 0.5];
        p.world_arm[0][1] = 0.4; // gaming → reward
        p
    }

    #[test]
    fn cdf_is_accurate() {
        assert!((norm_cdf(0.0) - 0.5).abs() < 1e-7);
        assert!((norm_cdf(1.96) - 0.975_002_1).abs() < 1e-6);
        assert!((norm_cdf(-5.0) / 2.866_515_7e-7 - 1.0).abs() < 1e-4);
    }

    #[test]
    fn flat_round_trip() {
        let p = prior();
        assert_eq!(LeanPrior::from_flat(&p.to_flat()), p);
    }

    #[test]
    fn fell_raises_and_resisted_lowers() {
        let p = prior();
        let mut k = LeanKid::default();
        let before = mean(&p, &k, 2, 0, 0);
        assert!(update(&mut k, &p, 2, 0, 0, Outcome::Fell, 1.0));
        let up = mean(&p, &k, 2, 0, 0);
        assert!(up > before);
        assert!(k.var[2] < LEAN_KID_VAR);
        assert!(update(&mut k, &p, 2, 0, 0, Outcome::Resisted, 1.0));
        assert!(mean(&p, &k, 2, 0, 0) < up);
        // other arms untouched
        assert_eq!(k.mu[0], 0.0);
        assert_eq!(k.var[0], LEAN_KID_VAR);
    }

    #[test]
    fn timeout_and_bad_weight_do_nothing() {
        let p = prior();
        let mut k = LeanKid::default();
        assert!(!update(&mut k, &p, 0, 0, 0, Outcome::Timeout, 1.0));
        assert!(!update(&mut k, &p, 0, 0, 0, Outcome::Fell, f64::NAN));
        assert!(!update(&mut k, &p, 0, 0, 0, Outcome::Fell, -1.0));
        assert_eq!(k, LeanKid::default());
    }

    #[test]
    fn falling_on_a_subtle_round_is_weaker_evidence_than_on_an_obvious_one() {
        let p = prior();
        let mut subtle = LeanKid::default();
        let mut obvious = LeanKid::default();
        update(&mut subtle, &p, 0, 3, 0, Outcome::Fell, 1.0);
        update(&mut obvious, &p, 0, 1, 0, Outcome::Fell, 1.0);
        assert!(obvious.mu[0] > subtle.mu[0]);
    }

    #[test]
    fn worlds_shift_the_prior() {
        let p = prior();
        let k = LeanKid::default();
        assert!(mean(&p, &k, 1, 0, 0b1) > mean(&p, &k, 1, 0, 0));
        // two worlds average the affinity
        let both = offset(&p, 1, 0, 0b11);
        assert!((both - (-0.5 + 0.2)).abs() < 1e-12);
        // bits beyond the world count are ignored
        assert_eq!(offset(&p, 1, 0, 0b1 | (1 << 9)), offset(&p, 1, 0, 0b1));
    }

    #[test]
    fn pick_warms_up_then_takes_the_best_allowed() {
        let p = prior();
        let mut k = LeanKid::default();
        let mut touched = [false; ARM_COUNT];
        assert_eq!(pick(&p, &k, 0, &touched, &[]), 0);
        touched = [true; ARM_COUNT];
        k.mu[4] = 1.0;
        assert_eq!(pick(&p, &k, 0, &touched, &[]), 4);
        // never three in a row
        assert_ne!(pick(&p, &k, 0, &touched, &[4, 4]), 4);
        // world affinity can decide
        let k0 = LeanKid::default();
        assert_eq!(pick(&p, &k0, 0b1, &touched, &[]), 1);
    }

    #[test]
    fn level_targets_the_fall_probability() {
        let p = prior();
        let mut k = LeanKid::default();
        // weak arm (high P) → obvious content; strong arm (low P) → subtle content
        k.mu[0] = 1.5;
        k.mu[1] = -1.5;
        assert_eq!(level_for(&p, &k, 0, 0), 1);
        assert_eq!(level_for(&p, &k, 1, 0), 3);
    }
}
