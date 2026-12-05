//! C ABI round-trip through the rlib (same functions the .NET side P/Invokes).
#![cfg(feature = "ffi")]

use hacek_engine::ffi::*;
use hacek_engine::{sample_theta, PlayerArms, Policy, Rng};
use std::ptr;

#[test]
fn abi_version() {
    assert_eq!(hacek_abi_version(), 1);
}

#[test]
fn update_round_trip_matches_golden() {
    let mut a = [1.0f64; 6];
    let mut b = [1.0f64; 6];
    let mut t = [0u8; 6];
    let steps = [(0, 0, 1.0), (0, 2, 0.5), (1, 1, 1.0), (4, 3, 1.0), (5, 4, 1.0)];
    let mut rets = vec![];
    for (arm, outcome, w) in steps {
        rets.push(unsafe { hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), arm, outcome, w) });
    }
    assert_eq!(rets, vec![1, 1, 1, 1, 0]);
    assert_eq!(a, [2.0, 1.5, 1.0, 1.0, 1.0, 1.0]);
    assert_eq!(b, [1.5, 1.5, 1.0, 1.0, 2.0, 1.0]);
    assert_eq!(t, [1, 1, 0, 0, 1, 0]);
}

#[test]
fn errors_and_no_partial_writes() {
    let mut a = [1.0f64; 6];
    let mut b = [1.0f64; 6];
    let mut t = [0u8; 6];
    unsafe {
        assert_eq!(hacek_update(ptr::null_mut(), b.as_mut_ptr(), t.as_mut_ptr(), 0, 0, 1.0), HACEK_ERR_NULL);
        assert_eq!(hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), 6, 0, 1.0), HACEK_ERR_ARG);
        assert_eq!(hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), -1, 0, 1.0), HACEK_ERR_ARG);
        assert_eq!(hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), 0, 5, 1.0), HACEK_ERR_ARG);
        assert_eq!(hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), 0, 0, f64::NAN), HACEK_ERR_ARG);
        assert_eq!(hacek_update(a.as_mut_ptr(), b.as_mut_ptr(), t.as_mut_ptr(), 0, 0, -0.5), HACEK_ERR_ARG);
    }
    assert_eq!((a, b, t), ([1.0; 6], [1.0; 6], [0; 6]));

    let theta = [0.5f64; 6];
    unsafe {
        assert_eq!(hacek_pick(t.as_ptr(), theta.as_ptr(), ptr::null(), 0, 3), HACEK_ERR_ARG);
        assert_eq!(hacek_pick(t.as_ptr(), theta.as_ptr(), ptr::null(), 2, 0), HACEK_ERR_NULL);
        let bad = [7i32];
        assert_eq!(hacek_pick(t.as_ptr(), theta.as_ptr(), bad.as_ptr(), 1, 0), HACEK_ERR_ARG);
        let pad = [-1i32, -1];
        assert_eq!(hacek_pick(t.as_ptr(), theta.as_ptr(), pad.as_ptr(), 2, 0), 0);
        let mut st = [0u64; 4];
        let mut out = [0f64; 6];
        let bad_a = [0.0f64; 6];
        assert_eq!(hacek_sample(bad_a.as_ptr(), b.as_ptr(), ptr::null(), 0, st.as_mut_ptr(), out.as_mut_ptr()), HACEK_ERR_ARG);
        let bad_m = [1.5f64; 6];
        assert_eq!(hacek_sample(a.as_ptr(), b.as_ptr(), bad_m.as_ptr(), 0, st.as_mut_ptr(), out.as_mut_ptr()), HACEK_ERR_ARG);
        assert_eq!(hacek_sample(a.as_ptr(), b.as_ptr(), ptr::null(), 0, ptr::null_mut(), out.as_mut_ptr()), HACEK_ERR_NULL);
        assert_eq!(st, [0; 4]);
    }
}

