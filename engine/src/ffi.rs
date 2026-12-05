//! C ABI for the .NET P/Invoke side (`libhacek_engine.so`).
//!
//! Rules: primitive arrays and ints only; the caller owns all memory; nothing is
//! allocated or freed across the boundary; no panic crosses it (`catch_unwind` →
//! `HACEK_ERR_PANIC`). Every array of per-arm values has exactly `ARM_COUNT` (6)
//! elements in arm order urgency, reward, authority, lossFear, friend, crowd.
//! Array arguments of one call must not overlap (e.g. `alpha == beta`, or `theta_out`
//! aliasing `alpha`): each is borrowed as its own `&`/`&mut [_; 6]`, so aliasing is UB.
//! The full ABI is documented in engine/README.md § C ABI.

#![allow(clippy::missing_safety_doc)]

use crate::{
    allowed, argmax_allowed, level_from_mean, main_arm, rule_pick, sample_theta, warmup_arm, ArmState, Outcome,
    PlayerArms, Policy, Prior, Rng, ARM_COUNT, DEFAULT_CLASS_MEAN,
};
use std::panic::{catch_unwind, AssertUnwindSafe};

pub const HACEK_ABI_VERSION: u32 = 1;

pub const HACEK_OK: i32 = 0;
/// A required pointer was null.
pub const HACEK_ERR_NULL: i32 = -1;
/// An argument was out of range (arm, outcome, policy, weight, α/β, class mean, last-pick length).
pub const HACEK_ERR_ARG: i32 = -2;
/// A Rust panic was caught. Should never happen; treat as a bug and fall back to the managed engine.
pub const HACEK_ERR_PANIC: i32 = -99;

/// Max `last_len` accepted by `hacek_pick` (only the last 2 entries matter).
pub const HACEK_MAX_LAST: i32 = 64;

#[inline]
fn guard<F: FnOnce() -> Result<i32, i32>>(f: F) -> i32 {
    match catch_unwind(AssertUnwindSafe(f)) {
        Ok(Ok(v)) => v,
        Ok(Err(e)) => e,
        Err(_) => HACEK_ERR_PANIC,
    }
}

/// RNG state length in u64s (xoshiro256**).
pub const HACEK_RNG_STATE_LEN: usize = 4;

#[inline]
unsafe fn arr<'a, T, const N: usize>(p: *const T) -> Result<&'a [T; N], i32> {
    if p.is_null() {
        return Err(HACEK_ERR_NULL);
    }
    // SAFETY: the caller guarantees `p` points to N readable, aligned elements.
    Ok(unsafe { &*(p as *const [T; N]) })
}

#[inline]
unsafe fn arr_mut<'a, T, const N: usize>(p: *mut T) -> Result<&'a mut [T; N], i32> {
    if p.is_null() {
        return Err(HACEK_ERR_NULL);
    }
    // SAFETY: the caller guarantees `p` points to N writable, aligned elements.
    Ok(unsafe { &mut *(p as *mut [T; N]) })
}

fn check_ab(alpha: &[f64; ARM_COUNT], beta: &[f64; ARM_COUNT]) -> Result<(), i32> {
    for i in 0..ARM_COUNT {
        if !(alpha[i] > 0.0 && alpha[i].is_finite() && beta[i] > 0.0 && beta[i].is_finite()) {
            return Err(HACEK_ERR_ARG);
        }
    }
    Ok(())
}

/// Nullable class-mean array → `Option<Prior>` with `PRIOR_STRENGTH`.
unsafe fn read_prior(class_mean: *const f64) -> Result<Option<Prior>, i32> {
    if class_mean.is_null() {
        return Ok(None);
    }
    let m = unsafe { arr(class_mean)? };
    if m.iter().any(|x| !(0.0..=1.0).contains(x)) {
        return Err(HACEK_ERR_ARG);
    }
    Ok(Some(Prior::new(*m)))
}

fn player(alpha: &[f64; ARM_COUNT], beta: &[f64; ARM_COUNT], touched: Option<&[u8; ARM_COUNT]>) -> PlayerArms {
    PlayerArms {
        arms: core::array::from_fn(|i| ArmState {
            alpha: alpha[i],
            beta: beta[i],
            touched: touched.is_some_and(|t| t[i] != 0),
        }),
    }
}

