# Hodina s háčkem

A scam-awareness lesson game for kids aged 13–15 (Co-Hackathon 2026, Policie ČR).

- **Start here:** `CLAUDE.md`. Frontend: `web/CLAUDE.md`. Backend: `api/CLAUDE.md`.
- **Spec:** `docs/product.md`. **Stack + why:** `docs/stack.md`. **Plan:** `docs/plan.md`. **Contract:** `contracts/`.

## Running it
- **Frontend only (mocks):** `cd web && PUBLIC_MOCK=true pnpm dev`
- **Full stack:** `cd infra && cp .env.example .env && docker compose up --build` (postgres+pgvector, redis, api, web)
- **Engine:** `cd engine && cargo test && cargo run --release --bin sim -- --kids 100000`