#[test]
fn seed_sample_pick_matches_rust_api() {
    let mut st = [0u64; 4];
    assert_eq!(unsafe { hacek_seed(42, st.as_mut_ptr()) }, HACEK_OK);
    assert_eq!(st, Rng::seed_from_u64(42).state());

    let a = [3.0, 1.5, 2.0, 1.0, 4.0, 1.2];
    let b = [1.0, 2.5, 2.0, 3.0, 1.0, 1.1];
    let m = [0.4, 0.3, 0.2, 0.5, 0.6, 0.1];
    let mut theta = [0f64; 6];
    assert_eq!(unsafe { hacek_sample(a.as_ptr(), b.as_ptr(), m.as_ptr(), 0, st.as_mut_ptr(), theta.as_mut_ptr()) }, HACEK_OK);

    let mut rng = Rng::seed_from_u64(42);
    let mut p = PlayerArms::new();
    for i in 0..6 {
        p.arms[i].alpha = a[i];
        p.arms[i].beta = b[i];
    }
    let expect = sample_theta(Policy::Thompson, &p, Some(&hacek_engine::Prior::new(m)), &mut rng);
    assert_eq!(theta, expect);
    assert_eq!(st, rng.state(), "rng state advanced in place");

    let touched = [1u8; 6];
    let arm = unsafe { hacek_pick(touched.as_ptr(), theta.as_ptr(), ptr::null(), 0, 0) };
    assert!((0..6).contains(&arm));
    let best = (0..6).max_by(|&i, &j| theta[i].partial_cmp(&theta[j]).unwrap()).unwrap();
    assert_eq!(arm as usize, best);
}

#[test]
fn means_level_class_mean() {
    let a = [1.0f64; 6];
    let b = [1.0f64; 6];
    let mut out = [0f64; 6];
    unsafe {
        assert_eq!(hacek_posterior_mean(a.as_ptr(), b.as_ptr(), ptr::null(), out.as_mut_ptr()), HACEK_OK);
        assert_eq!(out, [0.5; 6]);
        let m = [0.25f64; 6];
        assert_eq!(hacek_posterior_mean(a.as_ptr(), b.as_ptr(), m.as_ptr(), out.as_mut_ptr()), HACEK_OK);
        assert_eq!(out, [1.5 / 4.0; 6]);
        assert_eq!(hacek_level(a.as_ptr(), b.as_ptr(), ptr::null()), 2);
        let hi = [5.0f64; 6];
        assert_eq!(hacek_level(hi.as_ptr(), b.as_ptr(), ptr::null()), 1);
        assert_eq!(hacek_level(a.as_ptr(), hi.as_ptr(), ptr::null()), 3);
        assert_eq!(hacek_class_mean(ptr::null(), ptr::null(), ptr::null(), 0, out.as_mut_ptr()), HACEK_OK);
        assert_eq!(out, [0.5; 6]);
        // two players, row-major: p0 urgency 2/3 touched, p1 urgency 1/3 touched, p1 reward 3/4 touched
        let al = [2.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 3.0, 1.0, 1.0, 1.0, 1.0];
        let be = [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 2.0, 1.0, 1.0, 1.0, 1.0, 1.0];
        let to = [1u8, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0];
        assert_eq!(hacek_class_mean(al.as_ptr(), be.as_ptr(), to.as_ptr(), 2, out.as_mut_ptr()), HACEK_OK);
        assert!((out[0] - 0.5).abs() < 1e-12 && (out[1] - 0.75).abs() < 1e-12 && out[2] == 0.5);
        assert_eq!(hacek_class_mean(al.as_ptr(), be.as_ptr(), to.as_ptr(), -1, out.as_mut_ptr()), HACEK_ERR_ARG);
        assert_eq!(hacek_class_mean(ptr::null(), be.as_ptr(), to.as_ptr(), 2, out.as_mut_ptr()), HACEK_ERR_NULL);
    }
}

#[test]
fn rule_sample_via_ffi() {
    // urgency 1/1 fell, reward 2/3, others no evidence; class mean breaks the tie among the zeros
    let a = [2.0, 3.0, 1.0, 1.0, 1.0, 1.0];
    let b = [1.0, 2.0, 1.0, 1.0, 1.0, 1.0];
    let m = [0.1, 0.1, 0.2, 0.9, 0.3, 0.3];
    let mut st = [1u64, 2, 3, 4];
    let mut theta = [0f64; 6];
    assert_eq!(unsafe { hacek_sample(a.as_ptr(), b.as_ptr(), m.as_ptr(), 2, st.as_mut_ptr(), theta.as_mut_ptr()) }, HACEK_OK);
    assert_eq!(st, [1, 2, 3, 4], "rule does not consume randomness");
    assert!((theta[0] - 1.0).abs() < 1e-6 && (theta[1] - 2.0 / 3.0).abs() < 1e-6);
    let touched = [1u8; 6];
    let last = [0i32, 0];
    unsafe {
        assert_eq!(hacek_pick(touched.as_ptr(), theta.as_ptr(), ptr::null(), 0, 2), 0);
        assert_eq!(hacek_pick(touched.as_ptr(), theta.as_ptr(), last.as_ptr(), 2, 2), 1);
    }
    let a0 = [1.0f64; 6];
    unsafe {
        assert_eq!(hacek_sample(a0.as_ptr(), a0.as_ptr(), m.as_ptr(), 2, st.as_mut_ptr(), theta.as_mut_ptr()), HACEK_OK);
        assert_eq!(hacek_pick(touched.as_ptr(), theta.as_ptr(), ptr::null(), 0, 2), 3, "tie → higher class mean");
    }
}

