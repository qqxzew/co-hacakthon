# engine/: Thompson-sampling engine (Rust)

The per-player bandit that aims the hidden probes and personal rounds at each kid's weakest trick.
One crate, two targets (see `docs/stack.md`):

| Target | Feature | Output | Used by |
|---|---|---|---|
| native library | `ffi` | `libhacek_engine.so` (C ABI) | `api/` via P/Invoke (`Engine__Native=true`) |
| WebAssembly | `wasm` | `engine/pkg/` (wasm-pack, `--target web`) | `web/` `/jak-to-funguje` via the `$engine` alias |
| CLI simulator | `chart` (optional, PNG only) | `out/sim.csv`, `out/sim.png` | tuning; static fallback image for the web page |

Spec: `api/CLAUDE.md` § Engine and § `engine/`. Golden fixture: `contracts/fixtures/engine-golden.json`
(must pass here and in the managed `Hacek.Engine`). Input is discrete outcomes only: no timing, no coordinates.

```
Cargo.toml          crate-type = ["cdylib", "rlib"]; features ffi, wasm, chart; no runtime deps in the core
src/lib.rs          arms, outcomes, Beta update, class prior, pick (pure, given θ), sampling, policies, level
src/rng.rs          xoshiro256** + splitmix64 seeding, Box–Muller normal, Marsaglia–Tsang gamma, Beta via 2 gammas
src/sim.rs          synthetic-class simulator (shared by wasm.rs and bin/sim.rs)
src/ffi.rs          extern "C" API (feature ffi)
src/wasm.rs         wasm-bindgen Simulator (feature wasm)
src/bin/sim.rs      CLI simulator → CSV + PNG
tests/golden.rs     engine-golden.json + tests/fixtures/engine-golden-proposed.json (updates, picks, rule picks; also via the C ABI)
tests/fixtures/     engine-golden-proposed.json: cases proposed for the contract fixture (see § Alignment with Hacek.Engine)
tests/core.rs       PRNG determinism, sampler moments, no-3×, rule policy, simulator sanity + speed
tests/ffi.rs        C ABI round-trip through the rlib
docker/dev.Dockerfile  build image (Rust stable, wasm32 target, wasm-pack, DejaVu font for the chart)
out/                committed simulator output (sim.csv, sim.png)
```

## Build and test (Docker, no Rust on the host)

Bridge networking is broken on the team's host, so everything runs with `--network host`. Run from the repo root.

```bash
# 1. build image (once)
docker build --network host -t hacek-engine-dev -f engine/docker/dev.Dockerfile engine/docker

# 2. helper: run a command in engine/ as the host user (files stay yours; cargo cache + target in named volumes)
engine_run() {
  docker run --rm --network host --user "$(id -u):$(id -g)" \
    -v "$PWD/engine:/src/engine" -v "$PWD/contracts:/src/contracts:ro" \
    -v hacek-cargo-registry:/usr/local/cargo/registry -v hacek-engine-target:/target \
    -w /src/engine hacek-engine-dev bash -c "$1"
}

# 3. tests + lint
engine_run 'cargo test --all-features && cargo test && cargo clippy --all-features --all-targets -- -D warnings'

# 4. native lib for the API → /target/release/libhacek_engine.so (inside the target volume)
engine_run 'cargo build --release --features ffi && nm -D --defined-only /target/release/libhacek_engine.so | grep hacek_'

# 5. WASM for the web → engine/pkg/   (wasm-pack options must come BEFORE --features)
engine_run 'wasm-pack build --target web --out-dir pkg --features wasm'

# 6. simulator → engine/out/sim.csv + engine/out/sim.png
engine_run 'cargo run --release --features chart --bin sim -- --kids 100000 --events 13 --seed 42 --out out/sim.csv --png out/sim.png'
engine_run 'cargo run --release --bin sim -- --tune'      # prior-strength grid, both class-mean variants (+ rule, random)
```

