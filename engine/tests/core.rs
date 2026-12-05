//! Unit tests: PRNG, samplers, picking rules, simulator sanity.

use hacek_engine::sim::{SimConfig, Simulation, MAX_EVENTS, MAX_KIDS};
use hacek_engine::*;

#[test]
fn prng_is_deterministic() {
    let mut a = Rng::seed_from_u64(42);
    let mut b = Rng::seed_from_u64(42);
    let mut c = Rng::seed_from_u64(43);
    let xa: Vec<u64> = (0..100).map(|_| a.next_u64()).collect();
    let xb: Vec<u64> = (0..100).map(|_| b.next_u64()).collect();
    let xc: Vec<u64> = (0..100).map(|_| c.next_u64()).collect();
    assert_eq!(xa, xb);
    assert_ne!(xa, xc);
    // state round-trip
    let mut d = Rng::from_state(a.state());
    assert_eq!(d.next_u64(), a.next_u64());
}

#[test]
fn splitmix_reference_values() {
    // Reference: splitmix64 with seed 0 (Vigna's splitmix64.c).
    let mut s = 0u64;
    assert_eq!(splitmix(&mut s), 0xE220A8397B1DCDAF);
    assert_eq!(splitmix(&mut s), 0x6E789E6AA1B965F4);
}
fn splitmix(s: &mut u64) -> u64 {
    rng::splitmix64(s)
}

#[test]
fn uniform_in_range() {
    let mut r = Rng::seed_from_u64(1);
    for _ in 0..100_000 {
        let x = r.next_f64();
        assert!((0.0..1.0).contains(&x));
        let y = r.next_f64_open();
        assert!(y > 0.0 && y < 1.0);
        assert!(r.below(6) < 6);
    }
}

fn mean_var(xs: &[f64]) -> (f64, f64) {
    let n = xs.len() as f64;
    let m = xs.iter().sum::<f64>() / n;
    let v = xs.iter().map(|x| (x - m) * (x - m)).sum::<f64>() / (n - 1.0);
    (m, v)
}

#[test]
fn normal_moments() {
    let mut r = Rng::seed_from_u64(7);
    let xs: Vec<f64> = (0..200_000).map(|_| r.normal()).collect();
    let (m, v) = mean_var(&xs);
    assert!(m.abs() < 0.01, "mean {m}");
    assert!((v - 1.0).abs() < 0.02, "var {v}");
}

#[test]
fn gamma_moments() {
    let mut r = Rng::seed_from_u64(9);
    for k in [0.3, 1.0, 2.5, 9.0] {
        let xs: Vec<f64> = (0..200_000).map(|_| r.gamma(k)).collect();
        let (m, v) = mean_var(&xs);
        assert!((m - k).abs() < 0.02 * k.max(1.0), "shape {k}: mean {m}");
        assert!((v - k).abs() < 0.05 * k.max(1.0), "shape {k}: var {v}");
    }
}

#[test]
fn beta_moments() {
    let mut r = Rng::seed_from_u64(11);
    for (a, b) in [(1.0, 1.0), (2.0, 5.0), (3.5, 1.5), (0.5, 0.5), (20.0, 30.0)] {
        let xs: Vec<f64> = (0..200_000).map(|_| r.beta(a, b)).collect();
        assert!(xs.iter().all(|x| (0.0..=1.0).contains(x)));
        let (m, v) = mean_var(&xs);
        let em = a / (a + b);
        let ev = a * b / ((a + b) * (a + b) * (a + b + 1.0));
        assert!((m - em).abs() < 0.005, "Beta({a},{b}) mean {m} vs {em}");
        assert!((v - ev).abs() < 0.1 * ev + 0.0005, "Beta({a},{b}) var {v} vs {ev}");
    }
}

#[test]
fn update_rules() {
    let mut s = ArmState::default();
    assert!(!s.update(Outcome::Timeout, 1.0));
    assert!(!s.touched);
    assert!(s.update(Outcome::Partial, WEIGHT_QUIZ));
    assert_eq!((s.alpha, s.beta, s.touched), (1.25, 1.25, true));
    assert!(s.update(Outcome::Verified, WEIGHT_PROBE));
    assert_eq!((s.alpha, s.beta), (1.25, 2.25));
    assert!(!s.update(Outcome::Fell, f64::NAN));
    assert!(!s.update(Outcome::Fell, -1.0));
}