#[test]
fn rule_pick_via_ffi() {
    let a = [2.0, 3.0, 1.0, 1.0, 1.0, 1.0];
    let b = [1.0, 2.0, 1.0, 1.0, 1.0, 1.0];
    let m = [0.1, 0.1, 0.2, 0.9, 0.3, 0.3];
    let all = [1u8; 6];
    let last = [0i32, 0];
    unsafe {
        assert_eq!(hacek_rule_pick(a.as_ptr(), b.as_ptr(), all.as_ptr(), m.as_ptr(), ptr::null(), 0), 0);
        assert_eq!(hacek_rule_pick(a.as_ptr(), b.as_ptr(), all.as_ptr(), m.as_ptr(), last.as_ptr(), 2), 1);
        let t = [1u8, 1, 1, 0, 1, 1];
        assert_eq!(hacek_rule_pick(a.as_ptr(), b.as_ptr(), t.as_ptr(), ptr::null(), ptr::null(), 0), 3, "warm-up");
        let a0 = [1.0f64; 6];
        assert_eq!(hacek_rule_pick(a0.as_ptr(), a0.as_ptr(), all.as_ptr(), m.as_ptr(), ptr::null(), 0), 3, "tie → class mean");
        assert_eq!(hacek_rule_pick(a0.as_ptr(), a0.as_ptr(), all.as_ptr(), ptr::null(), ptr::null(), 0), 0, "tie → index");
        assert_eq!(hacek_rule_pick(ptr::null(), b.as_ptr(), all.as_ptr(), m.as_ptr(), ptr::null(), 0), HACEK_ERR_NULL);
        let bad = [0.0f64; 6];
        assert_eq!(hacek_rule_pick(bad.as_ptr(), b.as_ptr(), all.as_ptr(), m.as_ptr(), ptr::null(), 0), HACEK_ERR_ARG);
        assert_eq!(hacek_rule_pick(a.as_ptr(), b.as_ptr(), all.as_ptr(), m.as_ptr(), last.as_ptr(), 65), HACEK_ERR_ARG);
    }
}

#[test]
fn main_arm_via_ffi() {
    let a = [3.0, 2.0, 1.0, 1.0, 1.0, 1.0];
    let b = [1.0, 1.0, 1.0, 1.0, 1.0, 1.0];
    let mut out = 42i32;
    unsafe {
        let ev = [2i32, 1, 0, 0, 0, 0];
        assert_eq!(hacek_main_arm(a.as_ptr(), b.as_ptr(), ptr::null(), ev.as_ptr(), &mut out), HACEK_OK);
        assert_eq!(out, 0);
        let ev = [1i32, 5, 0, 0, 0, 0];
        assert_eq!(hacek_main_arm(a.as_ptr(), b.as_ptr(), ptr::null(), ev.as_ptr(), &mut out), HACEK_OK);
        assert_eq!(out, -1, "top arm has 1 event: none, even though arm 1 has 5");
        let m = [0.5f64; 6];
        let ev = [2i32, 2, 0, 0, 0, 0];
        assert_eq!(hacek_main_arm(a.as_ptr(), b.as_ptr(), m.as_ptr(), ev.as_ptr(), &mut out), HACEK_OK);
        assert_eq!(out, 0);
        let neg = [-1i32, 0, 0, 0, 0, 0];
        out = 42;
        assert_eq!(hacek_main_arm(a.as_ptr(), b.as_ptr(), ptr::null(), neg.as_ptr(), &mut out), HACEK_ERR_ARG);
        assert_eq!(out, 42, "nothing written on error");
        assert_eq!(hacek_main_arm(a.as_ptr(), b.as_ptr(), ptr::null(), ev.as_ptr(), ptr::null_mut()), HACEK_ERR_NULL);
    }
}

