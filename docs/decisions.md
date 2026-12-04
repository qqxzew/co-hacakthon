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
