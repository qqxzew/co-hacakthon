//! Runs contracts/fixtures/engine-golden.json (shared with the managed C# engine) and the
//! proposed additions in tests/fixtures/engine-golden-proposed.json (warm-up vs no-3×, rule policy).

use hacek_engine::{
    main_arm, pick, rule_pick, sample_theta, Arm, ArmState, Outcome, PlayerArms, Policy, Prior, Rng, ARM_COUNT,
    ARM_NAMES,
};
use serde_json::Value;

fn load(rel: &str) -> Value {
    let path = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join(rel);
    let text = std::fs::read_to_string(&path).unwrap_or_else(|e| panic!("{}: {e}", path.display()));
    serde_json::from_str(&text).expect("valid JSON")
}

fn fixture() -> Value {
    load("../contracts/fixtures/engine-golden.json")
}

/// The contract fixture plus the proposed cases.
fn all_fixtures() -> [Value; 2] {
    [fixture(), load("tests/fixtures/engine-golden-proposed.json")]
}

fn cases<'a>(f: &'a Value, key: &str) -> &'a [Value] {
    f.get(key).and_then(Value::as_array).map_or(&[], Vec::as_slice)
}

fn f6(v: &Value) -> [f64; ARM_COUNT] {
    core::array::from_fn(|i| v[i].as_f64().unwrap())
}

fn b6(v: &Value) -> [bool; ARM_COUNT] {
    core::array::from_fn(|i| v[i].as_bool().unwrap())
}

fn last_picks(case: &Value) -> Vec<usize> {
    case["lastPicks"].as_array().unwrap().iter().map(|v| arm(v).index()).collect()
}

fn arm(v: &Value) -> Arm {
    Arm::from_name(v.as_str().unwrap()).unwrap_or_else(|| panic!("unknown arm {v}"))
}

#[test]
fn arm_order_matches() {
    let f = fixture();
    let order: Vec<&str> = f["armOrder"].as_array().unwrap().iter().map(|v| v.as_str().unwrap()).collect();
    assert_eq!(order, ARM_NAMES);
}

#[test]
fn outcome_values_match() {
    let f = fixture();
    for (name, v) in f["outcomeValue"].as_object().unwrap() {
        let o = Outcome::from_name(name).unwrap_or_else(|| panic!("unknown outcome {name}"));
        assert_eq!(o.value(), v.as_f64(), "outcome {name}");
    }
}

#[test]
fn updates() {
    let f = fixture();
    let u = &f["updates"];
    let mut p = PlayerArms::new();
    for a in p.arms.iter_mut() {
        a.alpha = u["start"]["alpha"].as_f64().unwrap();
        a.beta = u["start"]["beta"].as_f64().unwrap();
    }
    for s in u["steps"].as_array().unwrap() {
        let o = Outcome::from_name(s["outcome"].as_str().unwrap()).unwrap();
        p.update(arm(&s["arm"]), o, s["weight"].as_f64().unwrap());
    }
    for (name, e) in u["expected"].as_object().unwrap() {
        let st = p.arms[Arm::from_name(name).unwrap().index()];
        assert!((st.alpha - e["alpha"].as_f64().unwrap()).abs() < 1e-12, "{name} alpha {}", st.alpha);
        assert!((st.beta - e["beta"].as_f64().unwrap()).abs() < 1e-12, "{name} beta {}", st.beta);
        assert_eq!(st.touched, e["touched"].as_bool().unwrap(), "{name} touched");
    }
}

#[test]
fn picks() {
    for f in all_fixtures() {
        for case in cases(&f, "picks") {
            let name = case["name"].as_str().unwrap();
            let got = pick(Policy::Thompson, &b6(&case["touched"]), &f6(&case["theta"]), &last_picks(case));
            assert_eq!(ARM_NAMES[got], case["expected"].as_str().unwrap(), "case: {name}");
        }
    }
}

