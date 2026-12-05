//! Offline simulator: Thompson vs random vs rule on a synthetic class.
//!
//! ```text
//! sim --kids 100000 --events 13 --policy all --seed 42 --out out/sim.csv --png out/sim.png
//! sim --tune                       # grid over the prior strength S (α0 = 1 + S·m), both class-mean variants
//! sim --pooled ...                 # experiment: class mean = pooled Σw·s/Σw (not what the API runs)
//! ```
//! CSV (stdout unless --out): policy,event,weak_found_pct,hit_weakest_pct,hit_weakest_cum_pct,fell_pct
//! The PNG needs the `chart` feature and a TTF font (--font, default DejaVu Sans).

use hacek_engine::sim::{RoundStats, SimConfig, Simulation};
use hacek_engine::{Policy, PRIOR_STRENGTH};
use std::io::Write;
use std::process::ExitCode;

struct Args {
    kids: u32,
    events: u32,
    policies: Vec<Policy>,
    seed: u64,
    out: Option<String>,
    png: Option<String>,
    font: String,
    prior_strength: f64,
    class_prior: bool,
    pooled: bool,
    tune: bool,
}

const USAGE: &str = "usage: sim [--kids N] [--events N] [--policy thompson|random|rule|all] [--seed N]
           [--out FILE.csv] [--png FILE.png] [--font FILE.ttf] [--prior-strength S] [--no-class-prior] [--pooled] [--tune]";

fn parse() -> Result<Args, String> {
    let mut a = Args {
        kids: 100_000,
        events: 13,
        policies: Policy::ALL.to_vec(),
        seed: 42,
        out: None,
        png: None,
        font: "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf".into(),
        prior_strength: PRIOR_STRENGTH,
        class_prior: true,
        pooled: false,
        tune: false,
    };
    let mut it = std::env::args().skip(1);
    while let Some(flag) = it.next() {
        let mut val = || it.next().ok_or_else(|| format!("missing value for {flag}"));
        match flag.as_str() {
            "--kids" => a.kids = val()?.parse().map_err(|e| format!("--kids: {e}"))?,
            "--events" => a.events = val()?.parse().map_err(|e| format!("--events: {e}"))?,
            "--seed" => a.seed = val()?.parse().map_err(|e| format!("--seed: {e}"))?,
            "--policy" => {
                let v = val()?;
                a.policies = if v == "all" {
                    Policy::ALL.to_vec()
                } else {
                    vec![Policy::from_name(&v).ok_or(format!("unknown policy {v}"))?]
                }
            }
            "--out" => a.out = Some(val()?),
            "--png" => a.png = Some(val()?),
            "--font" => a.font = val()?,
            "--prior-strength" => {
                a.prior_strength = val()?.parse().map_err(|e| format!("--prior-strength: {e}"))?
            }
            "--no-class-prior" => a.class_prior = false,
            "--pooled" => a.pooled = true,
            "--tune" => a.tune = true,
            "-h" | "--help" => return Err(USAGE.into()),
            other => return Err(format!("unknown flag {other}\n{USAGE}")),
        }
    }
    Ok(a)
}

fn config(a: &Args, policy: Policy, prior_strength: f64, pooled: bool) -> SimConfig {
    SimConfig {
        kids: a.kids,
        policy,
        seed: a.seed,
        events_per_kid: a.events,
        class_prior: a.class_prior,
        prior_strength,
        pooled_class_mean: pooled,
    }
}

fn run(cfg: SimConfig) -> Vec<RoundStats> {
    let mut sim = Simulation::new(cfg);
    sim.step(cfg.events_per_kid);
    sim.history().to_vec()
}

fn last(h: &[RoundStats]) -> RoundStats {
    h.last().copied().unwrap_or_default()
}