`CARGO_TARGET_DIR=/target` in the image, so to copy the `.so` out of the volume (e.g. in the API Dockerfile, use a
`rust:1-bookworm` stage instead): `engine_run 'cargo build --release --features ffi && cp /target/release/libhacek_engine.so /src/engine/out/'`
(don't commit it). `engine/pkg/` and `engine/target/` are gitignored.

Note: `api/CLAUDE.md` writes `wasm-pack build --target web --features wasm --out-dir pkg`. With wasm-pack 0.15 everything
after `--features` is passed to cargo, so `--out-dir` must come first, as above.

## Model

- **Arms** (index = C ABI arm code): `0 urgency, 1 reward, 2 authority, 3 lossFear, 4 friend, 5 crowd`.
- **Outcome** (code, s): `0 FELL 1.0 · 1 PARTIAL 0.5 · 2 RESISTED 0.0 · 3 VERIFIED 0.0 · 4 TIMEOUT → no update`.
- **Weights:** probe 1.0, quiz 0.5. **Update:** `α += w·s; β += w·(1−s); touched = true` (timeout: nothing changes).
- **Stored state** starts at Beta(1, 1) per arm and holds evidence only. The class prior is applied on read:
  `α_eff = α + 2·m`, `β_eff = β + 2·(1−m)`, which is exactly prior `α0 = 1 + 2m, β0 = 1 + 2(1−m)` plus the player's evidence.
- **Class mean m** per arm: mean of raw posterior means `α/(α+β)` over players who touched that arm; 0.5 if nobody did
  (same as `ClassStats.Mean`). This includes each player's Beta(1,1) start, so m is pulled toward 0.5 (true class mean
  P(fall) in the simulator ≈ 0.3). The pooled alternative Σw·s/Σw was measured (`sim --pooled`): +0.4 points, not adopted.
- **Pick** (pure, sampling is separate): allowed = not the arm of the last two picks if they are equal (no 3× in a row);
  1. warm-up (Thompson, Rule): first untouched **allowed** arm in arm order (an arm picked twice with two timeouts
     stays untouched but is skipped once, so the no-3× rule always holds);
  2. else argmax θ over allowed arms; ties and NaN → lower index.
- **Sampling** (θ for all 6 arms at once):
  - Thompson: `θ_i ~ Beta(α_eff, β_eff)`;
  - Random: `θ_i ~ U(0,1)`, and **no warm-up** (baseline only);
  - Rule (human-defined tree, AI-Act fallback, deterministic, `rule_pick` / `hacek_rule_pick`): warm-up, then the allowed
    arm with the highest observed weighted fall rate `(α−1)/((α−1)+(β−1))` (0 without evidence); exact ties → higher class
    mean m (0.5 without a class) → lower index, compared lexicographically like `RulePolicy`. `sample_theta`/`hacek_sample`
    with policy 2 still return `rate + 1e-9·m` for callers that want a θ vector; that ε tie-break is approximate.
- **Level** from `p̄` = mean over arms of the posterior mean (with class prior if given): `p̄ ≥ 0.6 → 1`, `p̄ < 0.4 → 3`, else 2.
  A non-finite posterior mean (corrupt state) counts as 0.5, like `ManagedEngine.PosteriorMean`.
- **Main trick** (reveal `mainTrick`, `main_arm`): argmax of the posterior mean over **all** arms (ties → lower index),
  named only if that arm has ≥ 2 non-timeout events, else none (same as `ManagedEngine.MainArm`; a weaker but
  better-supported arm is never named instead).