#[test]
fn rule_picks() {
    for f in all_fixtures() {
        for case in cases(&f, "rulePicks") {
            let name = case["name"].as_str().unwrap();
            let (a, b, t) = (f6(&case["alpha"]), f6(&case["beta"]), b6(&case["touched"]));
            let p = PlayerArms { arms: core::array::from_fn(|i| ArmState { alpha: a[i], beta: b[i], touched: t[i] }) };
            let prior = case["classMean"].as_array().map(|_| Prior::new(f6(&case["classMean"])));
            let theta = sample_theta(Policy::Rule, &p, prior.as_ref(), &mut Rng::seed_from_u64(0));
            let got = pick(Policy::Rule, &t, &theta, &last_picks(case));
            assert_eq!(ARM_NAMES[got], case["expected"].as_str().unwrap(), "case: {name}");
            let exact = rule_pick(&p, prior.as_ref(), &last_picks(case));
            assert_eq!(ARM_NAMES[exact], case["expected"].as_str().unwrap(), "rule_pick case: {name}");
        }
    }
}

fn i6(v: &Value) -> [u32; ARM_COUNT] {
    core::array::from_fn(|i| v[i].as_u64().unwrap() as u32)
}

/// `mainArms` cases (proposed): reveal mainTrick from alpha/beta/events and the class mean (null = neutral 0.5,
/// which is what the managed engine applies when there is no class).
#[test]
fn main_arms() {
    for f in all_fixtures() {
        for case in cases(&f, "mainArms") {
            let name = case["name"].as_str().unwrap();
            let (a, b) = (f6(&case["alpha"]), f6(&case["beta"]));
            let p = PlayerArms { arms: core::array::from_fn(|i| ArmState { alpha: a[i], beta: b[i], touched: true }) };
            let m = case["classMean"].as_array().map_or([0.5; ARM_COUNT], |_| f6(&case["classMean"]));
            let got = main_arm(&p.posterior_means(Some(&Prior::new(m))), &i6(&case["events"]));
            assert_eq!(got.map(|i| ARM_NAMES[i]), case["expected"].as_str(), "case: {name}");
        }
    }
}

#[cfg(feature = "ffi")]
#[test]
fn picks_via_ffi() {
    use hacek_engine::ffi::{hacek_pick, hacek_rule_pick, hacek_sample, HACEK_OK};
    let to_i32 = |case: &Value| -> Vec<i32> { last_picks(case).iter().map(|&i| i as i32).collect() };
    let to_u8 = |case: &Value| -> [u8; ARM_COUNT] { b6(&case["touched"]).map(u8::from) };
    for f in all_fixtures() {
        for case in cases(&f, "picks") {
            let (touched, theta, last) = (to_u8(case), f6(&case["theta"]), to_i32(case));
            let got = unsafe { hacek_pick(touched.as_ptr(), theta.as_ptr(), last.as_ptr(), last.len() as i32, 0) };
            assert_eq!(ARM_NAMES[got as usize], case["expected"].as_str().unwrap());
        }
        for case in cases(&f, "rulePicks") {
            let name = case["name"].as_str().unwrap();
            let (a, b, touched, last) = (f6(&case["alpha"]), f6(&case["beta"]), to_u8(case), to_i32(case));
            let m = case["classMean"].as_array().map(|_| f6(&case["classMean"]));
            let m_ptr = m.as_ref().map_or(core::ptr::null(), |m| m.as_ptr());
            let mut st = Rng::seed_from_u64(0).state();
            let mut theta = [0f64; ARM_COUNT];
            let rc = unsafe { hacek_sample(a.as_ptr(), b.as_ptr(), m_ptr, 2, st.as_mut_ptr(), theta.as_mut_ptr()) };
            assert_eq!(rc, HACEK_OK, "case: {name}");
            let got = unsafe { hacek_pick(touched.as_ptr(), theta.as_ptr(), last.as_ptr(), last.len() as i32, 2) };
            assert_eq!(ARM_NAMES[got as usize], case["expected"].as_str().unwrap(), "case: {name}");
            let exact = unsafe {
                hacek_rule_pick(a.as_ptr(), b.as_ptr(), touched.as_ptr(), m_ptr, last.as_ptr(), last.len() as i32)
            };
            assert_eq!(ARM_NAMES[exact as usize], case["expected"].as_str().unwrap(), "rule_pick case: {name}");
        }
    }
}
