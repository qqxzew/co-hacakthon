# Stack and why

Every technology has exactly one job it is best at. Nothing is here for decoration. If you are tempted to use one for another's job, stop and re-read this.

## The picture
```
phones / projector / admin
        │
   Ingress (k8s)  ── /api, /hub ─────────────────────────┐
        │ everything else                                │
        ▼                                                ▼
  SvelteKit (Node, SSR)  ── server-side fetch ──▶  .NET 10 API (SignalR + REST)
  portal SSR · game SPA ·                          rooms as actors · probes · AI check
  admin (BFF, holds admin token)                       │            │           │
                                                  P/Invoke      EF Core       Redis
                                                       ▼            ▼     (RAM only, TTL)
                                               Rust engine    PostgreSQL     room state +
                                               (same crate →  + pgvector     SignalR backplane
                                                WASM in browser) content + RAG
                                                                     │
                                                          Hackathon LLM (vision, embeddings)
```

## Roles

| Tech | Job | Why this one, and why it's fully used |
|---|---|---|
| **SvelteKit** (our main) | All web: SSR portal, game SPA, content admin, BFF | **SSR:** articles and the landing render instantly on 3G and are shareable/indexable. **Server load + form actions:** the frontend team builds the UI's server side itself. **BFF:** the admin token lives only on the SvelteKit server, never in a browser. Svelte's built-in transitions carry our contrast-driven UX. |
| **.NET 10** | Realtime brain: SignalR hub, room actors, scheduler, probes, scoring, reveal, AI-check pipeline | SignalR + a channel-based actor per room = lock-free concurrency, which .NET does best. Strong types mirror the contract. The backend dev knows C#. |
| **Rust** | The math engine, **one crate, two targets**: native library for .NET (P/Invoke) and WebAssembly for the browser | One implementation of Thompson sampling. The server runs the game with it. The `/jak-to-funguje` page runs the **same code** live in the browser: a million synthetic kids, the jury watches the algorithm learn. Rust is the one language that compiles cleanly to both, with no runtime. The offline simulator is a Rust binary from the same crate. |
| **PostgreSQL + pgvector** | Content **and** RAG in one database | Scenarios, articles, stats and brands with an approval flag set in the admin, plus embedding vectors for the AI check. One database instead of a relational DB + a separate vector DB. EF Core via Npgsql + Pgvector. **Never stores children's data.** |
| **Redis** (no persistence) | The system's volatile memory: room state with TTL + SignalR backplane | The TTL (3 h) enforces "children's data disappears" at the infrastructure level, not just as a promise. Room snapshots survive an API pod restart mid-lesson. The backplane makes several API replicas act as one. Runs with `--save "" --appendonly no`: nothing ever touches disk. |
| **Kubernetes** | Run replicas, scale on the school bell | All lessons in a district start at 8:00 → load comes in spikes. HPA adds API replicas for the bell. The organizers' infrastructure is k8s already. Locally the same images run in docker compose. |
| **Docker** | One image per service (web, api) | Same artifact in compose and k8s. |
| **Hackathon LLM** (OpenAI-compatible) | `gemma-4-31b` vision/chat, `qwen3-embedding-4b` embeddings | External; swapped for a self-hosted model in production by changing `Llm__BaseUrl`. |

## Boundaries (who talks to whom)
- **Browser → .NET** directly for `/hub` (SignalR, **WebSockets only**, so no sticky sessions and no cookies needed) and for public `/api/*` (game, AI check).
- **Browser → SvelteKit** for pages. SvelteKit server → .NET over the internal URL for SSR data and all `/api/admin/*` calls (it adds the admin token).
- **.NET → Rust** in-process via P/Invoke (`libhacek_engine.so`). No network hop.
- **.NET → Postgres:** content and vectors only. **.NET → Redis:** room state, backplane, room ownership leases.
- **Nobody** writes player data to Postgres, files or logs.

## Room ownership with several replicas
- Each room is owned by exactly one API replica: a Redis lease `room:{code}:owner` (renewed every 5 s, TTL 15 s).
- Commands arriving at another replica are forwarded to the owner over Redis pub/sub `room:{code}:cmd`.
- The owner snapshots room state to `room:{code}:state` (TTL 3 h) after every processed command.
- If the owner dies, its lease expires and the next replica that receives a command takes the lease, restores the snapshot and continues.
- The SignalR Redis backplane delivers events to clients connected to any replica.

## Fallbacks (the demo never depends on a showpiece)
| If this isn't ready | the system uses |
|---|---|
| Rust engine via P/Invoke | `ManagedThompsonPolicy` in C# behind the same `IPolicy` (verified by the same golden fixture) |
| WASM live-simulation page | a pre-rendered chart from the Rust simulator binary |
| Content admin | content seeded from `/content/*.json` at startup |
| Kubernetes | docker compose with one API replica (Redis still on) |
| Hackathon LLM down | AI check shows "služba je nedostupná" + the help links |

## What we deliberately don't use
- **A separate vector DB:** pgvector covers it.
- **Cookies in the kid-facing parts:** sessionStorage only. The admin area uses one httpOnly session cookie (strictly necessary).
- **Third-party CDNs/analytics:** everything self-hosted.
- **An ORM in the game path:** game state never touches EF.
