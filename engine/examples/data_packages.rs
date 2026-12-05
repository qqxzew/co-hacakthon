#![allow(clippy::needless_range_loop, clippy::too_many_arguments, clippy::excessive_precision, clippy::type_complexity)]
//! Data-package experiment behind docs/decisions.md (2026-12-05): which game signals and which policy help the
//! per-kid engine most? Run: `cargo run --release --example data_packages` (≈ 20 s).
//!
//! A synthetic class world where context, subtlety, channel, spoilers, learning,
//! world preference and outcome detail can matter (scaled by `s`: 0 = none, 0.5 = mild,
//! 1 = strong). Each package = which of those signals the engine is allowed to see.
//! Baseline = the real engine code (Beta + class prior) from engine/.

use hacek_engine::{choose, class_mean, main_arm, Arm, Outcome, PlayerArms, Policy, Prior, Rng, ARM_COUNT, PRIOR_STRENGTH};

const A: usize = ARM_COUNT;
const KIDS: usize = 30;
const CLASSES: usize = 500;
const EVENTS: usize = 13;
const PROBE_SHARE: f64 = 0.35;
const TIMEOUT_SHARE: f64 = 0.05;

const WEAKEST_DIST: [f64; A] = [0.22, 0.24, 0.10, 0.14, 0.20, 0.10];
// world preference at join: 0 hry, 1 sítě, 2 bazar
const WORLD_P: [f64; 3] = [0.40, 0.35, 0.25];
// arms: urgency, reward, authority, lossFear, friend, crowd
const AFFINITY: [[f64; A]; 3] = [
    [0.20, 0.35, 0.05, 0.05, 0.10, 0.25],
    [0.10, 0.10, 0.05, 0.20, 0.40, 0.15],
    [0.30, 0.10, 0.30, 0.20, 0.05, 0.05],
];
// population context effects (probit units), contexts: 0 winning, 1 losing (neutral = 0)
const CTX_POP: [[f64; A]; 2] = [
    [0.0, 0.5, 0.0, -0.3, 0.0, 0.3],
    [0.15, -0.2, 0.35, 0.5, 0.0, 0.0],
];
const CTX_DEV_SD: f64 = 0.25;
const SUBT: [f64; 3] = [-0.6, 0.0, 0.5]; // obvious, medium, subtle
const CHAN_POP: [f64; 5] = [0.2, 0.0, -0.1, 0.1, -0.2];
const CHAN_DEV_SD: f64 = 0.2;
const SPOIL_PER_10: f64 = -0.3; // per 10 same-arm probes in the class last round
const LEARN_FELL: f64 = -0.3;
const LEARN_ANY: f64 = -0.03;

// ---------------------------------------------------------------- math
fn erfc(x: f64) -> f64 {
    let z = x.abs();
    let t = 1.0 / (1.0 + 0.5 * z);
    let r = t * (-z * z - 1.26551223
        + t * (1.00002368 + t * (0.37409196 + t * (0.09678418 + t * (-0.18628806
        + t * (0.27886807 + t * (-1.13520398 + t * (1.48851587 + t * (-0.82215223 + t * 0.17087277))))))))).exp();
    if x >= 0.0 { r } else { 2.0 - r }
}
fn cdf(x: f64) -> f64 { 0.5 * erfc(-x / std::f64::consts::SQRT_2) }
fn pdf(x: f64) -> f64 { (-0.5 * x * x).exp() / (2.0 * std::f64::consts::PI).sqrt() }
fn inv_cdf(p: f64) -> f64 {
    // Acklam
    let a = [-3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02, 1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00];
    let b = [-5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02, 6.680131188771972e+01, -1.328068155288572e+01];
    let c = [-7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00, -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00];
    let d = [7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00, 3.754408661907416e+00];
    let pl = 0.02425;
    if p < pl {
        let q = (-2.0 * p.ln()).sqrt();
        (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1.0)
    } else if p <= 1.0 - pl {
        let q = p - 0.5;
        let r = q * q;
        (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1.0)
    } else {
        -inv_cdf(1.0 - p)
    }
}
fn pick_dist(rng: &mut Rng, d: &[f64]) -> usize {
    let u = rng.next_f64();
    let mut acc = 0.0;
    for (i, p) in d.iter().enumerate() {
        acc += p;
        if u < acc { return i; }
    }
    d.len() - 1
}