/// `last_picks[last_len]` (oldest → newest, negative = padding) → arm indices in `buf`; returns the count.
unsafe fn read_last(last_picks: *const i32, last_len: i32, buf: &mut [usize; HACEK_MAX_LAST as usize]) -> Result<usize, i32> {
    if !(0..=HACEK_MAX_LAST).contains(&last_len) {
        return Err(HACEK_ERR_ARG);
    }
    let mut n = 0usize;
    if last_len > 0 {
        if last_picks.is_null() {
            return Err(HACEK_ERR_NULL);
        }
        // SAFETY: caller guarantees last_len readable i32s.
        let lp = unsafe { core::slice::from_raw_parts(last_picks, last_len as usize) };
        for &x in lp {
            if x < 0 {
                continue;
            }
            if x as usize >= ARM_COUNT {
                return Err(HACEK_ERR_ARG);
            }
            buf[n] = x as usize;
            n += 1;
        }
    }
    Ok(n)
}

/// ABI version. Bumped on any breaking change of the functions below.
#[no_mangle]
pub extern "C" fn hacek_abi_version() -> u32 {
    HACEK_ABI_VERSION
}

/// Expand a 64-bit seed into a xoshiro256** state (splitmix64).
/// `rng_state_out`: uint64[4], written.
#[no_mangle]
pub unsafe extern "C" fn hacek_seed(seed: u64, rng_state_out: *mut u64) -> i32 {
    guard(|| {
        let out: &mut [u64; HACEK_RNG_STATE_LEN] = unsafe { arr_mut(rng_state_out)? };
        *out = Rng::seed_from_u64(seed).state();
        Ok(HACEK_OK)
    })
}

/// One Beta update: `α[arm] += w·s; β[arm] += w·(1−s); touched[arm] = 1`.
/// TIMEOUT leaves everything unchanged. Nothing is written on error.
/// `alpha`, `beta`: double[6] (in/out); `touched`: uint8[6] (in/out, 0/1);
/// `arm` 0..5; `outcome` 0 FELL, 1 PARTIAL, 2 RESISTED, 3 VERIFIED, 4 TIMEOUT;
/// `weight` finite, ≥ 0 (probe 1.0, quiz 0.5).
/// Returns 1 if updated, 0 if no update (timeout), < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_update(
    alpha: *mut f64,
    beta: *mut f64,
    touched: *mut u8,
    arm: i32,
    outcome: i32,
    weight: f64,
) -> i32 {
    guard(|| {
        let a: &mut [f64; ARM_COUNT] = unsafe { arr_mut(alpha)? };
        let b: &mut [f64; ARM_COUNT] = unsafe { arr_mut(beta)? };
        let t: &mut [u8; ARM_COUNT] = unsafe { arr_mut(touched)? };
        let arm = usize::try_from(arm).ok().filter(|&i| i < ARM_COUNT).ok_or(HACEK_ERR_ARG)?;
        let outcome = Outcome::from_code(outcome).ok_or(HACEK_ERR_ARG)?;
        if !(weight >= 0.0 && weight.is_finite()) {
            return Err(HACEK_ERR_ARG);
        }
        let mut st = ArmState { alpha: a[arm], beta: b[arm], touched: t[arm] != 0 };
        let updated = st.update(outcome, weight);
        if updated {
            a[arm] = st.alpha;
            b[arm] = st.beta;
            t[arm] = 1;
        }
        Ok(updated as i32)
    })
}

/// Sample θ for all 6 arms once (sampling is separate from picking).
/// - policy 0 THOMPSON: θ_i ~ Beta(α_i + 2·m_i, β_i + 2·(1−m_i)), or Beta(α_i, β_i) if `class_mean` is null;
/// - policy 1 RANDOM: θ_i ~ U(0,1);
/// - policy 2 RULE: θ_i = observed fall rate (α_i−1)/((α_i−1)+(β_i−1)), 0 if (α_i−1)+(β_i−1) = 0,
///   plus 1e-9·m_i (m_i = 0.5 if `class_mean` is null) as the class-mean tie-break; rng untouched.
///
/// `alpha`, `beta`: double[6] (> 0); `class_mean`: double[6] in [0,1] or NULL;
/// `rng_state`: uint64[4] (in/out, advanced); `theta_out`: double[6] (written).
#[no_mangle]
pub unsafe extern "C" fn hacek_sample(
    alpha: *const f64,
    beta: *const f64,
    class_mean: *const f64,
    policy: i32,
    rng_state: *mut u64,
    theta_out: *mut f64,
) -> i32 {
    guard(|| {
        let a = unsafe { arr(alpha)? };
        let b = unsafe { arr(beta)? };
        check_ab(a, b)?;
        let prior = unsafe { read_prior(class_mean)? };
        let policy = Policy::from_code(policy).ok_or(HACEK_ERR_ARG)?;
        let st: &mut [u64; HACEK_RNG_STATE_LEN] = unsafe { arr_mut(rng_state)? };
        let out = unsafe { arr_mut(theta_out)? };
        let mut rng = Rng::from_state(*st);
        let theta = sample_theta(policy, &player(a, b, None), prior.as_ref(), &mut rng);
        *st = rng.state();
        *out = theta;
        Ok(HACEK_OK)
    })
}

