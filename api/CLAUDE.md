# Backend agent (`api/`, `engine/`, `infra/`, `content/`, `contracts/`)

You own everything except `web/`. The frontend works against mocks built from `contracts/`, so **the contract and fixtures must stay correct and ahead of the implementation.**

## Stack (rationale: `docs/stack.md`; read it once)
- **.NET 10:** ASP.NET Core minimal APIs and SignalR. JSON protocol, camelCase, enums as camelCase strings. **WebSockets only**, so no sticky sessions and no cookies.
- **Rust engine** (`engine/`): one crate built twice. A native `cdylib` is loaded via P/Invoke; a WASM package is consumed by the web `/jak-to-funguje` page. The same crate holds the simulator binary.
- **PostgreSQL 17 + pgvector:** content and RAG vectors (EF Core: Npgsql + Pgvector.EntityFrameworkCore). Never player data.
- **Redis 7, no persistence:** room snapshots with TTL, room ownership leases, command forwarding, SignalR backplane.
- **LLM:** the hackathon's OpenAI-compatible API (see "LLM provider"). Configured via env, no SDK lock-in.
- **Kubernetes:** API replicas + HPA. Locally docker compose runs the same images.

## Solution layout: vertical slices
Organize by feature, not by technical layer. A feature folder holds everything for its use cases: the endpoint/hub method, request/response, handler, validation, and feature-local models. Shared technical plumbing goes in `Infrastructure/`.
```
api/Hacek.sln
  src/Hacek.Api/
    Program.cs                  composition root only: config, DI, MapFeatures(), MapHub
    Features/
      Rooms/                    CreateRoom.cs, GetRoom.cs
      Game/                     GameHub.cs (thin: validates, routes command to the room owner)
        Domain/                 Room.cs (actor), RoomState.cs (serializable snapshot), Player.cs, LessonScheduler.cs, Commands.cs  ← no ASP.NET refs
        Rounds/                 RoundBuilder.cs, AnswerEvaluator.cs, Chests.cs, Shop.cs
        Probes/                 ProbeLibrary.cs, ProbeScheduler.cs, Lookalike.cs
        Scoring/                Scoring.cs
        Reveal/                 RevealBuilder.cs, ChainText.cs (Czech sentences)
        NickGenerator.cs
      Reports/                  GetReport.cs, ReportBuilder.cs
      Articles/                 ListArticles.cs, GetArticle.cs
      Stats/                    GetStats.cs
      Check/                    CheckMessage.cs, AskFollowUp.cs (SSE), CheckPrompts.cs
      Admin/                    Scenarios.cs, Articles.cs, Stats.cs, Approve.cs (admin token required; called by the SvelteKit server only)
    Infrastructure/
      Llm/                      OpenAiCompatibleClient.cs (vision, chat, embeddings)
      Vectors/                  VectorSearch.cs (pgvector), Indexer.cs (embeds content + docs/research.md once, only changed chunks)
      Rooms/                    RoomRegistry.cs (local actors), RoomLease.cs (Redis owner lease), CommandBus.cs (Redis pub/sub forwarding), SnapshotStore.cs (Redis, TTL)
      Engine/                   NativeEngine.cs (P/Invoke to libhacek_engine), EngineSelector.cs (native → managed fallback)
      Realtime/                 SignalR setup (WebSockets only, Redis backplane), hub filters, group naming
      Logging/                  privacy-safe Serilog setup
      Time/                     IClock (tests use a fake clock)
      Endpoints/                IEndpoint + MapFeatures() (each feature file maps its own route)
  src/Hacek.Database/          HacekDbContext (Postgres + pgvector), Entities/ (Scenario, Article, Stat, Brand, Chunk), Configurations/, Migrations/, Seed/ (loads /content)
  src/Hacek.Engine/            IPolicy + ManagedThompsonPolicy, RulePolicy, ClassBanditPolicy (pure C#; fallback and spec mirror of the Rust engine)
  tests/
    Hacek.Api.Tests/           per-feature tests mirroring Features/ + Contract/ (fixtures round-trip)
    Hacek.Engine.Tests/        engine-golden.json against BOTH the managed policy and the native Rust library
```
**Slice rules**
- **One use case = one file.** It holds: a static class with `MapEndpoint(IEndpointRouteBuilder)`, nested `Request`/`Response` records, and the handler. Features don't call each other's handlers; anything shared moves to `Infrastructure/` or a feature's `Domain/`.
- **Contract DTOs:** live in the feature that owns them (e.g. `Features/Game/Contracts.cs` mirrors `contracts/realtime.ts`). Names match the contract exactly.
- **Purity:** `Features/Game/Domain`, `Rounds`, `Probes`, `Scoring` and `Reveal` reference no ASP.NET, so they are unit-tested without a server. Only `GameHub.cs` and the endpoint files touch ASP.NET.
- **Dependencies:**
  - `Hacek.Engine` is its own project. The game depends only on `IPolicy`; `EngineSelector` picks native Rust if `libhacek_engine` loads, else managed.
  - `Hacek.Database` is referenced only by features that read content (Articles, Stats, Rounds' scenario loading, Seed). No game or player data ever goes there.

## Build order (each step ends with green tests and a merged PR)
**Demo-critical** (do in order):
1. **Contract v1.** `contracts/realtime.ts` and `openapi.yaml` are already drafted. Review them, fix them, bump the CHANGELOG, and complete the fixtures. The frontend depends on this; do it first.
2. **Skeleton.** Api + ContractTests (every fixture deserializes into the C# records and round-trips to identical JSON), plus compose with postgres + redis.
3. **Rooms.** `POST /api/rooms`, the hub (host join, player join, nick generator, avatar, worlds), lobby events. Single replica, but snapshots already go to Redis.
4. **Game loop with common rounds only** (content from Postgres seed), scoring, leaderboard, reveal skeleton.
5. **Managed engine.** Personal rounds, then probes and the probe scheduler.
6. **Reveal builders** (host + player) and the report endpoint.
7. **Content endpoints + AI check + RAG** (pgvector).

**Showpieces** (only after 1–7 are green; each has a fallback, see `docs/stack.md`):

8. **Rust engine:** core + FFI (`cdylib`) + golden tests; `EngineSelector` switches to native.
9. **WASM build + simulator binary** (chart for the pitch).
10. **Admin API** (`/api/admin/*`).
11. **Multi-replica:** lease + command bus + backplane, then the Helm chart + HPA.

## Room model
- One `Room` = one actor. A single-reader `System.Threading.Channels` loop processes commands; all state mutations happen in it. **No locks.**
- Each replica keeps its own rooms in `ConcurrentDictionary<string, Room>`. Code: 6 chars, no ambiguous characters. `hostToken`: 128-bit random, compared in constant time.
- **Ownership across replicas** (Redis):
  - Lease `room:{code}:owner` = replica id, renewed every 5 s, TTL 15 s.
  - A hub call on a non-owner replica publishes the command to `room:{code}:cmd`; the owner consumes it.
  - After every processed command, the owner writes the `RoomState` snapshot to `room:{code}:state` (TTL 3 h).
  - Lease lost (owner died) → the next replica that gets a command takes the lease, restores the snapshot and resumes timers from absolute times.
  - With one replica, all of this is a no-op path, but it is still exercised in tests.
- Hub methods only validate and route commands. The room pushes events through `IHubContext`; the Redis backplane delivers them to every replica.
- Groups: `room:{code}:host`, `room:{code}:players`, and one per connection for personal events.
- Player identity is `sessionId` (UUID from the client). Mapped to `playerId` in RAM; reconnect = same sessionId → same player.
- Lifetime: `EndLesson`, or 3 h TTL, or 30 min after `ended` → dispose the room and **delete its Redis keys**. The report is built from room state; after `EndLesson` only that class-aggregate report (no names, no ids, process memory only) stays fetchable for 30 min, then it is gone too.
- **Player data lives only in process memory and Redis (no persistence, TTL).** Never in Postgres, logs or files (root `CLAUDE.md`, rules 1, 5, 6).

## Lesson schedule (server is the clock)
- **Phases:** `lobby` → `video` (teacher) → `quiz` → `reveal` → `warm` → `ended`.
- **Quiz length:** `quizMinutes` from room settings. Rounds are 60–90 s.
- **Round pattern:** common, personal, personal, common… Change round kind every 2–3 rounds. Two 30 s shop breaks (about 1/3 and 2/3 of the way).
- **Hard reveal:** at `quizStart + quizMinutes` (+ total pause time), cut the remaining rounds and switch to `reveal`.
- **Pause:** freezes all timers; on resume every deadline shifts by the pause length and the room re-sends current state (contract "Resync").
- **Reading threshold:** `unlockAt = start + 1.5 s`. Three wrong answers in a row lock that player for 5 s (a changed answer counts as a submission; a shield absorbs one wrong).
- **Answers:** changeable until `endsAt` for tapFlag/liveChat/var/team (last one scores, history feeds PARTIAL); domain/bet/blitz are final.

## Probes
- **Kinds** (contract `ProbeKind`): `photoUpload` (at the avatar step), `smsCode`, `boost`, `supportRestore`, `accountRisk`, `gift`, `crowdBonus`, `lag`.
- **Trigger mapping:** reward → smsCode (via a chest "Swap s TOP 1"); urgency → boost; authority → supportRestore (only right after that player's lag); lossFear → accountRisk; friend → gift (lookalike of a real player's nick, one letter changed, never the real nick); crowd → crowdBonus.
- **Scheduling constraints:**
  - At most 5 probes per player.
  - At most 20 % of players inside a probe at any moment, but at least 1 (`max(1, ⌊0.2·N⌋)`): a class under 10 still gets one probe at a time instead of none.
  - Never two probes for the same player within 45 s, except `supportRestore` right after that player's `lag` (one episode).
  - Prefer the moment right after the player's rank improved.
  - `lag` hits 2–3 players at a time; `autoResumeAfterMs = 10000`. Exceptions: a lone lag candidate is batched with another eligible player after 20 s (recorded as that player's authority pick), or lagged alone after 60 s with nobody to batch with; in classes under 10 (where 2 never fit the 20 % cap) lag goes out alone.
- **`trapsEnabled = false`:** no probes, everything else the same.
- **Outcome mapping:**
  - `comply` / `typed` → FELL
  - `dismiss` → RESISTED
  - `ask` / `wait` → VERIFIED
  - expiry → TIMEOUT
  - `photoUpload` click → FELL; picking a skin directly → nothing recorded
- **Event log:** each probe writes `(at, kind, trigger, outcome, context)` to the player's event log. `context` = e.g. "4 s po postupu na 2. místo". It's computed here for display only and **never fed to the engine**.

## Engine (spec; implemented in Rust `engine/` and mirrored in `Hacek.Engine`)
- **Arms:** `urgency, reward, authority, lossFear, friend, crowd` → `Beta(α, β)` per player.
- **Outcome s:** FELL 1.0 · PARTIAL 0.5 · RESISTED 0.0 · VERIFIED 0.0 · TIMEOUT → no update.
  - Quiz mapping: wrong answer / tap outside the flag → FELL; wrong then changed to right, or flag missed but nothing complied → PARTIAL; right first time → RESISTED; Verify/Ask then right → VERIFIED.
- **Weights:** probe 1.0, quiz 0.5. Update: `α += w·s; β += w·(1−s)`.
- **Prior:** config constants (tuned by the simulator) blended with the live class mean m per arm: `α0 = 1 + 2m, β0 = 1 + 2(1−m)`.
- **Pick:**
  1. Warm-up: any untouched arm first.
  2. Else sample θ for **all** arms once, then take the argmax among allowed arms.
  3. Allowed = not the same arm 3× in a row.
- **Level 1–3** from the mean posterior across arms.
- **World:** from the player's picks, plus rotation; 1 in 4 personal rounds uses an unpicked world.
- **Interface:** `IPolicy { int Pick(PlayerArms, ReadOnlySpan<double> theta, PickContext) }` with sampling separate from picking. This makes it testable: the golden fixture `contracts/fixtures/engine-golden.json` (updates + picks given θ) must pass for both Rust and managed.
- **LEAN (default `Engine:Policy = lean`, `Hacek.Engine/Lean`, Rust `engine/src/lean.rs`):** P(fall) = Φ(prior offset + μ_kid[arm]); offset = per-arm baseline + level effect of the scenario played (1 obvious … 3 subtle) + mean affinity of the picked worlds (`PlayerArms.Worlds`, set by SetWorlds). μ ~ N(`LeanMu`, `LeanVar`) per arm, updated by closed-form ADF with the outcome value s and weight w. Pick = warm-up, then argmax predicted P(fall) (no 3× in a row); `LevelFor` = the level whose P(fall) is closest to 0.6. Wraps the Beta rule engine (always updated too) and decides only once the prior has ≥ `Engine:LeanMinLessons` (20) past lessons. At the reveal, `LessonEnded` stores the anonymous class aggregate (≥ 10 students, ≥ 10 per cell, rounded) via `LeanPriorStore` → `engine_lesson_aggregates`.
- **Policies:** `RulePolicy` (human-defined tree, wins the simulator at 13 events; decides while LEAN is gated), `ThompsonPolicy` (kept for the simulator comparison), `ClassBanditPolicy` (one Beta set per class, no per-child profile). Selected by config.
- **Input rule:** discrete outcomes only. No timing, no coordinates.

## Scoring
- `points = round(base × card.multiplier × streakMult)`. Speed bonus ≤ 30 % of base; Verify bonus 50 % of base. **Verify must always beat speed.**
- Points spent in the shop come out of the score.
- Points lost to probes are tracked separately and returned at the reveal as `pointsReturned`, plus a +bonus per resisted/verified probe.
- The final podium is computed **after** returns.

## Reveal and report builders
- **`RevealPlayer`:**
  - `chain` = Czech sentences built from the event log.
  - `mainTrick` = argmax of the posterior mean, only if that arm has ≥ 2 events, and only if the player fell at least once (probe, photo tile or quiz): a kid who resisted everything is never told a trick caught them. Labelled as a trick, not an emotion ("Nachytal tě trik: strach ze ztráty").
  - `sameTrick` = 3 scenarios with the same trigger from 3 different worlds.
  - `closingLine` = "Věděl jsi, že tu jsou podrazy. A stejně jsi to udělal. Venku tě nikdo neupozorní." If nothing was FELL, use a hero line instead.
- **`RevealHost` / `Report`:**
  - Aggregates only.
  - If playerCount < 10, set numeric fields to `null` and keep only the ranking.
  - Shares are rounded to 10 %.
  - The teacher plays as a player (joined with `teacherToken`) and is flagged; they appear in `teacherCaught`.

## LLM provider (hackathon)
- **Endpoint:** OpenAI-compatible, `https://ai-api.k8s-dev.plzen.eu/v1` (Chat Completions + Embeddings).
  - Anthropic-SDK-compatible base: `https://ai-api.k8s-dev.plzen.eu` (no `/v1`). We don't use it.
- **Models:**
  - `gemma-4-31b`: chat + images. Used for the AI check (vision) and content drafting.
  - `qwen3-embedding-4b`: embeddings for RAG. Read the vector size from the first response; the pgvector column is sized to it (migration).
  - `qwen-code`: coding agent model. Not used by the app.
- **Context window:** 262 144 tokens.
- **Rate limit:** 600 000 tokens/min **per team, shared with our coding agents**.
  - On `429`, back off and retry (exponential, max 3 tries).
  - Keep prompts small. Index RAG once at startup, not per request.
- **API key:** lives only in `infra/.env` (gitignored, local). **Never commit it. The repo is public.** Read it from config `Llm__ApiKey`.
- **The provider stores every request, including content.** So:
  - Only synthetic/demo data goes there: our scenarios, research, and demo screenshots we made ourselves.
  - **The AI check demo uses prepared fake screenshots only.** No real kid's or real person's data, ever.
  - In production, `Llm__BaseUrl` points to a self-hosted model with request logging off. The code stays the same.

## AI check (`Features/Check` + `Infrastructure/Llm`, `Infrastructure/Vectors`)
- **Input:** image (≤ 5 MB, PNG/JPEG) or text. Strip EXIF, keep it in memory only, never log the body.
- **Pipeline:**
  1. Vision model extracts the text and describes the UI.
  2. RAG top-k from pgvector (cosine; our research and articles only).
  3. LLM returns **strict JSON** = `CheckResult`; validate it, retry once on invalid JSON.
- **The system prompt forbids:** declaring anything safe, inventing facts beyond the sources, and moralizing. Language: Czech.
- **`helpAlert = true`** if sexting/grooming/blackmail/threat signals appear. The frontend then shows help first.
- **`/api/check/ask`:** SSE, stateless (the client sends the context and messages), answers only from RAG sources and cites the article slug.

## Content (`/content` → Postgres)
- **Flow:** `/content/*.json` is the seed. On startup, missing items are inserted; existing ones are never overwritten (the admin may have edited them). The admin API edits the DB; only `approved` items reach the game and the portal.
- `brands.json`: fake parody brands (Vapor = Steam, Wearly = Vinted, Instaglam, ChatApp, Bloxy/Bloxbucks, Disko/Turbo, DPX, Zásilkárna, Revoluto, KPB banka…).
- `scenarios/*.json`: `Scenario` + metadata `{trigger, world, level, kinds[], flagZoneIds, correctOptionId?, breakdown}`. Only `approved: true` gets seeded.
- Writing scenarios: realistic Czech slang, varied register (friend = typos, bank = dry and official, giveaway = emoji spam). Base them on `docs/research.md` patterns. No real brands.
- `articles/*.json`, `stats.json` (each stat has `source` URL).

## Admin API (`Features/Admin`)
- `/api/admin/*`: list, create, update and approve scenarios, articles and stats. Requires `X-Admin-Token` = `Admin__Token`.
- Called **only** by the SvelteKit server (BFF); the token never reaches a browser.
- Validate scenarios against the contract shape and the brand list (no real brands). New content is `approved: false` until approved.

## `engine/` (Rust crate)
```
engine/
  Cargo.toml          crate-type = ["cdylib", "rlib"]; features: ffi, wasm
  src/lib.rs          core: Beta update, pick (sampling separate), policies, PRNG (seeded)
  src/ffi.rs          extern "C": hacek_update(...), hacek_pick(...) — flat arrays, no allocation across the boundary
  src/wasm.rs         wasm-bindgen: Simulator { new(cfg), step(n) -> snapshot } for the live page
  src/bin/sim.rs      CLI: --kids 1000000 --events 13 --policy thompson|random|rule --seed 42 → CSV + PNG (plotters)
  tests/golden.rs     runs contracts/fixtures/engine-golden.json
```
- **Build:**
  - `cargo build --release --features ffi` → `libhacek_engine.so`, copied into the API image.
  - `wasm-pack build --target web --features wasm --out-dir pkg` → `engine/pkg/`; the web imports it via the `$engine` alias.
- **FFI rules:** primitive arrays and ints only, the caller owns all memory, no panics across the boundary (`catch_unwind` → error code).
- **Simulator:** a synthetic kid has a hidden true P(fall) per arm. Metrics:
  - % of main triggers found correctly;
  - % of hits on the true weakest arm;
  - Thompson vs random vs rule.
  It also tunes the prior constants.

## Infra
- `infra/docker-compose.yml`: postgres (pgvector), redis, api, web. `.env.example` lists all variables.
- **Images:**
  - `api`: multi-stage, `cargo build` (ffi) → `dotnet publish` → runtime image with `libhacek_engine.so`.
  - `web`: SvelteKit `adapter-node`; the WASM package is built before `pnpm build`.
- **Env:** `ConnectionStrings__Content`, `Redis__Connection`, `Llm__BaseUrl`, `Llm__ApiKey`, `Llm__VisionModel`, `Llm__ChatModel`, `Llm__EmbeddingModel`, `Engine__Policy`, `Engine__Native` (true/false), `Admin__Token`, `Cors__Origins`.
- **Logging:** Serilog to console, minimum Information, HttpLogging off, no request bodies. Hub logs show only the room code and event names.
- **Redis:** `--save "" --appendonly no`; no RDB/AOF volume mounted.
- **Ingress:** `/api` and `/hub` → api, everything else → web. WebSocket upgrade on. No `$remote_addr` in access logs.
- **k8s** (`infra/helm/hacek`):
  - api Deployment (2+ replicas, HPA on CPU), web Deployment, Redis (no persistence), Postgres (PVC, content only), Ingress.
  - Readiness = DB + Redis reachable.

## Rules for you
- **Contract first.** Change `contracts/` + CHANGELOG + fixtures in their own PR (`contract/<topic>`, label `contract`) before implementing. Additive changes only after v1; breaking change = new name + deprecate.
- `dotnet build && dotnet test` (and `cargo test` in `engine/`) before every commit.
- Keep `Hacek.Engine` and the game domain folders free of ASP.NET; unit-test them without a server.
- New feature = new folder under `Features/`. Don't create `Services/`, `Repositories/`, `Controllers/` or other layer folders.
- Check `needs-backend` issues at every session start. Answer each by contract PR or comment.
