# infra

Local stack with the same images as k8s.

```bash
cd infra
cp .env.example .env                       # fill in Llm__ApiKey; .env is gitignored
docker compose up --build                  # postgres + redis + api
docker compose --profile web up --build    # + web (once web/ has package.json + pnpm-lock.yaml)
```

| Service  | Host port | Notes |
|----------|-----------|-------|
| api      | 5080      | liveness `/api/health`, readiness `/api/health/ready` (DB + Redis) |
| web      | 5173      | SvelteKit adapter-node (container port 3000), profile `web` |
| postgres | 127.0.0.1:5432 | pgvector; volume `hacek_pgdata` holds **content only** |
| redis    | 127.0.0.1:6379 | **RAM only**: `--save "" --appendonly no`, `/data` is tmpfs, no volume, no password (loopback only) |

Compose project name: `hacek` (network `hacek_default`). Each service gets only its own variables from `.env`
(explicit `environment:` lists, no `env_file`). `docker compose --env-file .env.example config` checks
interpolation and fails fast if `ConnectionStrings__Content` or `Cors__Origins` is missing.

`Cors__Origins` must list the public site origin outside Development, also for same-origin ingress: browsers
don't apply CORS to WebSockets, and the hub's Origin check would otherwise accept any site.

Running the API outside compose (`dotnet run` in `api/src/Hacek.Api`): `appsettings.Development.json` has no DB
password. Set the full connection string once with
`dotnet user-secrets set "ConnectionStrings:Content" "Host=localhost;Port=5432;Database=hacek;Username=hacek;Password=<yours>"`
or export `ConnectionStrings__Content`.

Player data (rooms, answers, engine state, reports) lives only in API memory and Redis; it is gone when the containers stop.
Seed content is baked into the api image at `/app/content` (`Content__Path`).
The Rust engine stages in `api.Dockerfile` / `web.Dockerfile` are placeholders until `engine/` exists; without `libhacek_engine.so` the API falls back to the managed policy.

## Single origin (proxy) and hosts without bridge networking
`--profile web` also starts `proxy` (Caddy, `infra/Caddyfile`): open **http://localhost:8088**; `/api` and `/hub`
(WebSockets) go to the api, everything else to web — the same routing as the k8s ingress. No access log (IPs).

If `docker run` fails with `failed to add the host <=> sandbox pair interfaces` (kernel updated, not rebooted),
use the host-network overlay; everything binds to 127.0.0.1:
```bash
docker compose -f docker-compose.yml -f docker-compose.hostnet.yml --profile web up --build
```
