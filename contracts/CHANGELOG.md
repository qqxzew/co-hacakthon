# Contract changelog

Newest first. Every contract PR adds an entry: date, what changed, who must act.

## v1-draft.2 — 2026-12-04
- `openapi.yaml`: admin API `/api/admin/{scenarios,articles,stats}` with the `X-Admin-Token` security scheme (server-to-server only), plus the `ScenarioRecord` and `ArticleRecord` schemas.
- New fixture `admin-scenario.json`.
- **Frontend (B):** build `/admin` against mocks.
- **Backend:** implement after M7.

## v1-draft — 2026-12-04
- Initial contract: `realtime.ts` (hub methods and events), `openapi.yaml` (rooms, report, articles, stats, check), fixtures.
- **Frontend:** build the mocks from `fixtures/mock-lesson.json`.
- **Backend:** implement against this; freeze it as v1 after the first review.