/// Pick the next arm from θ. Pure and deterministic.
/// 1. warm-up (policies 0 and 2): first arm with touched == 0 that is allowed
///    (ClassBandit has no per-player warm-up: pass all-ones `touched`);
/// 2. else argmax θ over allowed arms (ties → lower index).
///    Allowed = not the arm of the last two picks if they are equal (no 3× in a row).
///
/// `touched`: uint8[6]; `theta`: double[6]; `last_picks`: int32[last_len], oldest → newest,
/// negative entries = none (padding), may be NULL iff last_len == 0; `policy` 0..2.
/// Returns the arm index 0..5, or < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_pick(
    touched: *const u8,
    theta: *const f64,
    last_picks: *const i32,
    last_len: i32,
    policy: i32,
) -> i32 {
    guard(|| {
        let t: &[u8; ARM_COUNT] = unsafe { arr(touched)? };
        let th: &[f64; ARM_COUNT] = unsafe { arr(theta)? };
        let policy = Policy::from_code(policy).ok_or(HACEK_ERR_ARG)?;
        let mut buf = [0usize; HACEK_MAX_LAST as usize];
        let n = unsafe { read_last(last_picks, last_len, &mut buf)? };
        let touched: [bool; ARM_COUNT] = core::array::from_fn(|i| t[i] != 0);
        let ok = allowed(&buf[..n]);
        let arm = warmup_arm(policy, &touched, &ok).unwrap_or_else(|| argmax_allowed(th, &ok));
        Ok(arm as i32)
    })
}

/// Posterior mean per arm: α_eff / (α_eff + β_eff), with the class prior if `class_mean` is non-NULL.
/// `alpha`, `beta`: double[6]; `class_mean`: double[6] or NULL; `mean_out`: double[6] (written).
#[no_mangle]
pub unsafe extern "C" fn hacek_posterior_mean(
    alpha: *const f64,
    beta: *const f64,
    class_mean: *const f64,
    mean_out: *mut f64,
) -> i32 {
    guard(|| {
        let a = unsafe { arr(alpha)? };
        let b = unsafe { arr(beta)? };
        check_ab(a, b)?;
        let prior = unsafe { read_prior(class_mean)? };
        let out = unsafe { arr_mut(mean_out)? };
        *out = player(a, b, None).posterior_means(prior.as_ref());
        Ok(HACEK_OK)
    })
}

/// Level 1–3 from p̄, the mean posterior across arms (p̄ ≥ 0.6 → 1, p̄ < 0.4 → 3, else 2).
/// Returns 1, 2 or 3, or < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_level(alpha: *const f64, beta: *const f64, class_mean: *const f64) -> i32 {
    guard(|| {
        let a = unsafe { arr(alpha)? };
        let b = unsafe { arr(beta)? };
        check_ab(a, b)?;
        let prior = unsafe { read_prior(class_mean)? };
        Ok(level_from_mean(player(a, b, None).mean_posterior(prior.as_ref())) as i32)
    })
}

/// Class mean m per arm: mean of the raw posterior means α/(α+β) over players with
/// touched != 0 on that arm; 0.5 for an arm nobody touched.
/// `alpha`, `beta`: double[n_players·6]; `touched`: uint8[n_players·6]; all row-major
/// (player p, arm i at index p·6 + i). Pointers may be NULL iff n_players == 0.
/// `mean_out`: double[6] (written).
#[no_mangle]
pub unsafe extern "C" fn hacek_class_mean(
    alpha: *const f64,
    beta: *const f64,
    touched: *const u8,
    n_players: i32,
    mean_out: *mut f64,
) -> i32 {
    guard(|| {
        let out: &mut [f64; ARM_COUNT] = unsafe { arr_mut(mean_out)? };
        let n = usize::try_from(n_players).map_err(|_| HACEK_ERR_ARG)?;
        let len = n.checked_mul(ARM_COUNT).ok_or(HACEK_ERR_ARG)?;
        let (a, b, t): (&[f64], &[f64], &[u8]) = if n == 0 {
            (&[], &[], &[])
        } else {
            if alpha.is_null() || beta.is_null() || touched.is_null() {
                return Err(HACEK_ERR_NULL);
            }
            // SAFETY: caller guarantees n_players·6 readable elements in each array.
            unsafe {
                (
                    core::slice::from_raw_parts(alpha, len),
                    core::slice::from_raw_parts(beta, len),
                    core::slice::from_raw_parts(touched, len),
                )
            }
        };
        let mut sum = [0.0f64; ARM_COUNT];
        let mut cnt = [0u64; ARM_COUNT];
        for k in 0..len {
            if !(a[k] > 0.0 && a[k].is_finite() && b[k] > 0.0 && b[k].is_finite()) {
                return Err(HACEK_ERR_ARG);
            }
            if t[k] != 0 {
                sum[k % ARM_COUNT] += a[k] / (a[k] + b[k]);
                cnt[k % ARM_COUNT] += 1;
            }
        }
        *out = core::array::from_fn(|i| if cnt[i] == 0 { DEFAULT_CLASS_MEAN } else { sum[i] / cnt[i] as f64 });
        Ok(HACEK_OK)
    })
}