#[test]
fn lean_round_trip_matches_the_rlib() {
    use hacek_engine::lean::{self, LeanKid, LeanPrior};
    use hacek_engine::Outcome;
    let mut p = LeanPrior::neutral();
    p.theta = [-0.5, -0.4, -0.6, -0.5, -0.3, -0.7];
    p.level = [-0.6, 0.0, 0.5];
    p.world_arm[2][4] = 0.3;
    let flat = p.to_flat();
    let mut mu = [0.0f64; 6];
    let mut var = [lean::LEAN_KID_VAR; 6];
    let mut kid = LeanKid::default();
    for (arm, level, outcome, w) in [
        (0, 2, 0, 1.0),
        (1, 0, 2, 0.5),
        (4, 3, 1, 1.0),
        (4, 1, 4, 1.0),
    ] {
        let r = unsafe {
            hacek_lean_update(
                mu.as_mut_ptr(),
                var.as_mut_ptr(),
                flat.as_ptr(),
                arm,
                level,
                0b100,
                outcome,
                w,
            )
        };
        let o = Outcome::from_code(outcome).unwrap();
        let expected = lean::update(&mut kid, &p, arm as usize, level as u8, 0b100, o, w);
        assert_eq!(r, expected as i32);
    }
    assert_eq!(mu, kid.mu);
    assert_eq!(var, kid.var);

    let mut m = [0.0f64; 6];
    assert_eq!(
        unsafe {
            hacek_lean_means(
                mu.as_ptr(),
                var.as_ptr(),
                flat.as_ptr(),
                0b100,
                m.as_mut_ptr(),
            )
        },
        HACEK_OK
    );
    assert_eq!(m, lean::means(&p, &kid, 0b100));

    let touched = [1u8; 6];
    let last = [4i32, 4];
    let r = unsafe {
        hacek_lean_pick(
            mu.as_ptr(),
            var.as_ptr(),
            flat.as_ptr(),
            0b100,
            touched.as_ptr(),
            last.as_ptr(),
            2,
        )
    };
    assert_eq!(r as usize, lean::pick(&p, &kid, 0b100, &[true; 6], &[4, 4]));
    assert_ne!(r, 4);
    let l = unsafe { hacek_lean_level(mu.as_ptr(), var.as_ptr(), flat.as_ptr(), 0, 0b100) };
    assert_eq!(l as u8, lean::level_for(&p, &kid, 0, 0b100));
}

#[test]
fn lean_rejects_bad_input_without_writing() {
    use hacek_engine::lean::{LeanPrior, LEAN_KID_VAR};
    let flat = LeanPrior::neutral().to_flat();
    let mut mu = [0.0f64; 6];
    let mut var = [LEAN_KID_VAR; 6];
    let call = |mu: &mut [f64; 6], var: &mut [f64; 6], arm, level, worlds, outcome, w| unsafe {
        hacek_lean_update(
            mu.as_mut_ptr(),
            var.as_mut_ptr(),
            flat.as_ptr(),
            arm,
            level,
            worlds,
            outcome,
            w,
        )
    };
    assert_eq!(call(&mut mu, &mut var, 6, 0, 0, 0, 1.0), HACEK_ERR_ARG);
    assert_eq!(call(&mut mu, &mut var, 0, 4, 0, 0, 1.0), HACEK_ERR_ARG);
    assert_eq!(call(&mut mu, &mut var, 0, 0, 1 << 6, 0, 1.0), HACEK_ERR_ARG);
    assert_eq!(call(&mut mu, &mut var, 0, 0, 0, 9, 1.0), HACEK_ERR_ARG);
    assert_eq!(call(&mut mu, &mut var, 0, 0, 0, 0, f64::NAN), HACEK_ERR_ARG);
    var[3] = 0.0;
    assert_eq!(call(&mut mu, &mut var, 0, 0, 0, 0, 1.0), HACEK_ERR_ARG);
    assert_eq!(mu, [0.0; 6]);
    assert_eq!(
        unsafe {
            hacek_lean_update(
                ptr::null_mut(),
                var.as_mut_ptr(),
                flat.as_ptr(),
                0,
                0,
                0,
                0,
                1.0,
            )
        },
        HACEK_ERR_NULL
    );
}
