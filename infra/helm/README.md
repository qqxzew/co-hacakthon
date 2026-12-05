# Helm chart `hacek`

Same images as `infra/docker-compose.yml`. Resources are named `<fullname>-<component>`; `<fullname>` is the
release name if it contains `hacek` (release `hacek` → `hacek-api`), else `<release>-hacek`. The chart deploys:

| Component | Kind | Notes |
|---|---|---|
| api | Deployment + Service + HPA (CPU 60 %, 2–10) + PDB (minAvailable 1) | readiness `/api/health/ready`, liveness `/api/health`, spread across nodes, `POD_NAME` via downward API |
| web | Deployment + Service | `PRIVATE_API_URL=http://<fullname>-api:8080`, `PUBLIC_API_URL=/`, `ORIGIN=<scheme>://<host>` |
| redis | Deployment + Service | **RAM only**: `--save "" --appendonly no`, `/data` is a `medium: Memory` emptyDir, no PVC |
| postgres | StatefulSet + Service + PVC | pgvector, **content only**. `postgres.enabled=false` + `externalDatabase.connectionString` for a managed DB |
| ingress | Ingress (`className: nginx`) | `/api`, `/hub` → api, `/` → web; WebSocket timeouts 3600 s, access log off |
| networkpolicy | NetworkPolicy | only api pods reach Redis and Postgres |

All pods run non-root with a read-only root filesystem, no service account token and all capabilities dropped.

## Secrets
Never in a values file. The chart creates one Secret from `--set-string` values, or uses yours:

```bash
--set-string secrets.llmApiKey="$Llm__ApiKey"      # empty = AI check answers "služba je nedostupná"
--set-string secrets.adminToken=...,secrets.adminPassword=...,secrets.postgresPassword=...
```

Empty admin token, admin password and Postgres password are generated on install and kept on upgrade.
Read the admin password with the command printed in the install notes.

Bring your own Secret with `--set secrets.existingSecret=<name>`. It needs these keys:
`ConnectionStrings__Content`, `Llm__ApiKey`, `Admin__Token`, `PRIVATE_ADMIN_PASSWORD`, plus `POSTGRES_PASSWORD`
when `postgres.enabled` (and the connection string must use that password, host `<fullname>-postgres`).

## Local cluster (kind)

```bash
# 1. Build the images (context = repo root)
docker build -f infra/api.Dockerfile . -t hacek-api:dev
docker build -f infra/web.Dockerfile . -t hacek-web:dev

# 2. Cluster with ports 80/443 mapped to the ingress controller
cat <<'EOF' | kind create cluster --name hacek --config=-
kind: Cluster
apiVersion: kind.x-k8s.io/v1alpha4
nodes:
  - role: control-plane
    labels: { ingress-ready: "true" }
    extraPortMappings:
      - { containerPort: 80, hostPort: 80 }
      - { containerPort: 443, hostPort: 443 }
EOF
kubectl apply -f https://raw.githubusercontent.com/kubernetes/ingress-nginx/main/deploy/static/provider/kind/deploy.yaml

# 3. Load the images (no registry needed; values-dev.yaml uses tag "dev", pullPolicy IfNotPresent)
kind load docker-image hacek-api:dev hacek-web:dev --name hacek

# 4. Install
set -a; source infra/.env; set +a
helm upgrade --install hacek infra/helm/hacek -f infra/helm/hacek/values-dev.yaml \
  --set-string secrets.llmApiKey="$Llm__ApiKey"
```

Open http://hacek.localtest.me (resolves to 127.0.0.1).

**k3d** instead of kind: `k3d cluster create hacek -p "80:80@loadbalancer"`, then
`k3d image import hacek-api:dev hacek-web:dev -c hacek`. k3d ships Traefik: either install ingress-nginx, or add
`--set ingress.className=traefik --set-json 'ingress.annotations={}'` (Traefik proxies WebSockets and keeps
access logs off by default).

The HPA needs metrics-server (on kind: install it with `--kubelet-insecure-tls`). Without it the api stays at
`minReplicas`.

## Demo: kill an API pod mid-lesson

```bash
kubectl get pods -l app.kubernetes.io/instance=hacek,app.kubernetes.io/component=api \
  --field-selector=status.phase=Running -o name | head -n 1 | xargs kubectl delete
kubectl get pods -l app.kubernetes.io/component=api -w
```

The lesson keeps going. A normal delete is graceful: after the preStop sleep the pod closes its hub connections,
writes a final `room:{code}:state` snapshot of each room it owns and releases the room leases; another replica
restores each room at once (handoff) and the clients reconnect and resume with their sessionId. A crash
(`--grace-period=0 --force`, OOM kill) skips that: the dead replica's lease (`room:{code}:owner`, TTL 15 s) expires
and the next replica that gets a command for the room restores it; calls for the room wait up to that long.
Calls arriving at a replica that does not own the room are forwarded to the owner over Redis pub/sub, and events
reach every replica over the SignalR Redis backplane (`Redis__Backplane=true`). The PDB keeps at least one api
pod during voluntary disruptions (node drains); the Deployment replaces the killed pod.

## Logging and client IPs
Root CLAUDE.md rule 6: no IP addresses in logs. The Ingress sets `nginx.ingress.kubernetes.io/enable-access-log: "false"`.
The controller's own logs are cluster-wide, so on a shared cluster also set in the ingress-nginx ConfigMap
`disable-access-log: "true"` and `error-log-level: "crit"` (nginx error lines include `client: <ip>`), or the
equivalent for your controller.

## Check the chart

```bash
docker run --rm --network host -v "$PWD/infra/helm":/charts -w /charts alpine/helm:3 lint hacek
docker run --rm --network host -v "$PWD/infra/helm":/charts -w /charts alpine/helm:3 template t hacek -f hacek/values-dev.yaml
```
