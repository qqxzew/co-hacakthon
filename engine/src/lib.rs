//! Hodina s háčkem: the per-player Thompson-sampling engine.
//!
//! One crate, two targets: the native library behind the .NET API (feature `ffi`,
//! P/Invoke) and the WASM simulator for the `/jak-to-funguje` page (feature `wasm`).
//! The offline simulator binary (`src/bin/sim.rs`) runs the same code.
//!
//! Input is discrete outcomes only (no timing, no coordinates). Spec: `api/CLAUDE.md`
//! § Engine; golden fixture: `contracts/fixtures/engine-golden.json`.

pub mod lean;
pub mod rng;
pub mod sim;

#[cfg(feature = "ffi")]
pub mod ffi;

#[cfg(feature = "wasm")]
pub mod wasm;

pub use rng::Rng;

// ---------------------------------------------------------------------------
// Constants (mirrored in api/src/Hacek.Engine; see engine/README.md § Constants)
// ---------------------------------------------------------------------------

/// Number of arms (scam triggers).
pub const ARM_COUNT: usize = 6;

/// Arm names in canonical order; matches `Trigger` in `contracts/realtime.ts`.
pub const ARM_NAMES: [&str; ARM_COUNT] =
    ["urgency", "reward", "authority", "lossFear", "friend", "crowd"];

/// Event weights.
pub const WEIGHT_PROBE: f64 = 1.0;
pub const WEIGHT_QUIZ: f64 = 0.5;

/// Every player starts every arm at Beta(1, 1) (stored state, see golden fixture).
pub const START_ALPHA: f64 = 1.0;
pub const START_BETA: f64 = 1.0;

/// Weight of the class-mean prior: α0 = 1 + S·m, β0 = 1 + S·(1−m) with S = 2.
pub const PRIOR_STRENGTH: f64 = 2.0;

/// Class mean m of an arm when no player has touched it yet.
pub const DEFAULT_CLASS_MEAN: f64 = 0.5;

/// Level thresholds on p̄, the mean posterior P(fall) across arms (with the class prior if given).
/// p̄ ≥ 0.6 → level 1 (falls a lot, easier content); p̄ < 0.4 → level 3 (resists, harder
/// content); otherwise level 2. A fresh player (p̄ = 0.5) is level 2.
pub const LEVEL1_AT_OR_ABOVE: f64 = 0.6;
pub const LEVEL3_BELOW: f64 = 0.4;

/// Tie-break weight of the class mean in the rule policy's score (rate + ε·m).
pub const RULE_TIE_EPS: f64 = 1e-9;

/// The same arm may be picked at most this many times in a row.
pub const MAX_SAME_IN_A_ROW: usize = 2;

/// `mainTrick` (reveal) needs at least this many non-timeout events on the arm
/// (`EngineConfig.MainTrickMinEvents` in `Hacek.Engine`).
pub const MAIN_TRICK_MIN_EVENTS: u32 = 2;

// ---------------------------------------------------------------------------
// Arms, outcomes, policies
// ---------------------------------------------------------------------------

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
#[repr(u8)]
pub enum Arm {
    Urgency = 0,
    Reward = 1,
    Authority = 2,
    LossFear = 3,
    Friend = 4,
    Crowd = 5,
}

impl Arm {
    pub const ALL: [Arm; ARM_COUNT] = [
        Arm::Urgency,
        Arm::Reward,
        Arm::Authority,
        Arm::LossFear,
        Arm::Friend,
        Arm::Crowd,
    ];

    #[inline]
    pub fn index(self) -> usize {
        self as usize
    }

    pub fn from_index(i: usize) -> Option<Arm> {
        Arm::ALL.get(i).copied()
    }

    pub fn name(self) -> &'static str {
        ARM_NAMES[self.index()]
    }

    pub fn from_name(s: &str) -> Option<Arm> {
        ARM_NAMES.iter().position(|n| *n == s).map(|i| Arm::ALL[i])
    }
}

