# syntax=docker/dockerfile:1
# Web image (SvelteKit, adapter-node). Build context = repo root:
#   docker build -f infra/web.Dockerfile .
# The frontend team owns web/; this file only builds it.

# ---------------------------------------------------------------------------
# engine-wasm: Rust -> WASM package consumed via the $engine alias (../engine/pkg).
# engine/ does not exist yet; this placeholder produces an empty /engine-pkg.
# To enable: delete the placeholder stage and uncomment the real one.
# ---------------------------------------------------------------------------
# FROM rust:1-bookworm AS engine-wasm
# RUN rustup target add wasm32-unknown-unknown && cargo install wasm-pack --locked
# WORKDIR /src/engine
# COPY engine/ .
# RUN wasm-pack build --target web --features wasm --out-dir /engine-pkg
FROM node:24-alpine AS engine-wasm
RUN mkdir -p /engine-pkg

# ---------------------------------------------------------------------------
# build: pnpm via corepack (version from web/package.json "packageManager").
# ---------------------------------------------------------------------------
FROM node:24-alpine AS build
ENV CI=true
RUN corepack enable
WORKDIR /src/web
COPY web/package.json web/pnpm-lock.yaml ./
RUN pnpm install --frozen-lockfile
COPY contracts/ /src/contracts/
COPY --from=engine-wasm /engine-pkg/ /src/engine/pkg/
COPY web/ ./
# Public values may be read via $env/static/public at build time.
ARG PUBLIC_API_URL=/
ARG PUBLIC_MOCK=false
ENV PUBLIC_API_URL=$PUBLIC_API_URL PUBLIC_MOCK=$PUBLIC_MOCK
RUN pnpm run --if-present gen:api \
 && pnpm build \
 && pnpm prune --prod

# ---------------------------------------------------------------------------
# runtime: plain node, non-root.
# ---------------------------------------------------------------------------
FROM node:24-alpine AS runtime
WORKDIR /app
ENV NODE_ENV=production HOST=0.0.0.0 PORT=3000
COPY --from=build --chown=node:node /src/web/package.json ./
COPY --from=build --chown=node:node /src/web/node_modules/ ./node_modules/
COPY --from=build --chown=node:node /src/web/build/ ./build/
USER node
EXPOSE 3000
CMD ["node", "build/index.js"]