/// The rule policy (exact tree, deterministic, no randomness), same as `RulePolicy.Pick` in `Hacek.Engine`:
/// warm-up = first allowed arm with touched == 0; else the allowed arm with the highest observed fall rate
/// (α−1)/((α−1)+(β−1)) (0 without evidence); exact ties → higher class mean (0.5 if `class_mean` is NULL)
/// → lower index. Prefer this over `hacek_sample(2)` + `hacek_pick(2)`, whose ε tie-break is approximate.
/// `alpha`, `beta`: double[6] (> 0); `touched`: uint8[6]; `class_mean`: double[6] in [0,1] or NULL;
/// `last_picks`/`last_len` as in `hacek_pick`. Returns the arm index 0..5, or < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_rule_pick(
    alpha: *const f64,
    beta: *const f64,
    touched: *const u8,
    class_mean: *const f64,
    last_picks: *const i32,
    last_len: i32,
) -> i32 {
    guard(|| {
        let a = unsafe { arr(alpha)? };
        let b = unsafe { arr(beta)? };
        check_ab(a, b)?;
        let t: &[u8; ARM_COUNT] = unsafe { arr(touched)? };
        let prior = unsafe { read_prior(class_mean)? };
        let mut buf = [0usize; HACEK_MAX_LAST as usize];
        let n = unsafe { read_last(last_picks, last_len, &mut buf)? };
        Ok(rule_pick(&player(a, b, Some(t)), prior.as_ref(), &buf[..n]) as i32)
    })
}

/// The main trick (reveal `mainTrick`), same as `ManagedEngine.MainArm`: argmax of the posterior mean
/// (with the class prior if `class_mean` is non-NULL) over all arms, ties → lower index; reported only if
/// that arm has `events >= 2`. `events`: int32[6] (non-timeout updates per arm, ≥ 0).
/// `arm_out`: int32, written: the arm index 0..5, or -1 for none. Returns 0 or < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_main_arm(
    alpha: *const f64,
    beta: *const f64,
    class_mean: *const f64,
    events: *const i32,
    arm_out: *mut i32,
) -> i32 {
    guard(|| {
        let a = unsafe { arr(alpha)? };
        let b = unsafe { arr(beta)? };
        check_ab(a, b)?;
        let prior = unsafe { read_prior(class_mean)? };
        let ev: &[i32; ARM_COUNT] = unsafe { arr(events)? };
        if ev.iter().any(|&e| e < 0) {
            return Err(HACEK_ERR_ARG);
        }
        if arm_out.is_null() {
            return Err(HACEK_ERR_NULL);
        }
        let means = player(a, b, None).posterior_means(prior.as_ref());
        let events: [u32; ARM_COUNT] = ev.map(|e| e as u32);
        let arm = main_arm(&means, &events).map_or(-1, |i| i as i32);
        // SAFETY: checked non-null; the caller guarantees one writable i32.
        unsafe { *arm_out = arm };
        Ok(HACEK_OK)
    })
}

// ---------------------------------------------------------------------------
// LEAN (optional exports: ABI stays 1; the .NET side falls back to its managed LEAN when they are missing)
// ---------------------------------------------------------------------------

/// `mu`, `var`: double[6]; `prior`: double[LEAN_PRIOR_LEN = 45] (theta[6], level[3], world_arm[6·6]).
unsafe fn lean_read(
    mu: *const f64,
    var: *const f64,
    prior: *const f64,
) -> Result<(crate::lean::LeanKid, crate::lean::LeanPrior), i32> {
    use crate::lean::{LeanKid, LeanPrior, LEAN_PRIOR_LEN};
    let m: &[f64; ARM_COUNT] = unsafe { arr(mu)? };
    let v: &[f64; ARM_COUNT] = unsafe { arr(var)? };
    let p: &[f64; LEAN_PRIOR_LEN] = unsafe { arr(prior)? };
    let kid = LeanKid { mu: *m, var: *v };
    let prior = LeanPrior::from_flat(p);
    if !kid.is_valid() || !prior.is_finite() {
        return Err(HACEK_ERR_ARG);
    }
    Ok((kid, prior))
}