/// Outcome of one probe or quiz round. C ABI codes are the discriminants.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum Outcome {
    Fell = 0,
    Partial = 1,
    Resisted = 2,
    Verified = 3,
    Timeout = 4,
}

impl Outcome {
    /// s value for the Beta update; `None` = no update (timeout).
    #[inline]
    pub fn value(self) -> Option<f64> {
        match self {
            Outcome::Fell => Some(1.0),
            Outcome::Partial => Some(0.5),
            Outcome::Resisted | Outcome::Verified => Some(0.0),
            Outcome::Timeout => None,
        }
    }

    pub fn from_code(c: i32) -> Option<Outcome> {
        match c {
            0 => Some(Outcome::Fell),
            1 => Some(Outcome::Partial),
            2 => Some(Outcome::Resisted),
            3 => Some(Outcome::Verified),
            4 => Some(Outcome::Timeout),
            _ => None,
        }
    }

    pub fn from_name(s: &str) -> Option<Outcome> {
        match s {
            "fell" => Some(Outcome::Fell),
            "partial" => Some(Outcome::Partial),
            "resisted" => Some(Outcome::Resisted),
            "verified" => Some(Outcome::Verified),
            "timeout" => Some(Outcome::Timeout),
            _ => None,
        }
    }
}

/// Probe (weight 1.0) or quiz round (weight 0.5).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum EventKind {
    Probe,
    Quiz,
}

impl EventKind {
    #[inline]
    pub fn weight(self) -> f64 {
        match self {
            EventKind::Probe => WEIGHT_PROBE,
            EventKind::Quiz => WEIGHT_QUIZ,
        }
    }
}

/// Which arm-selection policy runs. C ABI codes are the discriminants.
///
/// - `Thompson`: warm-up, then argmax of θ ~ Beta(α_eff, β_eff).
/// - `Random`: uniform over allowed arms (θ ~ U(0,1)); no warm-up. Baseline only.
/// - `Rule`: the human-readable tree (AI-Act fallback, deterministic, ignores randomness):
///   1. an untouched arm → test it (arm order);
///   2. else the arm with the highest observed fall rate so far,
///      (α−1) / ((α−1) + (β−1)) = Σw·s / Σw; exact ties → higher class mean → lower index (`rule_pick`);
///   3. never the same arm 3× in a row.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum Policy {
    Thompson = 0,
    Random = 1,
    Rule = 2,
}

impl Policy {
    pub const ALL: [Policy; 3] = [Policy::Thompson, Policy::Random, Policy::Rule];

    pub fn from_code(c: i32) -> Option<Policy> {
        match c {
            0 => Some(Policy::Thompson),
            1 => Some(Policy::Random),
            2 => Some(Policy::Rule),
            _ => None,
        }
    }

    pub fn from_name(s: &str) -> Option<Policy> {
        match s {
            "thompson" => Some(Policy::Thompson),
            "random" => Some(Policy::Random),
            "rule" => Some(Policy::Rule),
            _ => None,
        }
    }

    pub fn name(self) -> &'static str {
        match self {
            Policy::Thompson => "thompson",
            Policy::Random => "random",
            Policy::Rule => "rule",
        }
    }

    /// Whether the warm-up step (first untouched allowed arm) applies.
    #[inline]
    pub fn uses_warmup(self) -> bool {
        !matches!(self, Policy::Random)
    }
}

// ---------------------------------------------------------------------------
// Beta state and update
// ---------------------------------------------------------------------------

/// Beta(α, β) for one arm of one player. `touched` = at least one non-timeout update.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ArmState {
    pub alpha: f64,
    pub beta: f64,
    pub touched: bool,
}

impl Default for ArmState {
    fn default() -> Self {
        ArmState { alpha: START_ALPHA, beta: START_BETA, touched: false }
    }
}

