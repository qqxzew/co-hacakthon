# Decisions (append-only, newest last)

Format: date — decision — why. Change a decision by adding a new line, never by editing an old one.

- 2026-12-04 — Kahoot-like form with a hidden probe layer and a personal reveal — the kid learns from the moment they gave themselves away; plain quizzes are what every other team builds.
- 2026-12-04 — Engine = Thompson sampling over 6 triggers in C# (`Hacek.Engine`). Rust only for the offline simulator (`sim/`) — the game needs microseconds; the sim needs millions of runs.
- 2026-12-04 — No child data persisted; rooms, engine state and reports live in RAM — GDPR + trust; the report is printable by the school if it wants it.
- 2026-12-04 — Engine sees discrete outcomes only; no timing or coordinates — EU AI Act Art. 5(1)(f) (emotion inference in education).
- 2026-12-04 — Swappable engine policy (Thompson / Rule / ClassBandit) — the high-risk classification under Annex III 3(b) may apply from 12/2027.
- 2026-12-04 — Probes never use real nicks (one-letter lookalike), real brands, or real photos/passwords (no file picker, custom keypad) — legal + ethics.
- 2026-12-04 — Points lost to probes are returned at the reveal; the podium is announced only then — avoids the "you cheated us" betrayal effect.
- 2026-12-04 — Probes are desynchronized (≤ 20 % of the class at a time), personal, delivered through game mechanics — kids sitting together would otherwise spoil them.
- 2026-12-04 — AI check uses Gemma vision + embeddings on the organizer's server via an OpenAI-compatible API; no third-party cloud — screenshots contain third-party data.
- 2026-12-04 — Stack: SvelteKit + shadcn-svelte, .NET 10 + SignalR + EF Core/MSSQL (content only), Qdrant, Docker → k8s.
- 2026-12-04 — Name: "Hodina s háčkem" (code namespace `Hacek`) — reads as an official PČR school lesson; Czech idiom "má to háček" = there's a catch; háček = phishing hook. Kids see only the game name on join; the PČR logo appears at the reveal.
- 2026-12-04 — Hackathon LLM = ai-api.k8s-dev.plzen.eu (OpenAI-compatible): gemma-4-31b for vision/chat, qwen3-embedding-4b for RAG. The provider logs all requests → only synthetic/demo data; production swaps BaseUrl to a self-hosted model with logging off.
- 2026-12-04 — **Stack revised (supersedes the earlier stack lines):** SvelteKit adapter-node (SSR portal + SPA game + admin BFF), .NET 10 (SignalR, room actors), Rust engine as one crate → native lib for .NET via P/Invoke + WASM for the live simulation page + simulator binary, Postgres + pgvector (content + RAG, replaces MSSQL + Qdrant), Redis without persistence (room snapshots with TTL, ownership leases, backplane), Kubernetes with HPA for bell-time spikes. Every tech has one job; rationale in `docs/stack.md`. Each showpiece has a fallback so the demo never depends on it.
- 2026-12-04 — SignalR uses WebSockets only — no sticky sessions and no cookies needed across replicas.
- 2026-12-04 — Admin token lives only on the SvelteKit server (BFF); the admin area is the only place with a cookie (httpOnly session).
- 2026-12-04 — Contract v1 frozen; hub errors are `HubException(HubErrorCode)`; method names and arity frozen — positional SignalR args can't grow additively.
- 2026-12-04 — Reconnect and resume-after-pause use one mechanism: the server re-sends current state as normal events, idempotent by id — no second "snapshot" shape for the frontend to keep in sync.
- 2026-12-04 — A pause shifts every deadline, including the hard reveal — the teacher's pause must not eat quiz time.
- 2026-12-04 — Shop = cheapVerify, shield, x2; `xray` and `silent` dropped — never specified, not needed for the lesson.
- 2026-12-04 — RevealHost counters are shares rounded to 10 %, never exact counts; per-player "points before return" is never shown — it would reveal who fell.
- 2026-12-04 — Any admin edit resets `approved` — content shown to kids is always the reviewed version.
- 2026-12-04 — Answers can be changed until the round ends for tapFlag/liveChat/var/team (last one scores; the history gives the engine PARTIAL); domain/bet/blitz are final at once.
- 2026-12-05 — Default engine policy = Rule (warm-up, then the highest observed fall rate), Thompson kept as an option — at the 13-event lesson horizon the rule beat Thompson in every simulated setting (lesson score 59.9 vs 54.0); exploration has no time to pay off, and a deterministic rule is easier to explain under the AI Act.
- 2026-12-05 — Default engine policy = `lean`: a per-kid probit model (closed-form ADF updates) on top of a frozen population prior (per-trick baseline, content-level effect, world-pick affinity), picking with the rule (warm-up, then the highest predicted P(fall)) and choosing each round's content level to aim at P(fall) ≈ 0.6. It decides only once the prior rests on ≥ 20 past lessons (`Engine:LeanMinLessons`); until then the Beta rule decides — in the simulator LEAN scores 64.1 vs the rule's 60.1 with a good prior, 59.9 with a noisy one, and 57.8 with none. Every lesson with ≥ 10 students stores its anonymous class aggregate in Postgres (exception to "Postgres holds content only", hard rule 1 updated) so the switch happens by itself. Inputs stay discrete outcomes plus content metadata (scenario level, picked worlds); no timing, no coordinates.
