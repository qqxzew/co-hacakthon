# Plan (hackathon day)

FE-A = game frontend, FE-B = portal + design system, BE = backend/infra.
**Rule:** after M1, nobody waits on anybody. The frontend runs on mocks and the backend runs on tests.

| # | Milestone | Owner | Done when |
|---|---|---|---|
| M0 | Repo + contract v1 reviewed together (30 min, all three) | all | `contracts/` merged, v1 frozen |
| M1 | Skeletons: SvelteKit with GameClient/RestClient mocks; .NET solution + ContractTests; compose with mssql + qdrant | FE-A, FE-B, BE | `PUBLIC_MOCK=true pnpm dev` replays mock-lesson; `dotnet test` green |
| M2 | Lobby end-to-end on the real backend (create room, join, nick, avatar, worlds, host list) | FE-A, BE | 3 phones join a real room |
| M3 | Common rounds + heatmap + leaderboard real | FE-A, BE | full common-only quiz plays |
| M4 | Engine + personal rounds + probes + chests + shop | BE, FE-A | probes fire, the event log fills |
| M5 | Reveal (host + Scam Wrapped) + report | BE, FE-A | the full lesson flow plays end-to-end |
| M6 | Portal pages on real content (articles, stats, pomoc) | FE-B, BE | pages render from the API |
| M7 | AI check + RAG on the organizer server | BE, FE-B | screenshot → findings |
| M8 | Simulator chart (Rust) | BE | PNG: Thompson vs random vs rule |
| M9 | Deploy (compose on a server; k8s manifests if time allows) + demo script | BE | public URL works on phones |

**Demo-critical path:** M2 → M3 → M4 → M5. The portal, AI check, sim and k8s are nice-to-have, in that order.