impl ArmState {
    /// `α += w·s; β += w·(1−s)`; timeout → no update. Returns true if updated.
    /// A non-finite or negative weight is ignored (returns false).
    #[inline]
    pub fn update(&mut self, outcome: Outcome, weight: f64) -> bool {
        let Some(s) = outcome.value() else { return false };
        if !(weight >= 0.0 && weight.is_finite()) {
            return false;
        }
        self.alpha += weight * s;
        self.beta += weight * (1.0 - s);
        self.touched = true;
        true
    }

    /// Effective Beta parameters with the class prior:
    /// `(α + S·m, β + S·(1−m))`, i.e. prior Beta(1+S·m, 1+S·(1−m)) plus the
    /// player's own evidence (stored state minus the Beta(1,1) start).
    #[inline]
    pub fn effective(&self, prior: Option<(f64, f64)>) -> (f64, f64) {
        match prior {
            Some((m, strength)) => {
                let m = clamp01(m);
                (self.alpha + strength * m, self.beta + strength * (1.0 - m))
            }
            None => (self.alpha, self.beta),
        }
    }

    /// Posterior mean α_eff/(α_eff+β_eff); `DEFAULT_CLASS_MEAN` if that is not finite (corrupt state),
    /// like `ManagedEngine.PosteriorMean`.
    #[inline]
    pub fn mean(&self, prior: Option<(f64, f64)>) -> f64 {
        let (a, b) = self.effective(prior);
        let m = a / (a + b);
        if m.is_finite() {
            m
        } else {
            DEFAULT_CLASS_MEAN
        }
    }
}

#[inline]
fn clamp01(x: f64) -> f64 {
    if x.is_nan() {
        DEFAULT_CLASS_MEAN
    } else {
        x.clamp(0.0, 1.0)
    }
}

/// The class prior handed to sampling: per-arm class mean m and strength S.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Prior {
    pub class_mean: [f64; ARM_COUNT],
    pub strength: f64,
}

impl Prior {
    pub fn new(class_mean: [f64; ARM_COUNT]) -> Self {
        Prior { class_mean, strength: PRIOR_STRENGTH }
    }

    #[inline]
    fn for_arm(p: Option<&Prior>, i: usize) -> Option<(f64, f64)> {
        p.map(|p| (p.class_mean[i], p.strength))
    }
}

/// α0, β0 for a class mean m: `(1 + S·m, 1 + S·(1−m))`.
pub fn prior_params(m: f64) -> (f64, f64) {
    let m = clamp01(m);
    (START_ALPHA + PRIOR_STRENGTH * m, START_BETA + PRIOR_STRENGTH * (1.0 - m))
}

/// All six arms of one player.
#[derive(Clone, Copy, Debug, PartialEq, Default)]
pub struct PlayerArms {
    pub arms: [ArmState; ARM_COUNT],
}

impl PlayerArms {
    pub fn new() -> Self {
        Self::default()
    }

    #[inline]
    pub fn update(&mut self, arm: Arm, outcome: Outcome, weight: f64) -> bool {
        self.arms[arm.index()].update(outcome, weight)
    }

    pub fn touched(&self) -> [bool; ARM_COUNT] {
        core::array::from_fn(|i| self.arms[i].touched)
    }

    pub fn posterior_means(&self, prior: Option<&Prior>) -> [f64; ARM_COUNT] {
        core::array::from_fn(|i| self.arms[i].mean(Prior::for_arm(prior, i)))
    }

    /// Mean of the posterior means across all arms.
    pub fn mean_posterior(&self, prior: Option<&Prior>) -> f64 {
        self.posterior_means(prior).iter().sum::<f64>() / ARM_COUNT as f64
    }

    /// Level 1–3 (see `LEVEL1_AT_OR_ABOVE` / `LEVEL3_BELOW`).
    pub fn level(&self, prior: Option<&Prior>) -> u8 {
        level_from_mean(self.mean_posterior(prior))
    }
}

