# Contract changelog

Newest first. Every contract PR adds an entry: date, what changed, who must act.

## v1.3.2 — 2026-12-05 (fixtures copy only)
- Fixtures: `report-small.json` `recommendation` starts with the advice (the server's real template for lossFear + friend), no longer with the under-10-players sentence, which the report page shows as its own notice from `numbersShown`. `faq-items.json` `faq-teacher-3` drops the same repeated sentence. Shapes and version headers unchanged.
- **Frontend:** nothing to change. **Backend:** report recommendation and `content/faq.json` match.

## v1.3.1 — 2026-12-05 (doc fix)
- `realtime.ts`: `RoundEndedHost.blitzCounts` counts **students only**: `null` when fewer than 10 students took part (was "`players` < 10", which counted a teacher who joined with `teacherToken`), and the teacher's own swipe is excluded from the counts. Same base as `RevealHost` and `Report` (root CLAUDE.md rule 7). Shape unchanged. Version headers → v1.3.1.
- **Frontend:** nothing to change (still: draw bars only when `blitzCounts` is an object). **Backend:** count students only.

## v1.3 — 2026-12-05 (additive)
- `openapi.yaml`: `Report.endedAt` (required `Iso`): when the lesson ended (EndLesson); a report fetched in reveal/warm before EndLesson carries the time it was built. `POST /api/rooms` documents **429** (`rateLimited` + `retryAfter`, per-client create limit) and **503** (`unavailable`, server room cap reached). `Problem.code` lists `unavailable`.
- `realtime.ts`: `RoundEndedHost.blitzCounts?: Record<Id, { fake: Int; real: Int }> | null`: blitz rounds only (key omitted on other kinds), cardId → players who marked the card fake/real; `null` when `players` < 10 (privacy rule) and on personal blitz rounds. Resync header: `paused` also rejects `StartVideo`, `StartQuiz`, `StartWarm` (matches `hub-errors.json` and the server; doc fix only). Version header → v1.3.
- Fixtures: `report.json`, `report-small.json` + `endedAt`; `round-ended-host-blitz.json` + `blitzCounts`; new `round-ended-host-blitz-small.json` (6 players, `blitzCounts: null`); `mock-lesson.json` blitz round r4 + `blitzCounts`.
- **Frontend:** show `endedAt` on the teacher report; draw per-card fake/real bars on the host blitz result when `blitzCounts` is an object (hide them when null or absent); on POST /api/rooms 429 show a countdown from `retryAfter`, on 503 a "server is full, try later" message. **Backend:** emit `endedAt`, `blitzCounts`, and `retryAfter` on the room-create 429.

## v1.2 — 2026-12-05 (additive)
- `openapi.yaml`: `Problem.retryAfter?` (integer seconds), sent only with 429 `rateLimited` (`/api/check`, `/api/check/ask`), mirroring the `Retry-After` header.
- Fixture: `problem-rate-limited.json`.
- **Frontend:** show a countdown on /kontrola when `retryAfter` is present. **Backend:** emit it.

## v1.1 — 2026-12-05 (additive)
- `openapi.yaml`: `GET /api/news` → `NewsItem[]` (real scam warnings, official sources, newest first, `limit`), `GET /api/faq` → `FaqItem[]` (`audience` filter: teacher | parent | student). Free-form questions stay on `/api/check/ask`.
- Fixtures: `news-items.json` (NewsItem[]), `faq-items.json` (FaqItem[]).
- Content seed: `content/news.json`, `content/faq.json`. Admin endpoints for them: later, additive.
- **Frontend B:** build `/novinky` and the FAQ blocks. **Backend:** implement with the content endpoints.

## v1 — 2026-12-04 (freeze)
Reviewed against product.md and api/CLAUDE.md. After this, additive changes only (see realtime.ts header).

**realtime.ts**
- Conventions: `Iso` always with milliseconds; `Int` for integers; `?` = omitted, `| null` = always present.
- **Errors:** `HubErrorCode`; every hub method rejects with `HubException(code)`. `kicked`/`roomEnded` are terminal. Unknown codes = `invalid`.
- **Breaking:** `Join(req: JoinRequest)` takes one object (`teacherToken: string | null`); SignalR can't bind optional positional args.
- **Breaking:** `Answer` → `{ final }` (rejects instead of `accepted:false`); re-answering allowed for tapFlag/liveChat/var/team. `Buy` → `{ total }`. `RespondAsk` → `{ pointsGained }`. `ProbeAction` → `{ askId | null }` (gift 'ask'). `Verify(roundId, cardId | null)`.
- **Resync rule:** after Join/HostJoin and after resume, the server re-sends current state as normal events; events are idempotent by id. A pause shifts every deadline (incl. hard reveal).
- `JoinResult` + `worlds`, `phaseEndsAt`, `paused`, `sound`, `photoTile`. `HostState` + `phaseEndsAt`, `paused`, `videoUrl`.
- Rounds: `RoundStartedPlayer` + `team`, `answered`; `RoundStartedHost` + `teams`; `RoundEnded*` + `correctItemId` (var), `fakeCardIds` (blitz), `teamScores`; host + `stopCounts`; player + `cardResults`. `Breakdown` named type. Team maps are `Partial<Record<TeamColor, Int>>`.
- Shop/inventory: `ShopItemId = cheapVerify | shield | x2` (**removed** `xray`, `silent`: never specified). New `Inventory` event.
- Ask: `AskRequest` + `expiresAt`; `AskResolved` + `fromNick`, `sentIt: boolean | null`.
- `RevealHost.counters` → `{ label, share }` (rounded to 0.1, null < 10 players; exact counts broke the 10 % rule). + `pointsReturned` (class total, nullable), `bonusPerProbe`.
- One `PhaseChanged` type (`videoUrl?` host only). Lag timing documented. Avatar/cosmetic/badge ids → `content/avatars.json`.

**openapi.yaml**
- Valid OpenAPI 3.1 (every response has a description). Errors: `Problem` (application/problem+json) with `code`; validation is **400** everywhere (was 422 for admin/check).
- `Scenario`, `Zone`, `ScenarioItem`, `Option`, `Breakdown` modelled (were `type: object`).
- Admin: `ScenarioInput`/`ArticleInput` request bodies (no `approved`/`updatedAt`); `POST …/{id}/approve`; any edit resets `approved`; `GET /api/admin/articles/{slug}`; stats get `id` + per-item CRUD + approval (`StatRecord`); 401/404/409 everywhere.
- `ScenarioRecord` + `isScam`, `options`, nullable `trigger`; `kinds` no longer includes `domain` (built from brands.json).
- Report: shares 0..1 defined; `topActions[].rank`. Check: 415/429/503; `CheckAskChunk.error`. Renamed `AskRequest`/`AskChunk` → `CheckAskRequest`/`CheckAskChunk` (clash with realtime `AskRequest`). `/api/health/ready`. Room code pattern excludes I/O/0/1.

**fixtures**
- Fixed round ids, one-letter lookalikes, 45 s probe spacing, mixed time formats; `scenario-vinted-dpd.json` → `scenario-wearly-dpx.json`. All times in `mock-lesson.json` relative. New fixtures for every union variant and null path; file name → type table in `fixtures/README.md`; `hub-errors.json`.

**Who must act:** Frontend A + B: regenerate `openapi.d.ts`, update mocks to the new response shapes, `Join({ code, sessionId, teacherToken })`, branch on `HubErrorCode`, implement idempotent events / resync, `counters[].share`. Backend: implement against v1.

## v1-draft.2 — 2026-12-04
- `openapi.yaml`: admin API `/api/admin/{scenarios,articles,stats}` with the `X-Admin-Token` security scheme (server-to-server only), plus the `ScenarioRecord` and `ArticleRecord` schemas.
- New fixture `admin-scenario.json`.
- **Frontend (B):** build `/admin` against mocks.
- **Backend:** implement after M7.

## v1-draft — 2026-12-04
- Initial contract: `realtime.ts` (hub methods and events), `openapi.yaml` (rooms, report, articles, stats, check), fixtures.
- **Frontend:** build the mocks from `fixtures/mock-lesson.json`.
- **Backend:** implement against this; freeze it as v1 after the first review.