// ---------------------------------------------------------------- packages
#[derive(Clone, Copy, Default)]
struct Pkg {
    name: &'static str,
    probit: bool, // false = today's Beta engine
    ctx: bool,
    subt: bool,
    chan: bool,
    rich: bool,
    disc: bool,
    spoil: bool,
    past: bool,
    join: bool,
    timing: bool,
    no_warmup: bool,
    past_noisy: bool,
    frozen: bool, // shared params never updated in-lesson (game port)
    quiz_level: bool, // subtlety exists on quiz rounds, not on probes (game reality)
    pol: u8, // 0 Thompson, 1 Random, 2 Rule (Beta) / greedy posterior mean (new model)
}

// ---------------------------------------------------------------- world
#[derive(Clone)]
struct Kid {
    world: usize,
    weakest: usize,
    theta0: [f64; A],
    theta: [f64; A],
    ctx_dev: [[f64; A]; 2],
    chan_dev: [f64; 5],
    rank: f64,
    verify: f64,
}

fn gen_kid(rng: &mut Rng, s: f64) -> Kid {
    let world = pick_dist(rng, &WORLD_P);
    let dist: [f64; A] = core::array::from_fn(|a| (1.0 - s) * WEAKEST_DIST[a] + s * AFFINITY[world][a]);
    let weakest = pick_dist(rng, &dist);
    let theta0: [f64; A] = core::array::from_fn(|a| {
        let (lo, hi) = if a == weakest { (0.55, 0.85) } else { (0.05, 0.40) };
        inv_cdf(lo + (hi - lo) * rng.next_f64())
    });
    let ctx_dev = core::array::from_fn(|_| core::array::from_fn(|_| rng.normal() * CTX_DEV_SD * s));
    let chan_dev = core::array::from_fn(|_| rng.normal() * CHAN_DEV_SD * s);
    Kid { world, weakest, theta0, theta: theta0, ctx_dev, chan_dev, rank: rng.next_f64(), verify: 0.3 * rng.next_f64() }
}

// ---------------------------------------------------------------- probit model (online ADF, AdPredictor-style)
// shared (per class) layout
const S_THETA: usize = 0; // 6
const S_CTX: usize = 6; // 12  (a*2 + c)
const S_SUBT: usize = 18; // 2  (obvious, subtle)
const S_CHAN: usize = 20; // 5
const S_SPOIL: usize = 25; // 1
const S_WA: usize = 26; // 18 (w*6 + a)
const DS: usize = 44;
// personal layout
const P_THETA: usize = 0; // 6
const P_CTX: usize = 6; // 12
const DP: usize = 18;
const P_THETA_VAR: f64 = 0.6;
const P_CTX_VAR: f64 = 0.08;

#[derive(Clone, Copy)]
struct Feat { shared: bool, idx: usize, x: f64 }

struct Ctx { c: usize /*0 win 1 lose 2 neutral*/, l: usize, h: usize, spoil_x: f64, w: usize, probe: bool }

fn feats(p: &Pkg, a: usize, e: &Ctx, out: &mut Vec<Feat>) {
    out.clear();
    out.push(Feat { shared: true, idx: S_THETA + a, x: 1.0 });
    out.push(Feat { shared: false, idx: P_THETA + a, x: 1.0 });
    if p.join { out.push(Feat { shared: true, idx: S_WA + e.w * A + a, x: 1.0 }); }
    if p.quiz_level && !e.probe && p.subt && e.l != 1 { out.push(Feat { shared: true, idx: S_SUBT + if e.l == 0 { 0 } else { 1 }, x: 1.0 }); }
    if e.probe {
        if p.ctx && e.c < 2 {
            out.push(Feat { shared: true, idx: S_CTX + a * 2 + e.c, x: 1.0 });
            out.push(Feat { shared: false, idx: P_CTX + a * 2 + e.c, x: 1.0 });
        }
        if p.subt && !p.quiz_level && e.l != 1 { out.push(Feat { shared: true, idx: S_SUBT + if e.l == 0 { 0 } else { 1 }, x: 1.0 }); }
        if p.chan { out.push(Feat { shared: true, idx: S_CHAN + e.h, x: 1.0 }); }
        if p.spoil && e.spoil_x > 0.0 { out.push(Feat { shared: true, idx: S_SPOIL, x: e.spoil_x }); }
    }
}