/// The kid's main trick (reveal `mainTrick`): the argmax of the posterior mean over **all** arms
/// (ties → lower index, NaN never wins), and only if that arm has `events[i] >= MAIN_TRICK_MIN_EVENTS`;
/// otherwise `None` (a better-supported but weaker arm is not named). Same rule as
/// `ManagedEngine.MainArm` in `Hacek.Engine` (the source of truth).
pub fn main_arm(means: &[f64; ARM_COUNT], events: &[u32; ARM_COUNT]) -> Option<usize> {
    let mut best = 0usize;
    let mut best_v = f64::NEG_INFINITY;
    for (i, &m) in means.iter().enumerate() {
        if m > best_v {
            best = i;
            best_v = m;
        }
    }
    (events[best] >= MAIN_TRICK_MIN_EVENTS).then_some(best)
}

pub fn level_from_mean(mean: f64) -> u8 {
    if mean >= LEVEL1_AT_OR_ABOVE {
        1
    } else if mean < LEVEL3_BELOW {
        3
    } else {
        2
    }
}

// ---------------------------------------------------------------------------
// Class mean (aggregate only, no per-child data leaves this function)
// ---------------------------------------------------------------------------

/// Class mean m per arm: the mean of the raw posterior means α/(α+β) over players who
/// touched that arm; `DEFAULT_CLASS_MEAN` when nobody did.
pub fn class_mean<'a, I>(players: I) -> [f64; ARM_COUNT]
where
    I: IntoIterator<Item = &'a PlayerArms>,
{
    let mut sum = [0.0f64; ARM_COUNT];
    let mut n = [0u64; ARM_COUNT];
    for p in players {
        for (i, a) in p.arms.iter().enumerate() {
            if a.touched {
                sum[i] += a.alpha / (a.alpha + a.beta);
                n[i] += 1;
            }
        }
    }
    core::array::from_fn(|i| if n[i] == 0 { DEFAULT_CLASS_MEAN } else { sum[i] / n[i] as f64 })
}

// ---------------------------------------------------------------------------
// Picking (pure, given θ) and sampling (separate)
// ---------------------------------------------------------------------------

/// Allowed arms: not the same arm `MAX_SAME_IN_A_ROW + 1` times in a row.
/// `last_picks` is ordered oldest → newest; only the tail matters.
pub fn allowed(last_picks: &[usize]) -> [bool; ARM_COUNT] {
    let mut ok = [true; ARM_COUNT];
    let n = last_picks.len();
    if n >= MAX_SAME_IN_A_ROW {
        let tail = &last_picks[n - MAX_SAME_IN_A_ROW..];
        let a = tail[0];
        if a < ARM_COUNT && tail.iter().all(|&x| x == a) {
            ok[a] = false;
        }
    }
    ok
}

/// The warm-up arm: first untouched allowed arm in arm order (if the policy uses warm-up).
#[inline]
pub fn warmup_arm(policy: Policy, touched: &[bool; ARM_COUNT], allowed: &[bool; ARM_COUNT]) -> Option<usize> {
    if !policy.uses_warmup() {
        return None;
    }
    (0..ARM_COUNT).find(|&i| !touched[i] && allowed[i])
}

/// Argmax of θ among allowed arms; ties and NaN resolve to the earliest arm.
#[inline]
pub fn argmax_allowed(theta: &[f64; ARM_COUNT], allowed: &[bool; ARM_COUNT]) -> usize {
    let mut best = usize::MAX;
    let mut best_v = f64::NEG_INFINITY;
    for i in 0..ARM_COUNT {
        if !allowed[i] {
            continue;
        }
        let v = if theta[i].is_nan() { f64::NEG_INFINITY } else { theta[i] };
        if best == usize::MAX || v > best_v {
            best = i;
            best_v = v;
        }
    }
    best
}

/// Pick the next arm given θ (already sampled). Pure and deterministic.
/// 1. warm-up: first untouched allowed arm (Thompson, Rule);
/// 2. else argmax θ over allowed arms.
pub fn pick(policy: Policy, touched: &[bool; ARM_COUNT], theta: &[f64; ARM_COUNT], last_picks: &[usize]) -> usize {
    let ok = allowed(last_picks);
    warmup_arm(policy, touched, &ok).unwrap_or_else(|| argmax_allowed(theta, &ok))
}

