# Hodina s háčkem — scam-awareness lesson game

Co-Hackathon 2026, challenge by Policie ČR. Official name: **Hodina s háčkem** (preventive lesson of Policie ČR). Code namespace: `Hacek`. Kids see only the game name on the join screen; the PČR logo appears at the reveal. A 45-minute school lesson for kids aged 13–15.
On the outside it is a Kahoot-like live quiz. Inside it, hidden **probes** (a fake SMS code, fake "support", a lookalike friend…) are aimed by a Thompson-sampling engine at each kid's weakest trick. At the end, each kid sees on their own phone how they gave themselves away.
There is also a portal: articles, an AI screenshot check, and help contacts.

Product spec: `docs/product.md`. Stack and why: `docs/stack.md`. Read only the sections your task needs.

## Who owns what
| Area | Owner | Folders |
|---|---|---|
| Frontend: all pages, UI, design | 2 humans + their agents | `web/` |
| Backend: API, game, Rust engine, AI, content, infra, contracts | 1 human + agent | `api/`, `engine/`, `infra/`, `content/`, `contracts/` |

- Frontend agents start in `web/` and follow `web/CLAUDE.md`.
- The backend agent starts in the repo root and follows `api/CLAUDE.md`.
- **Never edit files outside your area.** If you need something from the other side, open a GitHub issue (see Collaboration).

## Source of truth: `contracts/`
- **REST:** `contracts/openapi.yaml`.
- **Realtime (SignalR):** `contracts/realtime.ts`, which holds both the types and the hub methods/events.
- **Example payloads:** `contracts/fixtures/`. Frontend mocks and backend contract tests both use them.
- **History:** `contracts/CHANGELOG.md`.
- **Who changes it:** only the backend changes `contracts/`, via a PR labeled `contract` that also updates the CHANGELOG and fixtures.
- **On a mismatch:** if code and contract disagree, the contract wins. Open an issue; don't silently adapt.

## Hard rules (legal/privacy; never break, not even "temporarily")
1. **No child data is persisted.** Players, answers, engine state, timelines and reports live only in API process memory and Redis (no persistence, TTL 3 h) and are deleted when the lesson ends. Postgres holds content plus the anonymous LEAN engine prior only: one row per finished lesson with class means (each from ≥ 10 players, rounded), the player count rounded to 10 and the day. No ids, nicknames or per-child values.
2. **The fake-login probe uses a custom on-screen keypad.** Never use `<input>` or `<form>`: browsers offer to save real passwords. The client sends only `typed`, never characters.
3. **The photo probe never opens a file picker and never reads an image.** The client sends only the click.
4. **No free text anywhere in the game.** Nicknames come from the server generator. Answers are ids.
5. **The engine sees discrete outcomes only.** Never feed it reaction times or tap coordinates (EU AI Act Art. 5(1)(f), no emotion inference). Taps are sent as `zoneId`, never x/y.
6. **Logs carry no personal data.** No IP addresses, nicknames, session ids, ConnectionIds or request bodies.
7. **Reports are class aggregates only.** Show numbers only if there are ≥ 10 players; round shares to 10 %. No names, ever.
8. **AI check:** never says "safe" / "bezpečné". Screenshots are processed in memory only. Always show "Odpovídá AI, může se mýlit."
9. **Content:**
   - In-game brands are fake parodies (`content/brands.json`); no real brand names or logos.
   - Probes never use a real player's nickname, only a one-letter lookalike.
   - No sex, self-harm or "relative in hospital" themes.
10. **Browser storage:** no cookies in the kid-facing game or portal, only `sessionStorage`. The single exception is the admin session cookie (httpOnly, admin area only). No third-party scripts, CDNs or fonts; everything is self-hosted.
11. **Secrets and the hackathon LLM:**
    - The repo is public. Never commit keys; they live in gitignored `infra/.env` / `web/.env`.
    - The hackathon LLM server logs every request. Send it only synthetic/demo data; never real personal data.

## Collaboration (git + GitHub)

**Branches**
- `main` is protected; humans merge.
- Branch names: `web/<topic>`, `api/<topic>`, `infra/<topic>`, `contract/<topic>`.

**At the start of every session, run:**
```
git fetch origin
git log --oneline HEAD..origin/main          # what others merged
git diff HEAD origin/main -- contracts/      # contract changes since your base
gh issue list --label needs-frontend   # frontend agents
gh issue list --label needs-backend    # backend agent
```
If `contracts/` changed, read the new `contracts/CHANGELOG.md` entries before coding.

**Commits**
- Conventional Commits with a scope: `feat(web): player lobby`, `fix(api): round timer drift`, `contract: add AskRequest event`.
- Body = why, plus `#issue`.
- Keep commits small. Run build + tests before every commit; never commit a red build.

**PRs**
- Small (aim for < 400 changed lines), rebased on `origin/main`, merged often (every 2–3 h).
- Use the template in `.github/pull_request_template.md`.

**Issues**
- To request something from the other side, open an issue labeled `needs-backend` / `needs-frontend` with the exact proposed shape (TS type or endpoint).
- Keep working against a mock meanwhile.
- Labels: `contract`, `needs-backend`, `needs-frontend`, `blocked`, `bug`.

**Agent limits**
- Agents may create branches, commits, issues and PRs with `gh`.
- Agents never push to `main`, never force-push a shared branch, never merge.

## How to work (all agents)
- **Be brief.** Reply with the result, a diff summary or a question. No recaps of what you just did, no filler.
- **Plan before non-trivial changes.** Read the relevant files, state a plan in 3–5 lines, then execute it fully yourself. No placeholder TODOs unless the human asks.
- **Read selectively.** Search (grep) or read only the section you need; don't load whole docs "for context".
- **Ask sparingly.** When blocked by ambiguity in your own area, ask the human exactly one question. If it's the other side's area, open an issue and continue with a mock.
- **Dependencies:** add none without a one-line reason in the commit body.
- **Language:** UI text in Czech; code, comments, commits, docs and issues in English.

## Repo map
```
contracts/   openapi.yaml, realtime.ts, fixtures/, CHANGELOG.md   (backend-owned, everyone reads)
docs/        product.md (spec), stack.md (stack + why), plan.md (milestones), decisions.md, research.md (scam patterns)
web/         SvelteKit (adapter-node): SSR portal, SPA game, admin as BFF (frontend)
api/         .NET 10 solution, vertical slices: Hacek.Api (Features/, Infrastructure/), Hacek.Database (Postgres + pgvector), Hacek.Engine (managed fallback), tests (backend)
engine/      Rust crate: Thompson engine → native lib for .NET (P/Invoke) + WASM for the web + simulator binary (backend)
content/     seed JSON: scenarios, brands, articles, stats → Postgres (backend)
infra/       docker-compose (postgres+pgvector, redis, api, web), helm chart for k8s (backend)
```