struct Gauss { mu: Vec<f64>, var: Vec<f64> }

fn adf(sh: &mut Gauss, me: &mut Gauss, f: &[Feat], y: f64, omega: f64, frozen: bool) {
    let (mut m, mut s2) = (0.0, 1.0);
    for q in f {
        let g = if q.shared { &*sh } else { &*me };
        m += g.mu[q.idx] * q.x;
        s2 += g.var[q.idx] * q.x * q.x;
    }
    let sd = s2.sqrt();
    let t = y * m / sd;
    let v = pdf(t) / cdf(t).max(1e-300);
    let w = v * (v + t);
    for q in f {
        if frozen && q.shared { continue; }
        let g = if q.shared { &mut *sh } else { &mut *me };
        let vv = g.var[q.idx];
        g.mu[q.idx] += omega * y * vv * q.x / sd * v;
        g.var[q.idx] = vv * (1.0 - omega * vv * q.x * q.x / s2 * w).max(1e-3);
    }
}

fn observe(sh: &mut Gauss, me: &mut Gauss, f: &[Feat], val: f64, omega: f64, frozen: bool) {
    if val > 0.0 { adf(sh, me, f, 1.0, omega * val, frozen); }
    if val < 1.0 { adf(sh, me, f, -1.0, omega * (1.0 - val), frozen); }
}

fn mean_eta(sh: &Gauss, me: &Gauss, f: &[Feat]) -> (f64, f64) {
    let (mut m, mut v) = (0.0, 0.0);
    for q in f {
        let g = if q.shared { sh } else { me };
        m += g.mu[q.idx] * q.x;
        v += g.var[q.idx] * q.x * q.x;
    }
    (m, v)
}

// "past lessons": population estimates from an independent big sample of the same world
struct Past { theta: [f64; A], wa: [[f64; A]; 3] }
fn past_estimates(s: f64) -> Past {
    let mut rng = Rng::seed_from_u64(0xFEED);
    let n = 40_000;
    let mut sum = [0.0; A];
    let mut sw = [[0.0; A]; 3];
    let mut nw = [0.0; 3];
    for _ in 0..n {
        let k = gen_kid(&mut rng, s);
        for a in 0..A { sum[a] += k.theta0[a]; sw[k.world][a] += k.theta0[a]; }
        nw[k.world] += 1.0;
    }
    let theta: [f64; A] = core::array::from_fn(|a| sum[a] / n as f64);
    let wa = core::array::from_fn(|w| core::array::from_fn(|a| sw[w][a] / nw[w] - theta[a]));
    Past { theta, wa }
}

fn shared_prior(p: &Pkg, s: f64, past: &Past, rng: &mut Rng) -> Gauss {
    let mut g = Gauss { mu: vec![0.0; DS], var: vec![0.3; DS] };
    for a in 0..A {
        g.mu[S_THETA + a] = if p.past { past.theta[a] } else { 0.0 };
        g.var[S_THETA + a] = if p.past { 0.1 } else { 1.0 };
    }
    for i in 0..5 { g.var[S_CHAN + i] = 0.1; }
    if p.past {
        let tight = 0.02;
        for a in 0..A { for c in 0..2 { g.mu[S_CTX + a * 2 + c] = CTX_POP[c][a] * s; g.var[S_CTX + a * 2 + c] = tight; } }
        g.mu[S_SUBT] = SUBT[0] * s; g.mu[S_SUBT + 1] = SUBT[2] * s; g.var[S_SUBT] = tight; g.var[S_SUBT + 1] = tight;
        for h in 0..5 { g.mu[S_CHAN + h] = CHAN_POP[h] * s; g.var[S_CHAN + h] = tight; }
        g.mu[S_SPOIL] = SPOIL_PER_10 * s; g.var[S_SPOIL] = tight;
        for w in 0..3 { for a in 0..A { g.mu[S_WA + w * A + a] = past.wa[w][a]; g.var[S_WA + w * A + a] = tight; } }
        if p.past_noisy {
            // other schools, other years: biased estimates, honest wider variance
            for i in 0..DS { if g.var[i] < 0.2 { g.mu[i] += 0.15 * rng.normal(); g.var[i] = g.var[i].max(0.06); } }
        }
    }
    g
}