fn main() -> ExitCode {
    let a = match parse() {
        Ok(a) => a,
        Err(e) => {
            eprintln!("{e}");
            return ExitCode::from(2);
        }
    };

    if let Err(e) = config(&a, Policy::Thompson, a.prior_strength, a.pooled).validate() {
        eprintln!("{e}");
        return ExitCode::from(2);
    }

    if a.tune {
        // S = 0 is the same as no class prior.
        println!("# kids={} events={} seed={}  (weakFound = mainTrick is the true weakest arm)", a.kids, a.events, a.seed);
        println!("S\tthompson weakFound% (m=posterior | m=pooled)\thitWeakestCum% (posterior | pooled)");
        for s in [0.0, 0.5, 1.0, 2.0, 4.0, 8.0] {
            let p = last(&run(config(&a, Policy::Thompson, s, false)));
            let q = last(&run(config(&a, Policy::Thompson, s, true)));
            println!(
                "{s}\t{:.2} | {:.2}\t{:.2} | {:.2}",
                p.weak_found_pct, q.weak_found_pct, p.hit_weakest_cum_pct, q.hit_weakest_cum_pct
            );
        }
        for p in [Policy::Rule, Policy::Random] {
            let r = last(&run(config(&a, p, PRIOR_STRENGTH, false)));
            println!("# {} (S={PRIOR_STRENGTH}): weakFound {:.2}, hitWeakestCum {:.2}", p.name(), r.weak_found_pct, r.hit_weakest_cum_pct);
        }
        return ExitCode::SUCCESS;
    }

    let mut results: Vec<(Policy, Vec<RoundStats>)> = Vec::new();
    for &p in &a.policies {
        let t = std::time::Instant::now();
        let h = run(config(&a, p, a.prior_strength, a.pooled));
        let fin = last(&h);
        eprintln!(
            "{:<8} kids={} events={} weakFound={:.1}% hitWeakestCum={:.1}% ({} ms)",
            p.name(),
            a.kids,
            a.events,
            fin.weak_found_pct,
            fin.hit_weakest_cum_pct,
            t.elapsed().as_millis()
        );
        results.push((p, h));
    }

    let mut csv = String::from("policy,event,weak_found_pct,hit_weakest_pct,hit_weakest_cum_pct,fell_pct\n");
    for (p, h) in &results {
        for r in h {
            csv.push_str(&format!(
                "{},{},{:.3},{:.3},{:.3},{:.3}\n",
                p.name(),
                r.round,
                r.weak_found_pct,
                r.hit_weakest_pct,
                r.hit_weakest_cum_pct,
                r.fell_pct
            ));
        }
    }
    let wrote = match &a.out {
        Some(path) => std::fs::write(path, &csv).map_err(|e| format!("{path}: {e}")),
        None => std::io::stdout().write_all(csv.as_bytes()).map_err(|e| e.to_string()),
    };
    if let Err(e) = wrote {
        eprintln!("cannot write CSV: {e}");
        return ExitCode::FAILURE;
    }

    if let Some(path) = &a.png {
        if let Err(e) = chart::draw(path, &a.font, a.kids, a.events, &results) {
            eprintln!("cannot write PNG: {e}");
            return ExitCode::FAILURE;
        }
        eprintln!("chart → {path}");
    }
    ExitCode::SUCCESS
}

#[cfg(not(feature = "chart"))]
mod chart {
    use super::*;
    pub fn draw(_: &str, _: &str, _: u32, _: u32, _: &[(Policy, Vec<RoundStats>)]) -> Result<(), String> {
        Err("built without the `chart` feature (cargo run --release --features chart --bin sim)".into())
    }
}

#[cfg(feature = "chart")]
mod chart {
    use super::*;
    use plotters::prelude::*;
    use plotters::style::{register_font, FontStyle};

    // Reference categorical palette, first three slots (validated all-pairs, light surface).
    const BLUE: RGBColor = RGBColor(0x25, 0x7d, 0xe0);
    const ORANGE: RGBColor = RGBColor(0xf4, 0x72, 0x30);
    const AQUA: RGBColor = RGBColor(0x00, 0xb8, 0x94);
    const TEXT: RGBColor = RGBColor(0x19, 0x19, 0x19);
    const TEXT2: RGBColor = RGBColor(0x66, 0x66, 0x66);
    const GRID: RGBColor = RGBColor(0xe6, 0xe6, 0xe6);