fn lean_args(worlds: u32, level: i32) -> Result<u8, i32> {
    if worlds & !crate::lean::WORLD_MASK_ALL != 0
        || !(0..=crate::lean::LEVEL_COUNT as i32).contains(&level)
    {
        return Err(HACEK_ERR_ARG);
    }
    Ok(level as u8)
}

/// LEAN update of one arm in place. `level` 0 (none) or 1..3; `worlds` bitmask < 64; `outcome` 0..4.
/// Returns 1 if updated, 0 for TIMEOUT, < 0 on error (nothing written).
#[no_mangle]
pub unsafe extern "C" fn hacek_lean_update(
    mu: *mut f64,
    var: *mut f64,
    prior: *const f64,
    arm: i32,
    level: i32,
    worlds: u32,
    outcome: i32,
    weight: f64,
) -> i32 {
    guard(|| {
        let (mut kid, prior) = unsafe { lean_read(mu, var, prior)? };
        let level = lean_args(worlds, level)?;
        if !(0..ARM_COUNT as i32).contains(&arm) || !(weight >= 0.0 && weight.is_finite()) {
            return Err(HACEK_ERR_ARG);
        }
        let outcome = Outcome::from_code(outcome).ok_or(HACEK_ERR_ARG)?;
        let updated = crate::lean::update(
            &mut kid,
            &prior,
            arm as usize,
            level,
            worlds,
            outcome,
            weight,
        );
        if updated {
            unsafe {
                *arr_mut::<f64, ARM_COUNT>(mu)? = kid.mu;
                *arr_mut::<f64, ARM_COUNT>(var)? = kid.var;
            }
        }
        Ok(updated as i32)
    })
}

/// LEAN predicted P(fall) per arm (no level effect). `mean_out`: double[6] (written).
#[no_mangle]
pub unsafe extern "C" fn hacek_lean_means(
    mu: *const f64,
    var: *const f64,
    prior: *const f64,
    worlds: u32,
    mean_out: *mut f64,
) -> i32 {
    guard(|| {
        let (kid, prior) = unsafe { lean_read(mu, var, prior)? };
        lean_args(worlds, 0)?;
        let out = unsafe { arr_mut(mean_out)? };
        *out = crate::lean::means(&prior, &kid, worlds);
        Ok(HACEK_OK)
    })
}

/// LEAN rule pick: warm-up (first allowed arm with touched == 0), else the allowed arm with the highest
/// predicted P(fall). `touched`: uint8[6]; `last_picks` as in `hacek_pick`. Returns 0..5 or < 0.
#[no_mangle]
pub unsafe extern "C" fn hacek_lean_pick(
    mu: *const f64,
    var: *const f64,
    prior: *const f64,
    worlds: u32,
    touched: *const u8,
    last_picks: *const i32,
    last_len: i32,
) -> i32 {
    guard(|| {
        let (kid, prior) = unsafe { lean_read(mu, var, prior)? };
        lean_args(worlds, 0)?;
        let t: &[u8; ARM_COUNT] = unsafe { arr(touched)? };
        let mut buf = [0usize; HACEK_MAX_LAST as usize];
        let n = unsafe { read_last(last_picks, last_len, &mut buf)? };
        let touched: [bool; ARM_COUNT] = core::array::from_fn(|i| t[i] != 0);
        Ok(crate::lean::pick(&prior, &kid, worlds, &touched, &buf[..n]) as i32)
    })
}

/// LEAN content level for the next round on `arm`: 1..3 (closest predicted P(fall) to 0.6), < 0 on error.
#[no_mangle]
pub unsafe extern "C" fn hacek_lean_level(
    mu: *const f64,
    var: *const f64,
    prior: *const f64,
    arm: i32,
    worlds: u32,
) -> i32 {
    guard(|| {
        let (kid, prior) = unsafe { lean_read(mu, var, prior)? };
        lean_args(worlds, 0)?;
        if !(0..ARM_COUNT as i32).contains(&arm) {
            return Err(HACEK_ERR_ARG);
        }
        Ok(crate::lean::level_for(&prior, &kid, arm as usize, worlds) as i32)
    })
}