fn personal_prior() -> Gauss {
    let mut g = Gauss { mu: vec![0.0; DP], var: vec![P_CTX_VAR; DP] };
    for a in 0..A { g.var[P_THETA + a] = P_THETA_VAR; }
    g
}

// ---------------------------------------------------------------- run
#[derive(Default, Clone, Copy)]
struct Score { wf: f64, aha: f64, mae: f64, fell: f64, hit: f64, n: f64 }
impl Score {
    fn total(&self) -> f64 { 0.5 * self.wf + 0.3 * self.aha + 0.2 * self.cal() }
    fn cal(&self) -> f64 { (100.0 - 2.0 * self.mae).max(0.0) }
}

fn allowed_ok(last: &[usize], a: usize) -> bool {
    !(last.len() >= 2 && last[last.len() - 1] == a && last[last.len() - 2] == a)
}

fn run(p: &Pkg, s: f64, past: &Past, seed: u64) -> Score {
    let mut sc = Score::default();
    let (mut probes, mut fells, mut picks, mut hits) = (0.0, 0.0, 0.0, 0.0);
    let mut fbuf = Vec::with_capacity(8);
    for cls in 0..CLASSES {
        // same kids for every package (common random numbers)
        let mut wrng = Rng::seed_from_u64(seed ^ (cls as u64).wrapping_mul(0x9E3779B97F4A7C15));
        let mut kids: Vec<Kid> = (0..KIDS).map(|_| gen_kid(&mut wrng, s)).collect();
        let mut rng = Rng::seed_from_u64(seed.wrapping_add(cls as u64 * 7919 + 13));

        let mut beta: Vec<PlayerArms> = vec![PlayerArms::new(); KIDS];
        let mut sh = shared_prior(p, s, past, &mut rng);
        let mut me: Vec<Gauss> = (0..KIDS).map(|_| personal_prior()).collect();
        let mut events = vec![[0u32; A]; KIDS];
        let mut last: Vec<Vec<usize>> = vec![Vec::new(); KIDS];
        let mut aha = [false; KIDS];
        let mut spoil_prev = [0u32; A];

        for _round in 0..EVENTS {
            let prior = Prior { class_mean: class_mean(beta.iter()), strength: PRIOR_STRENGTH };
            let mut spoil_now = [0u32; A];
            if p.disc {
                for g in me.iter_mut() {
                    for i in 0..DP {
                        let cap = if i < P_CTX { P_THETA_VAR } else { P_CTX_VAR };
                        g.var[i] = (g.var[i] + 0.02 * cap / P_THETA_VAR).min(cap);
                    }
                }
            }
            for k in 0..KIDS {
                let kid = &kids[k];
                let u = rng.next_f64();
                let c = if u < 0.1 + 0.5 * kid.rank { 0 } else if u < 0.7 { 1 } else { 2 };
                let h = rng.below(5) as usize;
                let probe = rng.next_f64() < PROBE_SHARE;
                let mut e = Ctx { c, l: rng.below(3) as usize, h, spoil_x: 0.0, w: kid.world, probe };

                // ---- choose arm
                let touched: [bool; A] = core::array::from_fn(|a| events[k][a] > 0);
                let a = if !p.probit {
                    choose([Policy::Thompson, Policy::Random, Policy::Rule][p.pol as usize], &beta[k], Some(&prior), &last[k], &mut rng)
                } else {
                    let warm = if p.no_warmup || p.pol == 1 { None } else { (0..A).find(|&a| !touched[a] && allowed_ok(&last[k], a)) };
                    match warm {
                        Some(a) => a,
                        None => {
                            // one joint Thompson draw of every parameter
                            let z = match p.pol { 2 => 0.0, 3 => 0.5, 4 => 0.25, _ => 1.0 };
                            let ssh: Vec<f64> = (0..DS).map(|i| sh.mu[i] + z * sh.var[i].sqrt() * rng.normal()).collect();
                            let sme: Vec<f64> = (0..DP).map(|i| me[k].mu[i] + z * me[k].var[i].sqrt() * rng.normal()).collect();
                            let mut best = (usize::MAX, f64::NEG_INFINITY);
                            for a in 0..A {
                                if !allowed_ok(&last[k], a) { continue; }
                                let mut ee = Ctx { l: 1, spoil_x: spoil_prev[a] as f64 / 10.0, ..e };
                                ee.c = e.c;
                                feats(p, a, &ee, &mut fbuf);
                                let mut eta: f64 = fbuf.iter().map(|q| q.x * if q.shared { ssh[q.idx] } else { sme[q.idx] }).sum();
                                if p.pol == 1 { eta = rng.next_f64(); }
                                if eta > best.1 { best = (a, eta); }
                            }
                            best.0
                        }
                    }
                };
                e.spoil_x = spoil_prev[a] as f64 / 10.0;
                // engine picks subtlety: aim for P(fall) ≈ 0.6 on the chosen arm
                if p.probit && p.subt && (probe != p.quiz_level) {
                    let mut best = (1, f64::INFINITY);
                    for l in 0..3 {
                        let ee = Ctx { l, ..e };
                        feats(p, a, &ee, &mut fbuf);
                        let (m, v) = mean_eta(&sh, &me[k], &fbuf);
                        let d = (cdf(m / (1.0 + v).sqrt()) - 0.6).abs();
                        if d < best.1 { best = (l, d); }
                    }
                    e.l = best.0;
                }

                // ---- world response
                let kid = &mut kids[k];
                let mut eta = kid.theta[a];
                if probe {
                    if c < 2 { eta += s * CTX_POP[c][a] + kid.ctx_dev[c][a]; }
                    if !p.quiz_level { eta += s * SUBT[e.l]; }
                    eta += s * CHAN_POP[h] + kid.chan_dev[h];
                    eta += s * SPOIL_PER_10 * spoil_prev[a] as f64 / 10.0;
                    spoil_now[a] += 1;
                }
                if !probe && p.quiz_level { eta += s * SUBT[e.l]; }
                let pf = cdf(eta);
                last[k].push(a);
                picks += 1.0;
                if a == kid.weakest { hits += 1.0; }
                if rng.next_f64() < TIMEOUT_SHARE { continue; }
                let fell = rng.next_f64() < pf;
                let lerp = |base: f64, informative: f64| (base + s * (informative - base)).clamp(0.0, 1.0);
                let (mut partial, mut opened, mut verified) = (false, false, false);
                if !fell {
                    if rng.next_f64() < lerp(0.10, 0.4 * pf) { partial = true; }
                    else if rng.next_f64() < kid.verify { verified = true; }
                    else if rng.next_f64() < lerp(0.3, 0.15 + 0.6 * pf) { opened = true; }
                }
                let fast = rng.next_f64() < if fell { lerp(0.3, 0.75) } else { lerp(0.3, 0.15 + 0.6 * pf) };
                let _ = verified;

                // ---- engine observes
                let omega = if probe { 1.0 } else { 0.5 };
                let mut val = if fell { 1.0 } else if partial { 0.5 } else { 0.0 };
                if p.rich && opened { val = 0.25; }
                if p.timing {
                    if fell && !fast { val = 0.85; }
                    if !fell && fast { val = (val + 0.2f64).min(0.6); }
                }
                if !p.probit {
                    let o = if fell { Outcome::Fell } else if partial { Outcome::Partial } else { Outcome::Resisted };
                    beta[k].update(Arm::ALL[a], o, omega);
                } else {
                    feats(p, a, &e, &mut fbuf);
                    observe(&mut sh, &mut me[k], &fbuf, val, omega, p.frozen);
                }
                events[k][a] += 1;

                if probe {
                    probes += 1.0;
                    if fell { fells += 1.0; if a == kid.weakest { aha[k] = true; } }
                }
                // world: kids learn a little during the lesson
                if probe {
                    for t in kid.theta.iter_mut() { *t += s * LEARN_ANY; }
                    if fell { kid.theta[a] += s * LEARN_FELL; }
                }
            }
            spoil_prev = spoil_now;
        }

        // ---- end-of-lesson scoring
        let prior = Prior { class_mean: class_mean(beta.iter()), strength: PRIOR_STRENGTH };
        for k in 0..KIDS {
            let kid = &kids[k];
            let pred: [f64; A] = if !p.probit {
                beta[k].posterior_means(Some(&prior))
            } else {
                core::array::from_fn(|a| {
                    let e = Ctx { c: 2, l: 1, h: 0, spoil_x: 0.0, w: kid.world, probe: false };
                    feats(p, a, &e, &mut fbuf);
                    let (m, v) = mean_eta(&sh, &me[k], &fbuf);
                    cdf(m / (1.0 + v).sqrt())
                })
            };
            if main_arm(&pred, &events[k]) == Some(kid.weakest) { sc.wf += 1.0; }
            if aha[k] { sc.aha += 1.0; }
            sc.mae += (0..A).map(|a| (pred[a] - cdf(kid.theta0[a])).abs()).sum::<f64>() / A as f64;
            sc.n += 1.0;
        }
    }
    let n = sc.n;
    Score { wf: 100.0 * sc.wf / n, aha: 100.0 * sc.aha / n, mae: 100.0 * sc.mae / n, fell: 100.0 * fells / probes, hit: 100.0 * hits / picks, n }
}