    fn style(p: Policy) -> (RGBColor, &'static str) {
        match p {
            Policy::Thompson => (BLUE, "Thompson sampling"),
            Policy::Rule => (ORANGE, "Pevné pravidlo"),
            Policy::Random => (AQUA, "Náhodně"),
        }
    }

    /// 100000 → "100 000" (Czech digit grouping, non-breaking space).
    fn thousands(n: u32) -> String {
        let d = n.to_string();
        let mut out = String::new();
        for (i, c) in d.chars().enumerate() {
            if i > 0 && (d.len() - i) % 3 == 0 {
                out.push('\u{00A0}');
            }
            out.push(c);
        }
        out
    }

    pub fn draw(path: &str, font: &str, kids: u32, events: u32, results: &[(Policy, Vec<RoundStats>)]) -> Result<(), String> {
        let bytes = std::fs::read(font).map_err(|e| format!("font {font}: {e}"))?;
        let bytes: &'static [u8] = Box::leak(bytes.into_boxed_slice());
        register_font("sans-serif", FontStyle::Normal, bytes).map_err(|_| format!("invalid font {font}"))?;

        let root = BitMapBackend::new(path, (1200, 720)).into_drawing_area();
        root.fill(&WHITE).map_err(|e| e.to_string())?;
        let (top, body) = root.split_vertically(96);
        top.draw(&Text::new(
            "Kolik dětí má správně nalezený nejslabší trik",
            (40, 22),
            ("sans-serif", 34).into_font().color(&TEXT),
        ))
        .map_err(|e| e.to_string())?;
        top.draw(&Text::new(
            format!("Simulace: {} dětí, {events} událostí na dítě, stejný Rust engine jako ve hře", thousands(kids)),
            (40, 64),
            ("sans-serif", 20).into_font().color(&TEXT2),
        ))
        .map_err(|e| e.to_string())?;

        let mut chart = ChartBuilder::on(&body)
            .margin_left(24)
            .margin_right(290)
            .margin_bottom(20)
            .x_label_area_size(56)
            .y_label_area_size(72)
            .build_cartesian_2d(0f64..events as f64, 0f64..100f64)
            .map_err(|e| e.to_string())?;
        chart
            .configure_mesh()
            .disable_x_mesh()
            .light_line_style(WHITE)
            .bold_line_style(GRID)
            .axis_style(TEXT2)
            .x_labels(events as usize + 1)
            .y_labels(6)
            .x_label_formatter(&|x| format!("{x:.0}"))
            .y_label_formatter(&|y| format!("{y:.0} %"))
            .x_desc("událost (kolo)")
            .y_desc("dětí s nalezeným trikem")
            .label_style(("sans-serif", 18).into_font().color(&TEXT2))
            .axis_desc_style(("sans-serif", 18).into_font().color(&TEXT2))
            .draw()
            .map_err(|e| e.to_string())?;

        for (p, h) in results {
            let (color, label) = style(*p);
            let pts: Vec<(f64, f64)> = h.iter().map(|r| (r.round as f64, r.weak_found_pct)).collect();
            chart
                .draw_series(LineSeries::new(pts.clone(), color.stroke_width(3)))
                .map_err(|e| e.to_string())?;
            chart
                .draw_series(pts.iter().map(|&(x, y)| Circle::new((x, y), 5, color.filled())))
                .map_err(|e| e.to_string())?;
            // Direct label at the line end, in text ink (identity comes from the marker beside it); no legend.
            if let Some(&(x, y)) = pts.last() {
                chart
                    .draw_series(std::iter::once(
                        EmptyElement::at((x, y))
                            + Circle::new((0, 0), 6, color.filled())
                            + Text::new(
                                format!("{label}: {y:.0} %"),
                                (14, -10),
                                ("sans-serif", 19).into_font().color(&TEXT),
                            ),
                    ))
                    .map_err(|e| e.to_string())?;
            }
        }
        root.present().map_err(|e| e.to_string())?;
        Ok(())
    }
}
