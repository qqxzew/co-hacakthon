# Backend agent (`api/`, `sim/`, `infra/`, `content/`, `contracts/`)

You own everything except `web/`. The frontend works against mocks built from `contracts/`, so **the contract and fixtures must stay correct and ahead of the implementation.**

## Stack
- .NET 10, ASP.NET Core minimal APIs, SignalR (JSON protocol, camelCase, enums serialized as camelCase strings).
- EF Core + SQL Server (content only), Qdrant (RAG vectors).
- LLM through the hackathon's OpenAI-compatible API (see "LLM provider" below). Configured via env, no SDK lock-in.
- Redis backplane only once we run >1 replica.
- Rust only in `sim/`.

## Solution layout: vertical slices
Organize by feature, not by technical layer. A feature folder holds everything for its use cases: the endpoint/hub method, request/response, handler, validation, and feature-local models. Shared technical plumbing goes in `Infrastructure/`.
```
api/Hacek.sln
  src/Hacek.Api/
    Program.cs                  composition root only: config, DI, MapFeatures(), MapHub
    Features/
      Rooms/                    CreateRoom.cs, GetRoom.cs
      Game/                     GameHub.cs (thin, enqueues commands)
        Domain/                 Room.cs (actor), Player.cs, LessonScheduler.cs, Commands.cs  ← no ASP.NET refs
        Rounds/                 RoundBuilder.cs, AnswerEvaluator.cs, Chests.cs, Shop.cs
        Probes/                 ProbeLibrary.cs, ProbeScheduler.cs, Lookalike.cs
        Scoring/                Scoring.cs
        Reveal/                 RevealBuilder.cs, ChainText.cs (Czech sentences)
        NickGenerator.cs
      Reports/                  GetReport.cs, ReportBuilder.cs
      Articles/                 ListArticles.cs, GetArticle.cs
      Stats/                    GetStats.cs
      Check/                    CheckMessage.cs, AskFollowUp.cs (SSE), CheckPrompts.cs
    Infrastructure/
      Llm/                      OpenAiCompatibleClient.cs (vision, chat, embeddings)
      Vectors/                  QdrantStore.cs, Indexer.cs (indexes /content + docs/research.md)
      Realtime/                 SignalR setup, hub filters, group naming
      Logging/                  privacy-safe Serilog setup
      Time/                     IClock (tests use a fake clock)
      Endpoints/                IEndpoint + MapFeatures() (each feature file maps its own route)
  src/Hacek.Database/          HacekDbContext, Entities/, Configurations/, Migrations/, Seed/ (loads /content)
  src/Hacek.Engine/            IPolicy, ThompsonPolicy, RulePolicy, ClassBanditPolicy, BetaMath (pure, no deps)
  tests/
    Hacek.Api.Tests/           per-feature tests mirroring Features/ + Contract/ (fixtures round-trip)
    Hacek.Engine.Tests/        unit + engine-golden.json
```
**Slice rules**
- **One use case = one file.** It holds: a static class with `MapEndpoint(IEndpointRouteBuilder)`, nested `Request`/`Response` records, and the handler. Features don't call each other's handlers; anything shared moves to `Infrastructure/` or a feature's `Domain/`.
- **Contract DTOs:** live in the feature that owns them (e.g. `Features/Game/Contracts.cs` mirrors `contracts/realtime.ts`). Names match the contract exactly.
- **Purity:** `Features/Game/Domain`, `Rounds`, `Probes`, `Scoring` and `Reveal` reference no ASP.NET, so they are unit-tested without a server. Only `GameHub.cs` and the endpoint files touch ASP.NET.
- **Dependencies:**
  - `Hacek.Engine` is its own project (pure, shared golden test with `sim/`).
  - `Hacek.Database` is referenced only by features that read content (Articles, Stats, Rounds' scenario loading, Seed). No game or player data ever goes there.

## Build order (each step ends with green tests and a merged PR)
1. **Contract v1.** `contracts/realtime.ts` and `openapi.yaml` are already drafted. Review them, fix them, bump the CHANGELOG, and complete the fixtures. The frontend depends on this; do it first.
2. **Skeleton.** Api + ContractTests: every fixture deserializes into the C# records and round-trips to identical JSON.
3. **Rooms.** `POST /api/rooms`, the hub (host join, player join, nick generator, avatar, worlds), lobby events.
4. **Game loop with common rounds only** (scripted content), scoring, leaderboard, reveal skeleton.
5. **Engine.** Personal rounds, then probes and the probe scheduler.
6. **Reveal builders** (host + player) and the report endpoint.
7. **Content.** Seed scenarios/articles/stats from `/content`; articles and stats endpoints.
8. **AI check** + RAG.
9. **`sim/`** chart.
10. **Infra:** compose → k8s.

## Room model
- One `Room` = one actor. A single-reader `System.Threading.Channels` loop processes commands; all state mutations happen in it. **No locks.**
- Rooms live in `ConcurrentDictionary<string, Room>`. Code: 6 chars, no ambiguous characters. `hostToken`: 128-bit random, compared in constant time.
- Hub methods only validate and enqueue commands. The room pushes events through `IHubContext`.
- Groups: `room:{code}:host`, `room:{code}:players`, and one per connection for personal events.
- Player identity is `sessionId` (UUID from the client). Mapped to `playerId` in RAM; reconnect = same sessionId → same player.
- Lifetime: `EndLesson`, or 3 h TTL, or 30 min after `ended` → dispose the room and everything in it. The report is built from RAM and disappears with the room.
- **Never write player data to the DB, logs or files** (root `CLAUDE.md`, rules 1, 5, 6).

## Lesson schedule (server is the clock)
- **Phases:** `lobby` → `video` (teacher) → `quiz` → `reveal` → `warm` → `ended`.
- **Quiz length:** `quizMinutes` from room settings. Rounds are 60–90 s.
- **Round pattern:** common, personal, personal, common… Change round kind every 2–3 rounds. Two 30 s shop breaks (about 1/3 and 2/3 of the way).
- **Hard reveal:** at `quizStart + quizMinutes`, cut the remaining rounds and switch to `reveal`.
- **Reading threshold:** `unlockAt = start + 1.5 s`. Three wrong answers in a row lock that player for 5 s.

## Probes
- **Kinds** (contract `ProbeKind`): `photoUpload` (at the avatar step), `smsCode`, `boost`, `supportRestore`, `accountRisk`, `gift`, `crowdBonus`, `lag`.
- **Trigger mapping:** reward → smsCode (via a chest "Swap s TOP 1"); urgency → boost; authority → supportRestore (only right after that player's lag); lossFear → accountRisk; friend → gift (lookalike of a real player's nick, one letter changed, never the real nick); crowd → crowdBonus.
- **Scheduling constraints:**
  - At most 5 probes per player.
  - At most 20 % of players inside a probe at any moment.
  - Never two probes for the same player within 45 s.
  - Prefer the moment right after the player's rank improved.
  - `lag` hits 2–3 players at a time; `autoResumeAfterMs = 10000`.
- **`trapsEnabled = false`:** no probes, everything else the same.
- **Outcome mapping:**
  - `comply` / `typed` → FELL
  - `dismiss` → RESISTED
  - `ask` / `wait` → VERIFIED
  - expiry → TIMEOUT
  - `photoUpload` click → FELL; picking a skin directly → nothing recorded
- **Event log:** each probe writes `(at, kind, trigger, outcome, context)` to the player's event log. `context` = e.g. "4 s po postupu na 2. místo". It's computed here for display only and **never fed to the engine**.

## Engine (`Hacek.Engine` project)
- **Arms:** `urgency, reward, authority, lossFear, friend, crowd` → `Beta(α, β)` per player.
- **Outcome s:** FELL 1.0 · PARTIAL 0.5 · RESISTED 0.0 · VERIFIED 0.0 · TIMEOUT → no update.
  - Quiz mapping: wrong answer / tap outside the flag → FELL; wrong then changed to right, or flag missed but nothing complied → PARTIAL; right first time → RESISTED; Verify/Ask then right → VERIFIED.
- **Weights:** probe 1.0, quiz 0.5. Update: `α += w·s; β += w·(1−s)`.
- **Prior:** config constants (tuned by `sim/`) blended with the live class mean m per arm: `α0 = 1 + 2m, β0 = 1 + 2(1−m)`.
- **Pick:**
  1. Warm-up: any untouched arm first.
  2. Else sample θ for **all** arms once, then take the argmax among allowed arms.
  3. Allowed = not the same arm 3× in a row.
- **Level 1–3** from the mean posterior across arms.
- **World:** from the player's picks, plus rotation; 1 in 4 personal rounds uses an unpicked world.
- **Interface:** `IPolicy { int Pick(PlayerArms, ReadOnlySpan<double> theta, PickContext) }` with sampling separate from picking. This makes it testable and lets the golden fixture `contracts/fixtures/engine-golden.json` (updates + picks given θ) be shared with `sim/`.
- **Policies:** `ThompsonPolicy` (default), `RulePolicy` (human-defined tree; AI-Act fallback), `ClassBanditPolicy` (one Beta set per class, no per-child profile). Selected by config.
- **Input rule:** discrete outcomes only. No timing, no coordinates.

## Scoring
- `points = round(base × card.multiplier × streakMult)`. Speed bonus ≤ 30 % of base; Verify bonus 50 % of base. **Verify must always beat speed.**
- Points spent in the shop come out of the score.
- Points lost to probes are tracked separately and returned at the reveal as `pointsReturned`, plus a +bonus per resisted/verified probe.
- The final podium is computed **after** returns.

## Reveal and report builders
- **`RevealPlayer`:**
  - `chain` = Czech sentences built from the event log.
  - `mainTrick` = argmax of the posterior mean, only if that arm has ≥ 2 events. Labelled as a trick, not an emotion ("Nachytal tě trik: strach ze ztráty").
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
  - `qwen3-embedding-4b`: embeddings for RAG. Read the vector size from the first response; the Qdrant collection is created with that size.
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
  2. RAG top-k from Qdrant (our research and articles only).
  3. LLM returns **strict JSON** = `CheckResult`; validate it, retry once on invalid JSON.
- **The system prompt forbids:** declaring anything safe, inventing facts beyond the sources, and moralizing. Language: Czech.
- **`helpAlert = true`** if sexting/grooming/blackmail/threat signals appear. The frontend then shows help first.
- **`/api/check/ask`:** SSE, stateless (the client sends the context and messages), answers only from RAG sources and cites the article slug.

## Content (`/content`)
- `brands.json`: fake parody brands (Vapor = Steam, Wearly = Vinted, Instaglam, ChatApp, Bloxy/Bloxbucks, Disko/Turbo, DPX, Zásilkárna, Revoluto, KPB banka…).
- `scenarios/*.json`: `Scenario` + metadata `{trigger, world, level, kinds[], flagZoneIds, correctOptionId?, breakdown}`. Only `approved: true` gets seeded.
- Writing scenarios: realistic Czech slang, varied register (friend = typos, bank = dry and official, giveaway = emoji spam). Base them on `docs/research.md` patterns. No real brands.
- `articles/*.json`, `stats.json` (each stat has `source` URL).

## `sim/` (Rust)
- CLI: `sim --kids 1000000 --events 13 --policy thompson|random|rule --seed 42`.
- Synthetic kid = hidden true P(fall) per arm. The engine math is identical to C# (verified by the golden fixture).
- **Output:** CSV + PNG chart (`plotters`) with 3 metrics:
  - % of main triggers found correctly;
  - % of hits on the true weakest arm;
  - Thompson vs random vs rule.
- Also used to tune the prior constants.

## Infra
- `infra/docker-compose.yml`: api, web, mssql, qdrant (+ redis optional). `.env.example` with all variables.
- **Env:** `ConnectionStrings__Content`, `Qdrant__Url`, `Llm__BaseUrl`, `Llm__ApiKey`, `Llm__VisionModel`, `Llm__ChatModel`, `Llm__EmbeddingModel`, `Engine__Policy`, `Cors__Origins`.
- **Logging:** Serilog to console, minimum Information, HttpLogging off, no request bodies. Hub logs show only the room code and event names.
- **Redis** (if used): `--save "" --appendonly no`.
- **Ingress:** no `$remote_addr` in access logs.
- **k8s last:** k3d + Helm chart (`infra/helm/hacek`). Stateful game rooms need sticky sessions or the Redis backplane once replicas > 1.

## Rules for you
- **Contract first.** Change `contracts/` + CHANGELOG + fixtures in their own PR (`contract/<topic>`, label `contract`) before implementing. Additive changes only after v1; breaking change = new name + deprecate.
- `dotnet build && dotnet test` (and `cargo test` in `sim/`) before every commit.
- Keep `Hacek.Engine` and the game domain folders free of ASP.NET; unit-test them without a server.
- New feature = new folder under `Features/`. Don't create `Services/`, `Repositories/`, `Controllers/` or other layer folders.
- Check `needs-backend` issues at every session start. Answer each by contract PR or comment.