/// Sample θ for all arms once.
/// - Thompson: θ_i ~ Beta(α_eff, β_eff) (with the class prior if given);
/// - Random: θ_i ~ U(0, 1);
/// - Rule: θ_i = `rule_scores` (deterministic, the rng is not touched).
pub fn sample_theta(policy: Policy, arms: &PlayerArms, prior: Option<&Prior>, rng: &mut Rng) -> [f64; ARM_COUNT] {
    match policy {
        Policy::Thompson => core::array::from_fn(|i| {
            let (a, b) = arms.arms[i].effective(Prior::for_arm(prior, i));
            rng.beta(a, b)
        }),
        Policy::Random => core::array::from_fn(|_| rng.next_f64()),
        Policy::Rule => rule_scores(arms, prior),
    }
}

/// Observed weighted fall rate of one arm, Σw·s / Σw = (α−1)/((α−1)+(β−1)); 0 without evidence (or NaN).
/// Same as `RulePolicy.FallRate` in `Hacek.Engine`.
#[inline]
pub fn fall_rate(a: &ArmState) -> f64 {
    let ws = a.alpha - START_ALPHA;
    let w = ws + (a.beta - START_BETA);
    let rate = if w > 0.0 { ws / w } else { 0.0 };
    if rate.is_nan() {
        0.0
    } else {
        rate
    }
}

/// Rule policy score per arm for `sample_theta`/`hacek_sample`: `fall_rate + RULE_TIE_EPS · m`.
/// An approximation of the exact tree (an ε-sized class-mean difference can be lost to rounding);
/// the game uses `rule_pick` / `hacek_rule_pick`, which compares lexicographically.
pub fn rule_scores(arms: &PlayerArms, prior: Option<&Prior>) -> [f64; ARM_COUNT] {
    core::array::from_fn(|i| {
        let m = prior.map_or(DEFAULT_CLASS_MEAN, |p| clamp01(p.class_mean[i]));
        fall_rate(&arms.arms[i]) + RULE_TIE_EPS * m
    })
}

/// The rule policy, exactly as `RulePolicy.Pick` in `Hacek.Engine`:
/// 1. warm-up: first untouched allowed arm;
/// 2. else the allowed arm with the highest `fall_rate`; exact ties → higher class mean
///    (m = 0.5 without a prior) → lower index. Deterministic, no randomness.
pub fn rule_pick(arms: &PlayerArms, prior: Option<&Prior>, last_picks: &[usize]) -> usize {
    let ok = allowed(last_picks);
    if let Some(i) = warmup_arm(Policy::Rule, &arms.touched(), &ok) {
        return i;
    }
    let mut best = usize::MAX;
    let (mut best_rate, mut best_m) = (f64::NEG_INFINITY, f64::NEG_INFINITY);
    for i in 0..ARM_COUNT {
        if !ok[i] {
            continue;
        }
        let rate = fall_rate(&arms.arms[i]);
        let m = prior.map_or(DEFAULT_CLASS_MEAN, |p| clamp01(p.class_mean[i]));
        if best == usize::MAX || rate > best_rate || (rate == best_rate && m > best_m) {
            best = i;
            best_rate = rate;
            best_m = m;
        }
    }
    best
}

/// Convenience: warm-up short-circuit, else sample then pick.
/// Equivalent to `pick(policy, touched, sample_theta(...), last)` except that no
/// randomness is consumed when the warm-up decides.
/// The rule policy goes through `rule_pick` (exact tie-break, no randomness).
pub fn choose(policy: Policy, arms: &PlayerArms, prior: Option<&Prior>, last_picks: &[usize], rng: &mut Rng) -> usize {
    if policy == Policy::Rule {
        return rule_pick(arms, prior, last_picks);
    }
    let ok = allowed(last_picks);
    let touched = arms.touched();
    if let Some(i) = warmup_arm(policy, &touched, &ok) {
        return i;
    }
    let theta = sample_theta(policy, arms, prior, rng);
    argmax_allowed(&theta, &ok)
}