#[test]
fn prior_blend() {
    assert_eq!(prior_params(0.25), (1.5, 2.5));
    let s = ArmState::default();
    // effective = prior(m) + evidence over the Beta(1,1) start
    assert_eq!(s.effective(Some((0.25, PRIOR_STRENGTH))), (1.5, 2.5));
    let none: [PlayerArms; 0] = [];
    assert_eq!(class_mean(&none), [DEFAULT_CLASS_MEAN; 6]);
    let mut p1 = PlayerArms::new();
    let mut p2 = PlayerArms::new();
    p1.update(Arm::Urgency, Outcome::Fell, 1.0); // 2/3
    p2.update(Arm::Urgency, Outcome::Resisted, 1.0); // 1/3
    p2.update(Arm::Reward, Outcome::Fell, 2.0); // 3/4
    let m = class_mean(&[p1, p2]);
    assert!((m[0] - 0.5).abs() < 1e-12);
    assert!((m[1] - 0.75).abs() < 1e-12, "only players who touched the arm count");
    assert_eq!(m[2], DEFAULT_CLASS_MEAN);
}

#[test]
fn levels() {
    let mut p = PlayerArms::new();
    assert_eq!(p.level(None), 2);
    for a in Arm::ALL {
        p.update(a, Outcome::Fell, 1.0);
        p.update(a, Outcome::Fell, 1.0);
    }
    assert_eq!(p.level(None), 1);
    let mut q = PlayerArms::new();
    for a in Arm::ALL {
        q.update(a, Outcome::Resisted, 1.0);
        q.update(a, Outcome::Resisted, 1.0);
    }
    assert_eq!(q.level(None), 3);
}

#[test]
fn no_arm_three_times_in_a_row() {
    let touched = [true; ARM_COUNT];
    let theta = [0.1, 0.99, 0.2, 0.3, 0.4, 0.5];
    let mut last: Vec<usize> = Vec::new();
    for _ in 0..30 {
        let a = pick(Policy::Thompson, &touched, &theta, &last);
        last.push(a);
    }
    for w in last.windows(3) {
        assert!(!(w[0] == w[1] && w[1] == w[2]), "{last:?}");
    }
    assert_eq!(&last[..6], &[1, 1, 5, 1, 1, 5]);

    // Same with real sampling and a player that always falls on one arm.
    let mut rng = Rng::seed_from_u64(3);
    let mut p = PlayerArms::new();
    let mut last = Vec::new();
    for _ in 0..200 {
        let a = choose(Policy::Thompson, &p, None, &last, &mut rng);
        let o = if a == 4 { Outcome::Fell } else { Outcome::Resisted };
        p.update(Arm::ALL[a], o, 1.0);
        last.push(a);
    }
    for w in last.windows(3) {
        assert!(!(w[0] == w[1] && w[1] == w[2]));
    }
}

#[test]
fn warmup_respects_no_three_rule() {
    // arm 0 untouched but already picked twice (two timeouts) → skip to the next untouched arm
    let touched = [false, false, true, true, true, true];
    let theta = [0.0; ARM_COUNT];
    assert_eq!(pick(Policy::Thompson, &touched, &theta, &[0, 0]), 1);
    // random policy has no warm-up
    assert_eq!(pick(Policy::Random, &touched, &[0.1, 0.2, 0.9, 0.3, 0.4, 0.5], &[]), 2);
}

#[test]
fn rule_policy_is_deterministic_greedy() {
    let mut p = PlayerArms::new();
    for a in Arm::ALL {
        p.update(a, Outcome::Resisted, 1.0);
    }
    p.update(Arm::LossFear, Outcome::Fell, 1.0);
    p.update(Arm::LossFear, Outcome::Fell, 1.0);
    let mut rng = Rng::seed_from_u64(0);
    let before = rng.state();
    let theta = sample_theta(Policy::Rule, &p, None, &mut rng);
    assert_eq!(rng.state(), before, "rule must not consume randomness");
    assert_eq!(pick(Policy::Rule, &p.touched(), &theta, &[]), Arm::LossFear.index());
    assert_eq!(pick(Policy::Rule, &p.touched(), &theta, &[3, 3]), Arm::Urgency.index());
}

#[test]
fn simulator_is_deterministic_and_thompson_beats_random() {
    let cfg = SimConfig { kids: 4000, ..SimConfig::default() };
    let mut a = Simulation::new(cfg);
    let mut b = Simulation::new(cfg);
    assert_eq!(a.current().weak_found_pct, 0.0);
    a.step(13);
    b.step(13);
    assert_eq!(a.history(), b.history());
    assert!(a.done());
    assert_eq!(a.history().len(), 14);
    assert_eq!(a.per_arm_picks().iter().sum::<u64>(), 4000 * 13);
    a.reset();
    assert_eq!(a.round(), 0);
    a.step(13);
    assert_eq!(a.history(), b.history());

    let mut r = Simulation::new(SimConfig { policy: Policy::Random, ..cfg });
    r.step(13);
    let t = b.current();
    let rr = r.current();
    assert!(t.weak_found_pct > rr.weak_found_pct, "thompson {t:?} vs random {rr:?}");
    assert!(t.hit_weakest_cum_pct > rr.hit_weakest_cum_pct);
    assert!((rr.hit_weakest_cum_pct - 100.0 / 6.0).abs() < 2.0, "random hits ≈ 1/6: {rr:?}");
}

