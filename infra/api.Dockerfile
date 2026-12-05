# syntax=docker/dockerfile:1
# API image. Build context = repo root:
#   docker build -f infra/api.Dockerfile .

# ---------------------------------------------------------------------------
# engine: Rust cdylib (libhacek_engine.so) for P/Invoke. Lib target only
# (the sim binary and its chart feature are not needed in the image).
# If the .so fails to load at runtime, EngineSelector falls back to the
# managed policy, so the API never depends on it.
# ---------------------------------------------------------------------------
FROM rust:1-bookworm AS engine
WORKDIR /src/engine
COPY engine/Cargo.toml engine/Cargo.lock* ./
COPY engine/src/ src/
COPY engine/tests/ tests/
RUN --mount=type=cache,target=/usr/local/cargo/registry \
    --mount=type=cache,target=/src/engine/target \
    cargo build --release --locked --lib --features ffi \
 && mkdir -p /engine-out \
 && cp target/release/libhacek_engine.so /engine-out/

# ---------------------------------------------------------------------------
# restore-inputs: only the files restore depends on, so the restore layer is
# reused until a csproj/props/sln changes (new projects are picked up as-is).
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore-inputs
WORKDIR /src
COPY api/ api/
RUN find api -type f ! \( -name '*.csproj' -o -name '*.props' -o -name '*.targets' \
      -o -name '*.sln' -o -name '*.slnx' -o -name 'global.json' -o -iname 'nuget.config' \) -delete

# ---------------------------------------------------------------------------
# build: restore (cached), then publish Hacek.Api.
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY --from=restore-inputs /src/ ./
RUN dotnet restore api/src/Hacek.Api/Hacek.Api.csproj
COPY api/ api/
RUN dotnet publish api/src/Hacek.Api/Hacek.Api.csproj -c Release --no-restore \
      -o /out -p:UseAppHost=false

# ---------------------------------------------------------------------------
# runtime: aspnet (Ubuntu, has bash + ICU; the compose healthcheck uses bash
# /dev/tcp, so no curl/wget is needed). Runs as the image's non-root "app" user.
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# libgssapi-krb5-2: Npgsql/System.Net.Security probe GSSAPI at connect and log an error without it.
RUN apt-get update \
 && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_HTTP_PORTS= \
    Content__Path=/app/content \
    DOTNET_NOLOGO=1
COPY --from=build /out/ ./
# libhacek_engine.so lands next to Hacek.Api.dll, where DllImport probes first.
COPY --from=engine /engine-out/ ./
# Seed content (scenarios, brands, articles, stats) read at startup.
COPY content/ /app/content/
# RAG source embedded at startup next to the seed content (.dockerignore keeps only this file of docs/).
COPY docs/research.md /app/content/research.md
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hacek.Api.dll"]
