# syntax=docker/dockerfile:1
# API image. Build context = repo root:
#   docker build -f infra/api.Dockerfile .

# ---------------------------------------------------------------------------
# engine: Rust cdylib (libhacek_engine.so) for P/Invoke.
# engine/ does not exist yet, so this stage only produces an empty /engine-out
# (scratch + WORKDIR: no image pull, no RUN).
# To enable: delete the placeholder stage and uncomment the real one.
# Without the .so, Engine__Native=true is harmless: EngineSelector falls back
# to the managed policy when libhacek_engine cannot be loaded.
# ---------------------------------------------------------------------------
# FROM rust:1-bookworm AS engine
# WORKDIR /src/engine
# COPY engine/ .
# RUN cargo build --release --features ffi \
#  && mkdir -p /engine-out \
#  && cp target/release/libhacek_engine.so /engine-out/
FROM scratch AS engine
WORKDIR /engine-out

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