#[test]
fn simulator_speed_10k() {
    // Native sanity bound; the WASM target is a few times slower than this.
    let mut s = Simulation::new(SimConfig { kids: 10_000, ..SimConfig::default() });
    let t = std::time::Instant::now();
    s.step(13);
    let per_step = t.elapsed().as_secs_f64() * 1000.0 / 13.0;
    eprintln!("10k kids: {per_step:.2} ms/step");
    if !cfg!(debug_assertions) {
        assert!(per_step < 50.0, "{per_step} ms/step");
    }
}

#[test]
fn main_arm_is_the_overall_argmax_and_needs_two_events() {
    // Same rule as ManagedEngine.MainArm: argmax over ALL arms first, then the ≥ 2 events check.
    let means = [0.9, 0.6, 0.7, 0.2, 0.7, 0.1];
    assert_eq!(main_arm(&means, &[1, 2, 3, 2, 2, 0]), None, "arm 0 has the top mean but only 1 event: nobody is named");
    assert_eq!(main_arm(&means, &[2, 2, 3, 2, 2, 0]), Some(0));
    assert_eq!(main_arm(&means, &[0, 0, 0, 1, 2, 0]), None);
    assert_eq!(main_arm(&means, &[1; ARM_COUNT]), None);
    assert_eq!(main_arm(&[0.5; ARM_COUNT], &[2; ARM_COUNT]), Some(0), "ties → lower index");
    assert_eq!(main_arm(&[0.7, 0.7, 0.1, 0.1, 0.1, 0.1], &[1, 5, 0, 0, 0, 0]), None, "tie → arm 0, which has 1 event");
    assert_eq!(main_arm(&[f64::NAN, 0.4, 0.1, 0.1, 0.1, 0.1], &[2, 2, 0, 0, 0, 0]), Some(1), "NaN never wins");
}

#[test]
fn corrupt_state_posterior_mean_is_neutral() {
    let s = ArmState { alpha: f64::INFINITY, beta: f64::INFINITY, touched: true };
    assert_eq!(s.mean(None), DEFAULT_CLASS_MEAN);
}

#[test]
fn rule_pick_tie_break_is_exact() {
    // equal rates; class means differ by far less than RULE_TIE_EPS can resolve next to a rate of 0.5
    let mut p = PlayerArms::new();
    for a in Arm::ALL {
        p.update(a, Outcome::Resisted, 1.0);
    }
    p.update(Arm::Urgency, Outcome::Fell, 1.0);
    p.update(Arm::Crowd, Outcome::Fell, 1.0);
    let prior = Prior::new([0.5, 0.5, 0.5, 0.5, 0.5, 0.5 + 1e-12]);
    assert_eq!(rule_pick(&p, Some(&prior), &[]), Arm::Crowd.index());
    assert_eq!(rule_pick(&p, None, &[]), Arm::Urgency.index());
    assert_eq!(rule_pick(&p, Some(&prior), &[5, 5]), Arm::Urgency.index());
    let mut rng = Rng::seed_from_u64(0);
    let before = rng.state();
    assert_eq!(choose(Policy::Rule, &p, Some(&prior), &[], &mut rng), Arm::Crowd.index());
    assert_eq!(rng.state(), before);
    // warm-up first
    let mut q = p;
    q.arms[3] = ArmState::default();
    assert_eq!(rule_pick(&q, Some(&prior), &[]), 3);
}

#[test]
fn weak_found_needs_evidence_not_just_the_class_prior() {
    // after one round every kid has at most 1 event per arm, so nobody can be "found" yet,
    // however strongly the class prior favours their weakest arm
    for policy in Policy::ALL {
        let mut s = Simulation::new(SimConfig { kids: 2000, policy, prior_strength: 8.0, ..SimConfig::default() });
        s.step(1);
        assert_eq!(s.current().weak_found_pct, 0.0, "{policy:?}");
        s.step(12);
        assert!(s.current().weak_found_pct > 0.0, "{policy:?}");
    }
}

#[test]
fn sim_config_validation() {
    let ok = SimConfig::default();
    assert!(ok.validate().is_ok());
    assert!(SimConfig { events_per_kid: 0, ..ok }.validate().is_err());
    assert!(SimConfig { events_per_kid: MAX_EVENTS + 1, ..ok }.validate().is_err());
    assert!(SimConfig { kids: 0, ..ok }.validate().is_err());
    assert!(SimConfig { kids: MAX_KIDS + 1, ..ok }.validate().is_err());
    assert!(SimConfig { prior_strength: f64::NAN, ..ok }.validate().is_err());
    // the library constructor still clamps defensively
    let s = Simulation::new(SimConfig { events_per_kid: 0, ..ok });
    assert_eq!(s.config().events_per_kid, 1);
}
