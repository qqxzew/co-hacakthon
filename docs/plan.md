# Plan (hackathon day)

FE-A = game frontend, FE-B = portal + admin + design system, BE = backend/engine/infra.
**Rule:** after M1, nobody waits on anybody. The frontend runs on mocks and the backend runs on tests.
**Showpieces never block the demo:** each has a fallback (`docs/stack.md`).

| # | Milestone | Owner | Done when |
|---|---|---|---|
| M0 | Repo + contract v1 reviewed together (30 min, all three) | all | `contracts/` merged, v1 frozen |
| M1 | Skeletons: SvelteKit (adapter-node) with GameClient/RestClient mocks; .NET solution + ContractTests; compose with postgres(pgvector) + redis | FE-A, FE-B, BE | `PUBLIC_MOCK=true pnpm dev` replays mock-lesson; `dotnet test` green; `docker compose up` healthy |
| M2 | Lobby end-to-end on the real backend (create room via form action, join, nick, avatar, worlds, host list) | FE-A, FE-B, BE | 3 phones join a real room |
| M3 | Common rounds + heatmap + leaderboard real; content seeded into Postgres | FE-A, BE | full common-only quiz plays |
| M4 | Managed engine + personal rounds + probes + chests + shop | BE, FE-A | probes fire, the event log fills |
| M5 | Reveal (host + Scam Wrapped) + report | BE, FE-A | **the full lesson flow plays end-to-end** ← demo-safe point |
| M6 | Portal SSR on real content (articles, stats, pomoc) | FE-B, BE | pages SSR from the API |
| M7 | AI check + RAG (pgvector) on the hackathon LLM | BE, FE-B | demo screenshot → findings |
| M8 | Rust engine via P/Invoke (golden tests green) → `EngineSelector` uses native | BE | game runs on the Rust engine |
| M9 | WASM build + `/jak-to-funguje` live simulation + simulator chart | BE, FE-B | jury can watch the algorithm learn |
| M10 | Admin (BFF) + admin API | FE-B, BE | add + approve a scenario, it appears in the game |
| M11 | Multi-replica (lease, command bus, backplane) + Helm + HPA; deploy | BE | 2 api pods, kill one mid-lesson, the lesson continues |

**Critical path:** M2 → M5. Then M6–M7 (product completeness). Then the showpieces M8 → M11, in that order.
**Strongest demo moment if M11 lands:** kill an API pod mid-lesson on stage; the class doesn't notice.