fn main() {
    let base = Pkg { probit: true, ..Default::default() };
    let all = Pkg { ctx: true, subt: true, chan: true, rich: true, disc: true, spoil: true, past: true, join: true, ..base };
    let lean = Pkg { subt: true, past: true, join: true, ..base };
    let pkgs: Vec<Pkg> = vec![
        Pkg { name: "today · Random", pol: 1, ..Default::default() },
        Pkg { name: "today · Thompson", ..Default::default() },
        Pkg { name: "today · Rule", pol: 2, ..Default::default() },
        Pkg { name: "LEAN · Thompson", ..lean },
        Pkg { name: "LEAN · Rule", pol: 2, ..lean },
        Pkg { name: "ALL · Rule", pol: 2, ..all },
        Pkg { name: "game: today · Rule", pol: 2, quiz_level: true, ..Default::default() },
        Pkg { name: "game: LEAN port, good prior", pol: 2, frozen: true, quiz_level: true, ..lean },
        Pkg { name: "game: LEAN port, noisy prior", pol: 2, frozen: true, past_noisy: true, quiz_level: true, ..lean },
        Pkg { name: "game: LEAN port, no prior", pol: 2, frozen: true, quiz_level: true, past: false, ..lean },
    ];
    let worlds = [("null", 0.0), ("mild", 0.5), ("strong", 1.0)];
    let pasts: Vec<Past> = worlds.iter().map(|w| past_estimates(w.1)).collect();
    let seeds = [42u64, 7, 1234, 99];
    println!("{:<26} | {:>11} {:>11} {:>11} | mild: {:>5} {:>5} {:>5} {:>5} {:>5}", "package", "null", "mild", "strong", "WF", "AHA", "MAE", "fell", "hit");
    for p in &pkgs {
        let mut cells = Vec::new();
        let mut mild = Score::default();
        for (wi, (w, past)) in worlds.iter().zip(&pasts).enumerate() {
            let r: Vec<Score> = seeds.iter().map(|&sd| run(p, w.1, past, sd)).collect();
            let t: Vec<f64> = r.iter().map(|x| x.total()).collect();
            let m = t.iter().sum::<f64>() / t.len() as f64;
            let sdv = (t.iter().map(|x| (x - m).powi(2)).sum::<f64>() / (t.len() - 1) as f64).sqrt() / (t.len() as f64).sqrt();
            cells.push(format!("{:>5.1}±{:<4.1}", m, sdv));
            if wi == 1 {
                let n = r.len() as f64;
                mild = Score { wf: r.iter().map(|x| x.wf).sum::<f64>() / n, aha: r.iter().map(|x| x.aha).sum::<f64>() / n, mae: r.iter().map(|x| x.mae).sum::<f64>() / n, fell: r.iter().map(|x| x.fell).sum::<f64>() / n, hit: r.iter().map(|x| x.hit).sum::<f64>() / n, n: 0.0 };
            }
        }
        println!("{:<26} | {} {} {} | {:>11.1} {:>5.1} {:>5.1} {:>5.1} {:>5.1}", p.name, cells[0], cells[1], cells[2], mild.wf, mild.aha, mild.mae, mild.fell, mild.hit);
    }
}
