# syntax=docker/dockerfile:1
# Web image (SvelteKit, adapter-node). Build context = repo root:
#   docker build -f infra/web.Dockerfile .
# The frontend team owns web/; this file only builds it.

# ---------------------------------------------------------------------------
# engine-wasm: Rust -> WASM package consumed via the $engine alias (../engine/pkg).
# wasm-pack downloads wasm-bindgen-cli + wasm-opt at build time (needs network).
# wasm-pack options must come BEFORE --features (everything after goes to cargo).
# If this stage is skipped, the web build still works: the sim falls back to TS.
# ---------------------------------------------------------------------------
FROM rust:1-bookworm AS engine-wasm
RUN --mount=type=cache,target=/usr/local/cargo/registry \
    rustup target add wasm32-unknown-unknown \
 && cargo install wasm-pack --locked
WORKDIR /src/engine
COPY engine/Cargo.toml engine/Cargo.lock ./
COPY engine/src/ src/
COPY engine/tests/ tests/
RUN --mount=type=cache,target=/usr/local/cargo/registry \
    --mount=type=cache,target=/src/engine/target \
    wasm-pack build --target web --release --out-dir /engine-pkg --features wasm \
 && rm -f /engine-pkg/.gitignore

# ---------------------------------------------------------------------------
# build: pnpm via corepack (version from web/package.json "packageManager").
# ---------------------------------------------------------------------------
FROM node:24-alpine AS build
ENV CI=true
RUN corepack enable
WORKDIR /src/web
# pnpm-workspace.yaml carries install policy (minimumReleaseAgeExclude); without it pnpm rejects the lockfile.
COPY web/package.json web/pnpm-lock.yaml web/pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile
COPY contracts/ /src/contracts/
# $content alias (../content): avatars and brands catalogs used at build time.
COPY content/ /src/content/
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