- ClassBandit (one Beta set per class) is managed-only: it is Thompson over pooled class evidence. The same
  `hacek_sample`(policy 0)/`hacek_pick`(policy 0) calls work on the pooled α/β, but `hacek_pick` applies per-player
  warm-up from `touched`, and ClassBandit has none: pass **all-ones `touched`** (and the player's own `last_picks`).

### Constants

| Constant | Value | Rust | `Hacek.Engine` |
|---|---|---|---|
| start α, β | 1.0, 1.0 | `START_ALPHA`, `START_BETA` | `EngineConfig.PriorAlpha/PriorBeta` |
| prior strength S | 2.0 | `PRIOR_STRENGTH` | `EngineConfig.PriorStrength` |
| default class mean | 0.5 | `DEFAULT_CLASS_MEAN` | `ClassStats.Neutral` |
| weights | probe 1.0, quiz 0.5 | `WEIGHT_PROBE`, `WEIGHT_QUIZ` | `EngineConstants.ProbeWeight/QuizWeight` |
| max same arm in a row | 2 | `MAX_SAME_IN_A_ROW` | `EngineConstants.MaxSameArmInRow` |
| level 1 if p̄ ≥ | 0.6 | `LEVEL1_AT_OR_ABOVE` | `EngineConfig.EasyAtOrAbove` |
| level 3 if p̄ < | 0.4 | `LEVEL3_BELOW` | `EngineConfig.HardBelow` |
| rule tie-break ε | 1e-9 | `RULE_TIE_EPS` | (rule: ties → class mean → index) |
| main trick min events | 2 | `MAIN_TRICK_MIN_EVENTS` | `EngineConfig.MainTrickMinEvents` |

### Alignment with `Hacek.Engine` (the managed engine is the source of truth)

The managed engine (`api/src/Hacek.Engine`) defines game behaviour; this crate matches it bit for bit on every
deterministic result. `api/tests/Hacek.Engine.Tests/NativeParityTests.cs` checks that through the C ABI (update, class
mean and pooled stats, posterior mean, level, main arm, Thompson pick for a given θ, whole rule-policy games, warm-up,
fixtures) when `HACEK_NATIVE_LIB` points at the `.so`. Differences found and how they were resolved:

| # | Topic | Before | Resolution |
|---|---|---|---|
| 1 | `main_arm` | Rust skipped arms with < 2 events, then took the argmax | Rust now takes the argmax over all arms, then requires ≥ 2 events (managed `MainArm`) |
| 2 | Rule tie-break | Rust added `1e-9·m` to the rate, so tiny class-mean gaps were lost to rounding | new `rule_pick` / `hacek_rule_pick`: lexicographic (rate, m, index) like `RulePolicy.Pick` |
| 3 | Rule fall rate | managed doc once said `(α−α0)/events` | both use the weighted rate `(α−1)/((α−1)+(β−1))`, NaN → 0 (no change needed) |
| 4 | Warm-up | managed doc once said "first untouched arm" | both take the first untouched **allowed** arm (no change needed) |
| 5 | Posterior mean of corrupt state | Rust could return NaN | non-finite → 0.5, like `ManagedEngine.PosteriorMean` |
| 6 | Class blend without a class | C ABI `class_mean = NULL` means *no* blend; managed always blends (m = 0.5 when missing) | the .NET adapter always passes m (clamped, 0.5 for missing/NaN), so the blend matches |
| 7 | Main arm over the ABI | not exposed | new `hacek_main_arm` |
| 8 | Prior, levels, weights, class mean, pooled stats, no-3× | — | already identical (constants table above) |

Randomness is the one intended difference: θ draws come from xoshiro256** seeded per pick from the room RNG (see
`RustEngine` in `api/src/Hacek.Engine/Native`), so native and managed Thompson picks follow the same distribution but not
the same stream. `tests/fixtures/engine-golden-proposed.json` holds cases for a contract PR to
`contracts/fixtures/engine-golden.json` (`picks` warm-up vs no-3×, `rulePicks`, `mainArms`); both this crate and
`Hacek.Engine.Tests` run them.

## C ABI (feature `ffi`, `libhacek_engine.so`)

Conventions: all functions are `extern "C"`, exported unmangled. Per-arm arrays have exactly **6** elements in arm order.
**Array arguments of one call must not overlap** (e.g. `alpha == beta`, or `theta_out` aliasing `alpha`: undefined behaviour).
The caller owns all memory; nothing is allocated or freed across the boundary; nothing is retained after return.
No panic crosses the boundary. Nothing is written on error.

| Return code | Value | Meaning |
|---|---|---|
| `HACEK_OK` | 0 | success |
| `HACEK_ERR_NULL` | -1 | a required pointer was NULL |
| `HACEK_ERR_ARG` | -2 | argument out of range (arm, outcome, policy, weight, α/β ≤ 0 or non-finite, class mean ∉ [0,1], lengths) |
| `HACEK_ERR_PANIC` | -99 | Rust panic caught (bug); fall back to the managed engine |

Policy codes: `0 THOMPSON, 1 RANDOM, 2 RULE`. RNG state: `uint64_t[4]` (xoshiro256**), owned by the caller, advanced in place.

```c
#include <stdint.h>

uint32_t hacek_abi_version(void);                       /* 1 */

/* splitmix64 seed → rng_state_out[4] */
int32_t hacek_seed(uint64_t seed, uint64_t *rng_state_out);

/* α[arm] += w·s; β[arm] += w·(1−s); touched[arm] = 1.  alpha/beta: double[6] in/out, touched: uint8[6] in/out.
   arm 0..5, outcome 0..4, weight finite ≥ 0.  Returns 1 = updated, 0 = no update (TIMEOUT), < 0 error. */
int32_t hacek_update(double *alpha, double *beta, uint8_t *touched, int32_t arm, int32_t outcome, double weight);

/* θ for all 6 arms.  alpha/beta: double[6] (> 0); class_mean: double[6] in [0,1] or NULL (no blend; rule tie-break m = 0.5);
   rng_state: uint64[4] in/out (RULE leaves it untouched); theta_out: double[6].  Returns 0 or < 0. */
int32_t hacek_sample(const double *alpha, const double *beta, const double *class_mean,
                     int32_t policy, uint64_t *rng_state, double *theta_out);

/* Pure pick.  touched: uint8[6] (0/1); theta: double[6]; last_picks: int32[last_len] oldest → newest,
   negative entries = none, NULL allowed iff last_len == 0, 0 ≤ last_len ≤ 64.
   Warm-up (policies 0, 2) = first arm with touched == 0 that is allowed; ClassBandit: pass all-ones touched.
   Returns arm 0..5, or < 0 on error. */
int32_t hacek_pick(const uint8_t *touched, const double *theta, const int32_t *last_picks,
                   int32_t last_len, int32_t policy);

/* α_eff/(α_eff+β_eff) per arm.  class_mean may be NULL.  mean_out: double[6]. */
int32_t hacek_posterior_mean(const double *alpha, const double *beta, const double *class_mean, double *mean_out);

/* Level 1..3 from p̄ (≥ 0.6 → 1, < 0.4 → 3, else 2).  class_mean may be NULL.  Returns 1..3 or < 0. */
int32_t hacek_level(const double *alpha, const double *beta, const double *class_mean);

/* Class mean per arm over n_players.  alpha/beta: double[n·6], touched: uint8[n·6], row-major (player p, arm i → p·6+i);
   pointers may be NULL iff n_players == 0.  mean_out: double[6]. */
int32_t hacek_class_mean(const double *alpha, const double *beta, const uint8_t *touched,
                         int32_t n_players, double *mean_out);

/* Rule policy, exact tree (= RulePolicy.Pick): warm-up (first allowed arm with touched == 0), else the allowed arm with
   the highest (α−1)/((α−1)+(β−1)); exact ties → higher class mean (0.5 if class_mean is NULL) → lower index.
   last_picks/last_len as in hacek_pick.  Returns arm 0..5, or < 0 on error.  No randomness. */
int32_t hacek_rule_pick(const double *alpha, const double *beta, const uint8_t *touched, const double *class_mean,
                        const int32_t *last_picks, int32_t last_len);

/* Main trick (= ManagedEngine.MainArm): argmax posterior mean over all arms (ties → lower index), reported only if that
   arm has events ≥ 2.  events: int32[6] (≥ 0).  arm_out: written, 0..5 or -1 = none.  Returns 0 or < 0. */
int32_t hacek_main_arm(const double *alpha, const double *beta, const double *class_mean,
                       const int32_t *events, int32_t *arm_out);
```

ABI v1 exports these 10 symbols (`hacek_rule_pick` and `hacek_main_arm` were added without breaking the others; the .NET
loader requires all 10 and otherwise falls back to the managed engine).

**.NET side:** `api/src/Hacek.Engine/Native/RustLibrary.cs` loads the library (by name next to `Hacek.Engine.dll`, as in
the API image, or from an explicit path), checks `hacek_abi_version() == 1`, resolves all symbols as unmanaged cdecl
function pointers and returns null on any problem. `RustEngine` implements `IEngine` per pick:
Thompson = `hacek_seed(seed from 2 room-RNG uniforms)` → `hacek_sample(0)` → `hacek_pick(0)`; ClassBandit = the same on the
pooled α/β with all-ones `touched`; Rule = `hacek_rule_pick`; reveal = `hacek_main_arm`; level = `hacek_level`; class =
`hacek_class_mean` (+ pooled stats in C#); update = `hacek_update` (+ `Events++` in C#). Any negative return code runs that
call on the managed engine. `EngineSelector` uses it when `Engine:Native=true` and the library loads.

### LEAN exports (optional, ABI stays 1)

```c
// prior: double[45] = theta[6], level[3], world_arm[6*6] (world-major); worlds: bitmask < 64 (contract World order);
// level: 0 = none, 1..3 = obvious..subtle; mu/var: double[6] per kid (var > 0).
int32_t hacek_lean_update(double *mu, double *var, const double *prior, int32_t arm, int32_t level,
                          uint32_t worlds, int32_t outcome, double weight);          // 1 updated, 0 timeout
int32_t hacek_lean_means(const double *mu, const double *var, const double *prior, uint32_t worlds, double *mean_out);
int32_t hacek_lean_pick(const double *mu, const double *var, const double *prior, uint32_t worlds,
                        const uint8_t *touched, const int32_t *last_picks, int32_t last_len);  // arm 0..5
int32_t hacek_lean_level(const double *mu, const double *var, const double *prior, int32_t arm, uint32_t worlds); // 1..3
```

A library without them still loads; the .NET side then runs LEAN managed (`ManagedLeanKernel`, same arithmetic,
parity-tested to 1e-12 with picks and levels identical). Model and rationale: `src/lean.rs` header and
docs/decisions.md (2026-12-05).

## WASM API (feature `wasm`, `engine/pkg/`)

```ts
import init, { Simulator, engineVersion } from '$engine';

export type SimPolicy = 'thompson' | 'random' | 'rule';
export type SimArm = 'urgency' | 'reward' | 'authority' | 'lossFear' | 'friend' | 'crowd';
export interface SimConfig { kids: number; policy: SimPolicy; seed?: number; eventsPerKid?: number; classPrior?: boolean }
export interface SimRound { round: number; weakFoundPct: number; hitWeakestPct: number; hitWeakestCumPct: number; fellPct: number }
export interface SimSnapshot {
  round: number; kids: number; policy: SimPolicy; done: boolean; eventsPerKid: number;
  weakFoundPct: number; hitWeakestPct: number; hitWeakestCumPct: number; fellPct: number;
  perArmPicks: number[]; armOrder: SimArm[]; history: SimRound[];
}
export class Simulator {
  static new(cfg: SimConfig): Simulator;   // throws on invalid cfg (kids, eventsPerKid, seed, policy)
  step(n: number): SimSnapshot;            // play n rounds (no-op once done)
  snapshot(): SimSnapshot;                 // read without stepping
  reset(): void;                           // same class, same seed, round 0
  free(): void;
}
export function engineVersion(): string;
export default function init(input?: InitInput | Promise<InitInput>): Promise<InitOutput>;
```

- `cfg.kids` integer 1..1 000 000; `seed` integer ≥ 0, default 42; `eventsPerKid` (lesson length in rounds) integer
  1..1000, default 13; `classPrior` default true. Anything else throws (nothing is clamped).
- One round = one event per kid. Percentages are 0–100. `history` starts with round 0.
- `weakFoundPct`: kids whose `mainTrick` (argmax posterior mean among arms with ≥ 2 events, as the reveal computes it)
  is their true weakest arm. An untested arm never counts, so the class prior cannot score on its own; rounds 0 and 1 are 0 %.
- `hitWeakestPct`: picks in the latest round that hit the kid's true weakest arm; `hitWeakestCumPct`: over all rounds.
- **Speed** (Node 26, this wasm, ms per round, median / max over 13 rounds):

  | kids | thompson | random | rule |
  |---|---|---|---|
  | 10 000 | 3.9 / 5.8 | 0.9 | 0.6 |
  | 100 000 | 30 / 48 | 9.4 | 6.6 |
  | 1 000 000 | 303 / 417 | 91 | 69 |

- **Memory:** ≈ 180 B per kid (1M kids ≈ 180 MB). WASM linear memory never shrinks, not even after `free()`.
- **For the web page:** keep the default slider ≤ 100 000 kids on the main thread (≤ 30 ms per round). For larger classes
  (the "million kids" demo) run the `Simulator` in a **Web Worker** and post snapshots back. Always `free()` the old
  `Simulator` before creating a new one (policy or size change), otherwise memory grows with every recreation.
- ~89 KB wasm after wasm-opt.

## Simulator

A synthetic kid has a hidden true P(fall) per arm with one clearly weakest arm:

- weakest arm drawn from `[0.22, 0.24, 0.10, 0.14, 0.20, 0.10]` (urgency … crowd), so the class prior has something to learn;
- P(fall) weakest ~ U(0.55, 0.85), other arms ~ U(0.05, 0.40);
- each event: probe with prob 0.35 (w 1.0) else quiz (w 0.5); timeout 0.05; else FELL with P(fall), else PARTIAL 0.10, else RESISTED;
- the class mean is recomputed after each round and frozen during it.

Result for `--kids 100000 --events 13 --seed 42` (`out/sim.csv`, `out/sim.png`; seed 7 agrees within 0.2 points;
the WASM build reproduces the same numbers):

| policy | weak trick found @ 13 | hits on weakest arm (cumulative) |
|---|---|---|
| rule | 61.9 % | 30.7 % |
| thompson | 55.3 % | 21.4 % |
| random | 40.6 % | 16.6 % (= 1/6) |

"Found" uses the reveal's `mainTrick` rule exactly as the managed engine computes it: the overall top posterior mean,
named only with ≥ 2 events on that arm. The first version ignored the event check (an untested arm could "win" on the
class mean alone: random 55.7 %); the second skipped thin arms before taking the argmax (random 46.1 %, Thompson 57.7 %),
which named a weaker arm the reveal would not.

`--tune` (S in α0 = 1 + S·m, Thompson, 100k kids, seed 42):

| S | found @ 13 (m posterior / pooled) | hits @ 13 | found @ 30 | hits @ 30 |
|---|---|---|---|---|
| 0 (no class prior) | 57.6 / 57.6 | 23.0 | 79.0 | 31.2 |
| 0.5 | 56.8 / 57.2 | 22.5 | 78.9 | 30.6 |
| 1 | 56.3 / 57.1 | 22.0 | 78.6 | 30.1 |
| **2 (spec)** | **55.3 / 56.1** | **21.4** | **78.6** | **29.2** |
| 4 | 54.2 / 55.1 | 20.7 | 78.5 | 28.0 |
| 8 | 52.2 / 53.2 | 19.9 | 77.8 | 26.2 |

Reading, honestly:

- **The class prior does not help in this simulator; it costs Thompson ≈ 2.3 points at S = 2** (≈ 0.4 at 30 events).
  Synthetic kids differ mostly in *which* arm is weakest, and the class skew (`WEAKEST_DIST`) is mild, so shrinking each
  kid toward the class mean only delays telling their arms apart. The pooled class mean shrinks the cost a little but
  does not remove it. `PRIOR_STRENGTH` stays 2 because it is the spec value shared with `Hacek.Engine`; the simulator
  argues for S = 0–0.5. That is a team decision (change the spec and `EngineConfig.PriorStrength` together).
- **Thompson beats random clearly** (found +14.7 points, hits +4.8 at 13 events).
- **At 13 events the greedy rule beats Thompson on every metric.** The horizon is short (6 warm-up events), quiz evidence
  counts half, and the synthetic kids' weakest arm is far from the rest (P(fall) ≥ 0.55 vs ≤ 0.40), all of which favour
  greedy exploitation. Tuning does not close the gap.
- **At 30 events Thompson finds more weak tricks than the rule** (78.6 % vs 72.3 %; random 70.3 %), while the rule keeps
  more hits (40.4 % vs 29.2 %) because it stops exploring.
- Decided 2026-12-05: the rule is the default `Engine__Policy`. A richer synthetic world (context, subtlety, channel,
  spoilers, in-lesson learning; 500 classes × 30 kids, 4 seeds) gave the same ranking in every setting: rule 59.9 vs
  Thompson 54.0 on the lesson score (0.5·weak found + 0.3·fell on own weak trick + 0.2·calibration), and less
  sampling noise always scored higher. Thompson stays available for the comparison on `/jak-to-funguje`.
