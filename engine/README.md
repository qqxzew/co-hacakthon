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
  - Rule (human-defined tree, AI-Act fallback, deterministic): `θ_i = (α−1)/((α−1)+(β−1))` = observed weighted fall rate
    (0 without evidence) `+ 1e-9·m_i`, so ties go to the higher class mean, then the lower index.
- **Level** from `p̄` = mean over arms of the posterior mean (with class prior if given): `p̄ ≥ 0.6 → 1`, `p̄ < 0.4 → 3`, else 2.
- **Main trick** (reveal `mainTrick`, `main_arm`): argmax of the posterior mean among arms with ≥ 2 non-timeout events;
  none if no arm qualifies; ties → lower index (same as `IEngine.MainArm`).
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

### Alignment with `Hacek.Engine` (open points; C# is not implemented yet)

`tests/fixtures/engine-golden-proposed.json` holds cases for a contract PR to `contracts/fixtures/engine-golden.json`
(new key `rulePicks`; `tests/golden.rs` already runs `rulePicks` from the contract fixture once it exists):

1. **Warm-up vs no-3×.** The `IPolicy` doc says warm-up takes "the first untouched arm in arm order". Rust takes the first
   untouched *allowed* arm. They differ only after two timeouts in a row on that arm, where C# would pick it a third time.
   Case: touched `[F,F,T,T,T,T]`, lastPicks `[urgency, urgency]` → `reward`.
2. **Rule fall rate.** The `RulePolicy` doc says `(α−α0)/events` (α0 ambiguous: 1 or 1+2m). Rust uses the weighted rate
   `(α−1)/((α−1)+(β−1))` = Σw·s / Σw, because the C ABI carries no event counts. They pick different arms when probe and
   quiz weights mix. Case: urgency α 2, β 1.5 (two quiz FELL, one quiz RESISTED) vs reward α 2, β 2 (probe FELL, probe
   RESISTED) → weighted picks `urgency` (0.67 vs 0.5), per-event picks `reward` (0.33 vs 0.5). Prefer the weighted form in C#.
3. **Main trick wording.** `api/CLAUDE.md` says "argmax of the posterior mean, only if that arm has ≥ 2 events";
   `IEngine.MainArm` says "argmax among arms with ≥ 2 events". Rust (`main_arm`, simulator metric) follows `IEngine.MainArm`.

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
```

Typical server call sequence per pick: `hacek_class_mean` (once per round) → `hacek_sample(policy)` → `hacek_pick(policy)`;
after the outcome: `hacek_update`. C# sketch:

```csharp
[DllImport("hacek_engine")] static extern uint hacek_abi_version();
[DllImport("hacek_engine")] static extern int hacek_seed(ulong seed, ulong[] rngState /*4*/);
[DllImport("hacek_engine")] static extern int hacek_update(double[] alpha, double[] beta, byte[] touched, int arm, int outcome, double weight);
[DllImport("hacek_engine")] static extern int hacek_sample(double[] alpha, double[] beta, double[]? classMean, int policy, ulong[] rngState, double[] thetaOut);
[DllImport("hacek_engine")] static extern int hacek_pick(byte[] touched, double[] theta, int[]? lastPicks, int lastLen, int policy);
[DllImport("hacek_engine")] static extern int hacek_posterior_mean(double[] alpha, double[] beta, double[]? classMean, double[] meanOut);
[DllImport("hacek_engine")] static extern int hacek_level(double[] alpha, double[] beta, double[]? classMean);
[DllImport("hacek_engine")] static extern int hacek_class_mean(double[] alpha, double[] beta, byte[] touched, int nPlayers, double[] meanOut);
```

Blittable arrays are pinned by the marshaller for the call; `double[]?` = null passes NULL. Use `CallingConvention.Cdecl` (default on Linux x64).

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
| rule | 63.0 % | 30.7 % |
| thompson | 57.7 % | 21.4 % |
| random | 46.1 % | 16.6 % (= 1/6) |

"Found" uses the reveal's `mainTrick` rule (≥ 2 events on the arm). An earlier version only asked for the strictly
highest posterior mean, so an untested arm could "win" on the class mean alone; that inflated every policy (random most:
55.7 → 46.1) and made the class prior look useful.

`--tune` (S in α0 = 1 + S·m, Thompson, 100k kids, seed 42):

| S | found @ 13 (m posterior / pooled) | hits @ 13 | found @ 30 | hits @ 30 |
|---|---|---|---|---|
| 0 (no class prior) | 59.6 / 59.6 | 23.0 | 79.0 | 31.2 |
| 0.5 | 58.8 / 59.1 | 22.5 | 78.9 | 30.6 |
| 1 | 58.5 / 59.1 | 22.0 | 78.7 | 30.1 |
| **2 (spec)** | **57.7 / 58.2** | **21.4** | **78.6** | **29.2** |
| 4 | 56.7 / 57.2 | 20.7 | 78.5 | 28.0 |
| 8 | 55.1 / 55.4 | 19.9 | 77.8 | 26.2 |

Reading, honestly:

- **The class prior does not help in this simulator; it costs Thompson ≈ 1.8 points at S = 2** (≈ 0.4 at 30 events).
  Synthetic kids differ mostly in *which* arm is weakest, and the class skew (`WEAKEST_DIST`) is mild, so shrinking each
  kid toward the class mean only delays telling their arms apart. The pooled class mean shrinks the cost a little but
  does not remove it. `PRIOR_STRENGTH` stays 2 because it is the spec value shared with `Hacek.Engine`; the simulator
  argues for S = 0–0.5. That is a team decision (change the spec and `EngineConfig.PriorStrength` together).
- **Thompson beats random clearly** (found +11.6 points, hits +4.8 at 13 events).
- **At 13 events the greedy rule beats Thompson on every metric.** The horizon is short (6 warm-up events), quiz evidence
  counts half, and the synthetic kids' weakest arm is far from the rest (P(fall) ≥ 0.55 vs ≤ 0.40), all of which favour
  greedy exploitation. Tuning does not close the gap.
- **At 30 events Thompson finds more weak tricks than the rule** (78.6 % vs 72.9 %; random 70.9 %), while the rule keeps
  more hits (40.4 % vs 29.2 %) because it stops exploring.
- Open for the team: what `/jak-to-funguje` shows by default (Thompson vs random, the rule shown honestly, or a 30-event
  default), and whether Thompson stays the default `Engine__Policy` over the rule.
