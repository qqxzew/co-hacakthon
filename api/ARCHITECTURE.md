# Game backend architecture (build steps 3–6)

Rooms + hub, game loop (common and personal rounds), managed engine + probes, reveal + report.
Specs this implements: `api/CLAUDE.md` (Room model, Lesson schedule, Probes, Engine, Scoring, Reveal and
report builders, Content), `docs/product.md` §2–7, root `CLAUDE.md` hard rules, `contracts/realtime.ts`
(header: errors, resync, semantics), `contracts/openapi.yaml`, `contracts/fixtures/`.
**If this document and the contract disagree, the contract wins** (report it; don't adapt silently).

The C# contracts between slices already exist and compile: interfaces, records, enums and stubs that throw
`NotImplementedException`. Implement inside your own files; change a cross-slice signature only through the
integrator (see "Change protocol").

---

## 1. Slice map

| Key | Owns (exact list in §17 JSON) | Delivers |
|---|---|---|
| `rooms-hub` | `Features/Rooms/{CreateRoom,GetRoom}.cs`, `Features/Game/{GameHub,SignalRRoomOutput,NickGenerator,HubValidation}.cs`, `Infrastructure/Rooms/**`, `Infrastructure/Realtime/HubGroups.cs` | REST create/get room, the hub (validation, routing, error mapping, rate limit), SignalR output pump + groups, connection map, registry (create/restore/tombstones), snapshot stores, nick generator |
| `rounds-scoring` | `Features/Game/Rounds/**`, `Features/Game/Scoring/**`, `Features/Game/Domain/LessonScheduler.cs` | Round plan, content selection, round start/answer/verify/close, round views, chests, shop, scoring, ranking, leaderboard |
| `content` | `Infrastructure/Content/**` | `IContentCatalog` (Postgres → JSON fallback, cache), JSON catalog, seeder |
| `engine` | `src/Hacek.Engine/**`, `Infrastructure/Engine/**` | Managed engine (Beta updates, θ sampler, Thompson/Rule/ClassBandit), EngineSelector, golden tests |
| `probes` | `Features/Game/Probes/**` | Probe scheduler, payload library (Czech), probe actions/expiry, lookalikes, asks (AskFriend + gift ask), context text |
| `reveal-report` | `Features/Game/Reveal/**`, `Features/Reports/{GetReport,ReportBuilder}.cs` | RevealHost/RevealPlayer builders, chain sentences, labels, badges, report builder + endpoint |
| `integrator` | `Features/Game/Domain/**` except `LessonScheduler.cs`, `Features/Game/GameSetup.cs`, `Program.cs`, `appsettings*.json`, `Hacek.Api.csproj`, shared test kit, e2e tests, this file | Room command handlers (wiring every slice), resync, DI, hub mapping, end-to-end tests |

**Read-only for everyone:** `Features/Game/Contracts.cs`, `Features/Game/HubErrors.cs`, `Features/*/…Contracts.cs`,
`Infrastructure/Contracts/**`, `Infrastructure/Json/**`, `Infrastructure/Time/IClock.cs`, `contracts/**` (frozen v1.1),
`content/**`. **Not in this plan (other agents):** `Features/Admin`, `Features/Check`, `Features/Articles|Stats|News|Faq`,
`Infrastructure/{Admin,Llm,Vectors}`, `src/Hacek.Database/**` (no new migrations in this phase).

Dependency direction (purity rule): `Features/Game/{Domain,Rounds,Probes,Scoring,Reveal}`, `NickGenerator.cs`,
`Features/Reports/ReportBuilder.cs` reference **no ASP.NET** (`Microsoft.AspNetCore.*`). They may use
`Infrastructure/Content` records, `Infrastructure/Contracts`, `Infrastructure/Json`, `Infrastructure/Time`,
`Hacek.Engine`, `Microsoft.Extensions.Logging/Options`. Only `GameHub.cs`, `SignalRRoomOutput.cs`, endpoint
files, `GameSetup.cs` and `Infrastructure/Rooms` touch ASP.NET/Redis.

```
GameHub ──(commands)──▶ Room (actor, Domain) ──▶ RoundFlow / Scorer / Chests / Shop      (rounds-scoring)
   ▲                       │  │  │            ──▶ ProbeFlow / Asks / Lookalike            (probes)
   │                       │  │  │            ──▶ RevealBuilder, ReportBuilder            (reveal-report)
RoomRegistry ◀─ lifetime ──┘  │  └─▶ IEngine (Hacek.Engine via EngineSelector)            (engine)
   │                          └────▶ IRoomOutput ─▶ SignalRRoomOutput ─▶ IHubContext       (rooms-hub)
   └─▶ IContentCatalog (content) · ISnapshotStore (Redis / memory)
```

---

## 2. Room actor (`Domain/Room.cs`, done except handlers)

- One `Room` per lesson. `Channel<RoomCommand>` (unbounded, single reader). The loop builds a `RoomContext`
  per command (`Now` = clock truncated to ms, seeded `IRandom`, content snapshot, output, options, engine),
  calls `Dispatch`, then: **mark the snapshot dirty** (unless the command was rejected, is read-only — `DrainCmd`,
  `GetRoomInfoCmd`, `GetReportCmd`, `ResyncConnectionCmd` — or is `ReactCmd`) → **reply** → **re-arm the timer**.
  Phase/step/round/pause/roster changes are serialized at once, other changes at most every `SnapshotCoalesceMs`;
  a background writer saves the latest bytes (latest wins), so Redis latency never delays the loop. `DrainCmd`
  flushes and waits for the writer. A fired timer is disarmed before its Tick runs (re-armed even for the same
  deadline). A Tick that keeps throwing backs off (100 ms doubling to 5 s) and after 3 tries cuts the quiz to the
  reveal; error logs are rate-limited.
- `RoomRequest<T>.Reply` is a `TaskCompletionSource<T>` (async continuations). `GameException(code)` → the
  caller gets that code; any other exception → logged as type + stack only (messages may contain ids) and the
  caller gets `invalid`.
- **Validate first, then mutate.** A handler that throws `GameException` must not have changed state.
- No locks anywhere in Domain/Rounds/Probes/Scoring/Reveal: they run only on the loop.
- `ctx.CloseRequested = true` → after replying, the room completes its channel, fails queued commands with
  `roomEnded`, disposes the timers, drops pending snapshot writes, `IRoomOutput.Close()`,
  `IRoomLifetime.RoomClosed(RoomClosure)` (registry removes, tombstones, deletes Redis keys after the in-flight
  write settled). No snapshot is written.
- `Room.DisposeAsync` (process shutdown) writes the latest state and keeps the snapshot for restore.
- Restore: registry loads `room:{code}:state` → `RoomStateJson.Deserialize` → `IRoomFactory.Create` → `Start()`,
  which posts one `TickCmd`: overdue deadlines are processed at once, then the timer is armed from absolute times.
  `PlayerState.Connected` is informational only; clients reconnect and resync.

### Commands (`Domain/Commands.cs`)
Player: `JoinCmd(JoinRequest, ConnectionId)`, `RerollNickCmd`, `SetAvatarCmd`, `SetWorldsCmd`, `AnswerCmd`,
`VerifyCmd`, `AskFriendCmd`, `RespondAskCmd`, `OpenChestCmd`, `BuyCmd`, `ProbeActionCmd`, `ReactCmd` (no reply),
`HelpRequestCmd`. Host: `HostJoinCmd(HostToken, ConnectionId)`, `StartVideoCmd` … `EndLessonCmd`, `KickCmd`.
System: `TickCmd`, `ResyncConnectionCmd(ConnectionId, Role, PlayerId?)`, `DisconnectedCmd`, `GetRoomInfoCmd`,
`GetReportCmd(HostToken)`, `DrainCmd`. Player commands carry the **playerId resolved by the hub** from the
connection map; the room still checks the player exists (`invalid` otherwise).

### State (`Domain/RoomState.cs`, done)
Plain serializable class tree, HacekJson rules (`RoomStateJson`), proven by `RoomStateJsonTests`. Holds players,
sessionId→playerId, kicked sessions, phase + `PhaseEndsAt`, pause (`IsPaused`, `PausedAt`, `TotalPausedMs`), quiz
(plan, step machine, current round incl. per-player content + answer keys + submissions, history), scores,
inventories, engine arms per player (`PlayerArms`), probe book (open, pending, delivered count, next scan),
per-player event log, asks, chests, emoji window, help flag, built reveal, RNG seed + counter, id counters.
Tokens only as SHA-256 hashes (`RoomTokens`). Snapshot size is bounded: personal content exists only for the
current round (history keeps `RoundSummary`).

**State ownership (who writes what):**

| Fields | Writer |
|---|---|
| `Phase`, `PhaseEndsAt`, `Pause`, `EndedAt`, `Players` add/remove, `Sessions`, `KickedSessions`, `Quiz.Step/StepEndsAt/NextPlanIndex/Current/StartedAt/HardRevealAt`, `Emoji`, `HelpRequested`, `Reveal`, `PlayerState.{Nick,RerollsLeft,Avatar,Worlds,Connected,LastReactAt}` | integrator (handlers) |
| `Quiz.Plan` | `LessonScheduler.BuildPlan` (called by integrator) |
| `RoundState` contents, `Quiz.History`, `Quiz.SeenCommonScenarioIds`, `PlayerState.{Score,CorrectStreak,WrongStreak,LockedUntil,Inventory,Rank,PrevRank,LastRankImprovedAt,PersonalRounds,SeenScenarioIds,QuizLog}`, `Chests` | rounds-scoring |
| `PlayerState.PointsLostToProbes` | `Scorer.ApplyProbePenalty` / `ReturnProbePoints` only |
| `PlayerState.Arms` | only through `IEngine.Update/Pick` (any slice calling the engine) |
| `Probes`, `Asks`, `PlayerState.{ProbeCount,LastProbeAt,NextProbeAt,ChestProbeWanted,LagWanted,PhotoClicked,EventLog,GiftLookalike}` | probes (`Chests.MaybeOffer` reads and clears `ChestProbeWanted`) |
| `PlayerState.Cosmetics` | reveal-report (only when entering reveal) |

---

## 3. Timers and pause

- **One timer per room.** After every command the room computes `Deadlines.Next(state)` (done) and, if it
  changed, disposes the old handle and calls `ITimerFactory.Schedule(next, () => Post(TickCmd))`.
- `Deadlines.Next` = min of: `ExpiresAt` (3 h TTL), `EndedAt + EndedLingerMinutes`, and — only when not paused —
  `PhaseEndsAt` (video auto-start / hard reveal), `Quiz.StepEndsAt`, current round `EndsAt`, open probe
  `ExpiresAt`, pending probe `DueAt`, `Probes.NextScanAt`, ask `ExpiresAt`, chest `ExpiresAt`, `Emoji.FlushAt`.
- **Tick contract:** after a Tick no processed deadline may remain ≤ `Now` (clear it or move it). If one does,
  the room retries at `Now + 100 ms` (safety net, not a mechanism).
- `NextProbeAt` is an eligibility threshold, **not** a deadline; the probe scheduler runs on `NextScanAt`.
- **Pause:** `IsPaused = true`, `PausedAt = Now`; `Deadlines.Next` then returns only lifetime deadlines.
  **Resume:** `delta = Now − PausedAt`; `Deadlines.ShiftForPause(state, delta, PausedAt)` shifts every deadline
  > `PausedAt` (unlockAt, endsAt, phase endsAt incl. hard reveal, step, shop, probe/ask/chest expiry, pending
  probes, scan, locks, `NextProbeAt`, emoji flush); `TotalPausedMs += delta`; then `Paused{false}` + resync to the
  room. Pause while paused / Resume while running = no-op (resolve OK). Adding a deadline field = update both
  methods in `Deadlines.cs`.
- Production: `SystemTimerFactory` (one-shot `System.Threading.Timer`, +2 ms slack). Tests:
  `tests/…/Infrastructure/FakeTimerFactory.AdvanceAsync(by, room.DrainAsync)` fires due callbacks in order and
  drains after each, so a whole lesson runs deterministically in milliseconds.

---

## 4. Output, groups, connection map

- `IRoomOutput` (Domain) with typed envelopes `HostEvent` / `PlayerEvent` (`Domain/RoomEvents.cs`, done): each
  factory pairs the realtime.ts event name with its payload record.
- Targets: `ToHost` → `room:{code}:host`; `ToAllPlayers` → `room:{code}:players`; `ToPlayer(id)` →
  `player:{code}:{playerId}`; `ToHostConnection` / `ToPlayerConnection` (resync); `AttachHost`, `AttachPlayer`,
  `DetachPlayer` (kick), `Close`. Names: `Infrastructure/Realtime/HubGroups`.
- **Non-blocking, order-preserving:** `SignalRRoomOutput` enqueues to a per-room `Channel<Func<Task>>`; one pump
  awaits each `SendAsync` / `Groups.Add|RemoveFromGroupAsync` in order. `Attach*` is queued like an event, so every
  event emitted after it reaches the new connection (no join race). Send failures: log room code + event name.
- `ConnectionMap` (rooms-hub): connectionId → `(code, role, playerId?)`. Written on `Attach*`, cleared on
  `DetachPlayer`, `Close`, disconnect. **Authoritative caller identity for the hub** (Context.Items is a cache).
  A kicked connection is gone from the map, so its calls fail as `invalid` (hub-errors.json comment).
- Multiple connections per player (two tabs) and multiple host connections are allowed.

---

## 5. Hub (`Features/Game/GameHub.cs`)

Untyped `Hub` implementing `IPlayerHub` + `IHostHub` (event sets differ per role, so events go out through
`SignalRRoomOutput` with names from `IHostClient`/`IPlayerClient`). Each method:

1. **Rate limit** (`HubRateLimiter`, per connection, burst 10, 5/s): player methods, `Join`, `HostJoin`,
   `HelpRequest` → `rateLimited`. `React` → dropped silently. Host lesson commands are not limited.
2. **Shape validation** (`HubValidation`) → `invalid`: ids non-empty ≤ 64 `[A-Za-z0-9_-]`; `slot` 0..2; bet
   `percent` 0..100; worlds distinct ≤ 6 defined values; answer non-null, swipe marks 1..10 distinct; `sessionId`
   UUID; `teacherToken` null or ≤ 64 chars; `code` upper-cased then `^[A-HJ-NP-Z2-9]{6}$` (malformed →
   `roomNotFound`).
3. **Resolve caller:** `Join`/`HostJoin` resolve the room by code (`RoomRegistry.GetOrRestoreAsync`; missing →
   tombstoned ? `roomEnded` : `roomNotFound`). Every other method: connection map → role must match (player
   method from a host connection or vice versa → `invalid`; not joined → `invalid`); room missing → `roomEnded`.
4. **Send** the command (`room.SendAsync`) and map `GameException.Code.ToHubException()`. Never leak other
   exception text (`EnableDetailedErrors=false`).
5. After a successful `Join`/`HostJoin` the hub posts `ResyncConnectionCmd` (fire-and-forget) and returns the
   result. The resync events are therefore usually delivered right after the invocation result but may arrive
   before it; clients handle both (events are idempotent by id, JoinResult carries phase/paused).
6. `OnDisconnectedAsync`: post `DisconnectedCmd`, remove from map and rate limiter. Never log connection ids.

### Hub error policy (must equal `contracts/fixtures/hub-errors.json`; check order top-down)

Common prefix for every in-room method: `rateLimited` (where listed) → `invalid` (shape, not joined, role) →
`roomEnded` (room closed or phase `ended`) → `paused` (only for methods listing it) → `wrongPhase` → specific.

| Method | Phases | Specific checks (in order) | Codes |
|---|---|---|---|
| Join | not ended | kicked session → `kicked`; known session → resume (OK in any phase); new: phase ∉ {lobby, video, quiz} or ≥ MaxPlayers → `notAccepting`; teacherToken given and wrong → `badToken` | roomNotFound, roomEnded, notAccepting, kicked, badToken, rateLimited, invalid |
| RerollNick | lobby, video | rerollsLeft 0 → `noRerollsLeft` | roomEnded, wrongPhase, noRerollsLeft, rateLimited, invalid |
| SetAvatar | lobby, video, quiz | skin/animal id not in avatars.json → `invalid`; photo with traps off → `invalid` | roomEnded, wrongPhase, rateLimited, invalid |
| SetWorlds | lobby, video, quiz | — | roomEnded, wrongPhase, rateLimited, invalid |
| Answer | quiz | `RoundFlow.Answer`: roundOver → notUnlocked → locked → alreadyAnswered → invalid | roomEnded, wrongPhase, paused, roundOver, notUnlocked, locked, alreadyAnswered, rateLimited, invalid |
| Verify | quiz | roundOver; invalid (domain, cardId rules) | roomEnded, wrongPhase, paused, roundOver, rateLimited, invalid |
| AskFriend | quiz | roundOver; invalid (no classmate behind sender, already asked) | roomEnded, wrongPhase, paused, roundOver, rateLimited, invalid |
| RespondAsk | any | unknown/expired/not addressed to caller → `expired` | roomEnded, paused, expired, rateLimited, invalid |
| OpenChest | quiz | unknown/expired/other's chest → `expired` | roomEnded, wrongPhase, paused, expired, rateLimited, invalid |
| Buy | quiz | shop not open → `shopClosed`; score < price → `notEnoughPoints`; cheapVerify owned → `invalid` | roomEnded, wrongPhase, paused, notEnoughPoints, shopClosed, rateLimited, invalid |
| ProbeAction | any | unknown/acted/expired/other's probe → `expired`; action not allowed for kind → `invalid` | roomEnded, paused, expired, rateLimited, invalid |
| React | any | never rejects; not joined / over 1 per 10 s / ended → dropped | — |
| HelpRequest | any (also paused) | — | roomEnded, rateLimited, invalid |
| HostJoin | not ended | token mismatch → `badToken` | roomNotFound, roomEnded, badToken, rateLimited, invalid |
| StartVideo | lobby | — | roomEnded, wrongPhase, paused, invalid |
| StartQuiz | lobby, video | — | roomEnded, wrongPhase, paused, invalid |
| Pause | video, quiz, reveal | paused → no-op | roomEnded, wrongPhase, invalid |
| Resume | video, quiz, reveal | running → no-op | roomEnded, wrongPhase, invalid |
| SkipRound | quiz | — | roomEnded, wrongPhase, paused, invalid |
| RevealNow | quiz | — | roomEnded, wrongPhase, paused, invalid |
| StartWarm | reveal | — | roomEnded, wrongPhase, paused, invalid |
| Kick | not ended (also paused) | unknown playerId → `invalid` | roomEnded, invalid |
| EndLesson | any | `PhaseChanged{ended}`, then the room is disposed (later calls → roomEnded) | roomEnded, invalid |

While paused, only Pause, Resume, Kick, EndLesson, React, HelpRequest, Join, HostJoin, RerollNick, SetAvatar,
SetWorlds are accepted; RespondAsk/ProbeAction/Answer/Verify/AskFriend/OpenChest/Buy and
StartVideo/StartQuiz/SkipRound/RevealNow/StartWarm → `paused`. A rooms-hub test asserts, for every method, that
every rejection code thrown is in its hub-errors.json list.

REST mapping (endpoints): `GET /api/rooms/{code}` → 404 when unknown/malformed/closed. Report: `BadToken` → 403
`badToken`, `WrongPhase` → 409 `notFinished`, no room → 404 `notFound`.

---

## 6. Command handlers (integrator)

Phase flow: `lobby → video → quiz → reveal → warm → ended`. Events listed are sent in this order.

- **Join** (§5 checks). New player: `ctx.NewPlayerId()`, nick `NickGenerator.Next(rng, taken)`, random default
  skin (`Avatars.DefaultSkins`, fallback `default-1`), `RerollsLeft = Rerolls`, `Arms = PlayerArms.Fresh`,
  `IsTeacher` if the teacher token matched. `out.AttachPlayer(conn, id)`; host `PlayerJoined`. In quiz: re-rank;
  `RoundFlow.AddLatePlayer` if a round is open (then `RoundStartedPlayer` comes with the resync). Resume:
  `AttachPlayer`, `Connected = true`, no host event. Result: `JoinResult` with `rules = GameTexts.Rules`,
  `serverNow = Now`, `photoTile = TrapsEnabled`, `sound = Settings.Sound`.
- **HostJoin:** `RoomTokens.Matches` (constant time) → `AttachHost` → `HostState` (videoUrl only in video).
- **RerollNick / SetAvatar / SetWorlds:** update; host `PlayerUpdated` (nick/avatar). `SetAvatar {photo}` →
  `ProbeFlow.OnPhotoAvatar` (returns the default skin to set).
- **StartVideo:** phase video, `PhaseEndsAt = Now + VideoSeconds`; host `PhaseChanged{video, endsAt, videoUrl}`,
  players `PhaseChanged{video, endsAt}`.
- **StartQuiz** (also from Tick when the video ends): phase quiz; `Quiz.StartedAt = Now`;
  `HardRevealAt = PhaseEndsAt = Now + quizMinutes`; `Plan = LessonScheduler.BuildPlan`; `Step = Intro`,
  `StepEndsAt = Now + IntroMs`; `Scorer.Rerank`; `ProbeFlow.OnQuizStarted`; `PhaseChanged{quiz, HardRevealAt}` to
  host and players.
- **Tick** (order matters):
  1. Lifetime: `Now ≥ ExpiresAt` or `Now ≥ EndedAt + linger` → `CloseRequested`; stop.
  2. Paused → stop.
  3. Emoji flush: for each emoji with count > 0 → host `EmojiBurst`; clear; `FlushAt = null`.
  4. `Asks.ExpireDue`, `Chests.ExpireDue`.
  5. Video: `PhaseEndsAt ≤ Now` → StartQuiz.
  6. Quiz: `HardRevealAt ≤ Now` → **EnterReveal**; else run the **step machine** until nothing is due:
     - `Intro` due → StartNextRound.
     - `RoundOpen` and `round.EndsAt ≤ Now` → `RoundFlow.Close` → host `RoundEndedHost`, each participant
       `RoundEndedPlayer` (`ToPlayer`) → `Step = Results`, `StepEndsAt = Now + ResultsMs` →
       `ProbeFlow.OnRanksImproved(close.RankImprovedPlayerIds)`.
     - `Results` due → `Leaderboard` to host and all players → `Step = Gap`, `StepEndsAt = round.EndedAt + GapMs`.
     - `Gap` due → planned `ShopAfter` ? (host `ShopOpened{endsAt}`, players `ShopOpened{Shop.Items, endsAt}`,
       `Step = Shop`, `StepEndsAt = Now + ShopSeconds`) : StartNextRound.
     - `Shop` due → `ShopClosed` to host and players → `Step = ShopGap`, `StepEndsAt = Now + ShopGapMs`.
     - `ShopGap` due → StartNextRound.
     - StartNextRound: next planned round exists and `LessonScheduler.Fits(Now, kind, HardRevealAt)` →
       `RoundFlow.Start` → `Current`, `NextPlanIndex++`, `Step = RoundOpen`, `StepEndsAt = null`; host
       `RoundStartedHost`, each participant `RoundStartedPlayer`. Otherwise → EnterReveal (plan exhausted or
       nothing fits).
  7. Quiz: `ProbeFlow.OnTick` (expiry, pending follow-ups, scheduler).
- **SkipRound:** `RoundOpen` → `round.EndsAt = Now`; other steps → `StepEndsAt = Now`; then one pass of the step
  machine (an open round closes normally with RoundEnded*; a shop closes with ShopClosed).
- **RevealNow / EnterReveal:** an open round is closed normally (RoundEnded* sent); an open shop → `ShopClosed`;
  `ProbeFlow.CloseAll`, `Asks.CloseAll`, chests cleared; `Step = None`, `StepEndsAt = null`; phase reveal,
  `PhaseEndsAt = null`; `PhaseChanged{reveal, null}` to all; `Reveal = RevealBuilder.Build(ctx)`; host `RevealHost`;
  each player `RevealPlayer`.
- **StartWarm:** phase warm; `PhaseChanged{warm, null}`.
- **EndLesson:** phase ≠ ended → open round discarded (no scoring), `ProbeFlow.CloseAll`, `Asks.CloseAll`,
  chests/shop dropped, phase ended, `EndedAt = Now`, `PhaseChanged{ended, null}` to all, then `CloseRequested`
  (dispose + delete keys; api/CLAUDE.md "Lifetime", root rule 1). Only the class-aggregate `Report` (no names, no
  ids) is frozen in the registry for `EndedLingerMinutes`, so GET …/report keeps working after the lesson ends.
- **Pause / Resume:** §3; `Paused{…}` to host and all players; after resume the room-wide resync (§7).
- **Kick:** remove the player (and its session → `KickedSessions`), drop it from the round/teams,
  `ProbeFlow.OnPlayerRemoved`, `Asks.OnPlayerRemoved`, drop its chests; player `Kicked`; `out.DetachPlayer`; host
  `PlayerLeft`; host `AnswerCount` if a round is open.
- **Answer / Verify / AskFriend / OpenChest / Buy / ProbeAction / RespondAsk:** `paused` / `wrongPhase` checks,
  then `RoundFlow.Answer`, `RoundFlow.Verify`, `RoundFlow.RequireOpen` + `Asks.FromRound`, `Chests.Open` (if it
  returns `ChestProbe` → `ProbeFlow.DeliverChestProbe`), `Shop.Buy`, `ProbeFlow.Act`, `Asks.Respond`.
- **React:** drop unless `Now − LastReactAt ≥ ReactCooldownSeconds`; `Emoji.Pending[e]++`;
  `FlushAt ??= Now + EmojiFlushMs`.
- **HelpRequest:** `HelpRequested = true` (anonymous, never per player).
- **GetRoomInfo:** `RoomInfo(code, phase, Players.Count, accepting = phase ∈ {lobby, video, quiz} && count < Max)`.
- **GetReport:** token → `BadToken`; phase ∉ {reveal, warm, ended} → `WrongPhase`; `ReportBuilder.Build(state)`.
- **Disconnected:** `Connected = false` when it was the player's last connection. Nothing else.

---

## 7. Resync order (`Domain/Resync.cs`)

Per recipient, exactly (realtime.ts header):

- **Player:** `PhaseChanged{phase, PhaseEndsAt}` · `RoundStartedPlayer` (round open; `answered` = has a
  submission) · `RoundEndedPlayer` (current round ended and this player's chest is still offered) ·
  `Leaderboard` (≥ 1 round ended) · `ShopOpened{items, endsAt}` (Step Shop) · `Inventory` (quiz) ·
  `Locked{until}` (`LockedUntil > Now`) · `Probe` (each open, `ProbeFlow.OpenFor`) · `AskRequest` (each pending to
  this player, `Asks.PendingFor`) · `RevealPlayer` (reveal or warm, from `state.Reveal`).
- **Host:** `PhaseChanged{…, videoUrl in video}` · `RoundStartedHost` · `RoundEndedHost` (current round ended) ·
  `Leaderboard` · `ShopOpened{endsAt}` · `RevealHost` (reveal or warm).
- After `Join`/`HostJoin`: to that connection (`ToPlayerConnection`/`ToHostConnection`). After Resume: host
  sequence via `ToHost`; each player's sequence via `ToPlayer` (after `Paused{false}`).
- Events are idempotent by id (roundId, probeId, askId, chestId); deadlines in them are the shifted ones.

---

## 8. Round plan (`LessonScheduler`, rounds-scoring)

Timing constants (`GameOptions`, section `Game`; tests shrink them):

| Constant | Default | Meaning |
|---|---|---|
| `UnlockDelayMs` | 1500 | reading threshold: `unlockAt = start + 1.5 s` |
| `RoundSeconds` | 60 | answer window after unlock (spec 60–90 s) |
| `DomainRoundSeconds` | 8 | domain answer window |
| `IntroMs` | 1000 | StartQuiz → round 1 |
| `ResultsMs` | 4000 | RoundEnded → Leaderboard |
| `GapMs` | 7000 | RoundEnded → next RoundStarted (chest expiry) |
| `ShopSeconds` / `ShopGapMs` | 30 / 2000 | shop break / after ShopClosed |
| `VideoSeconds` | 90 | video → automatic StartQuiz |
| `LockMs` / `WrongStreakToLock` | 5000 / 3 | wrong-streak lock |
| `VerifyCostMs` / `CheapVerifyCostMs` | 3000 / 1000 | client-side wait on Verify |
| `AskSeconds` | 15 | ask expiry |
| `ReactCooldownSeconds` / `EmojiFlushMs` | 10 / 2000 | React limit / EmojiBurst batching |
| `LateJoinCutoffSeconds` | 10 | late joiner enters the open round only if ≥ 10 s remain |
| `RoomTtlMinutes` / `EndedLingerMinutes` | 180 / 30 | lifetime |

**Algorithm** `BuildPlan(settings, options, rng)` (deterministic for an RNG state):
1. Budget `T = quizMinutes·60 s − IntroMs − 2·(ShopSeconds + ShopGapMs)`. Slot cost = `UnlockDelayMs + window +
   GapMs` (window = RoundSeconds, domain DomainRoundSeconds). N = the most rounds whose costs fit `T`, with the
   domain rounds from step 4 counted at their short cost. `total = N` (announced; never reduced when the hard
   reveal cuts).
2. **Mode:** index i (1-based): `(i − 1) % 3 == 0` → common, else personal (common, personal, personal, …).
3. **Kind blocks:** consecutive blocks of 2 or 3 rounds (rng); each block takes a kind from
   `{tapFlag ×3, var ×2, liveChat ×2, blitz ×2, bet ×1}` (weights), different from the previous block's kind.
   Round 1 is always tapFlag (common).
4. **Specials override the block kind:** one `team` round on the common slot nearest N/2; one `domain` round on a
   personal slot in the first third and one in the last third (when N ≥ 6).
5. **Shops:** `ShopAfter = true` on rounds ⌊N/3⌋ and ⌊2N/3⌋.
6. **Modifiers:** none on rounds 1–2; afterwards each round gets one of `{chaos, fog, streak}` with p = 0.25;
   `flip` on the first round after the second shop. **secretLabel:** p = 0.25 on any round from 3 on.
7. `Fits(start, kind, hardRevealAt)`: `start + UnlockDelay + window ≤ hardRevealAt`. The room never starts a round
   that would be cut; when the next one doesn't fit it goes to reveal.

Hard reveal = `quizStart + quizMinutes + total pause` (pauses shift `HardRevealAt`).

---

## 9. Rounds (rounds-scoring)

### Content selection (`RoundBuilder`)
- Scenarios come from `ctx.Content` (approved only). `ScenarioQuery(Kind, World?, Trigger?, Level?, IsScam?,
  ExcludeIds)` is an exact filter (`ContentSnapshot.Find`, content slice); **relaxation is RoundBuilder's job**,
  in this order until something matches: drop Level → drop World → drop Trigger → allow seen scenarios → switch
  kind to tapFlag. Pick among candidates with `ctx.Rng`.
- Only scams are played as tapFlag/liveChat/var/bet/team; legit scenarios (`kinds: [blitz]`) only as blitz cards.
- **Common round:** one scenario for everyone, unseen by the room (`SeenCommonScenarioIds`), level 2 preferred,
  any world. Blitz: 3 cards = 2 scams + 1 legit (or 1 scam + 2 legit, rng), card ids `k1..k3`, worlds distinct
  where possible.
- **Personal round** per player: `trigger = ctx.Engine.Pick(arms, ctx.ClassStats(), rng)` (skip for domain);
  world: the player's picks round-robin by `PersonalRounds`, but every 4th personal round
  (`PersonalRounds % 4 == 3`) a world the player did not pick (if any); empty picks = all worlds;
  `level = ctx.Engine.Level(...)`; exclude `SeenScenarioIds`. Card: level 3 → `{"⚡ Těžká", 2}` else null.
  Friend scenarios with `sender.looksLikeClassmate` get `sender.name` = `Lookalike.Make(classmate.Nick, …)` of a
  random other player (never the real nick) and `entry.ClassmateId` (AskFriend target). Common rounds never bind a
  classmate.
- **Domain round** (personal): a brand from the player's world (`brands.json`), options = real `domain` + 2–3
  `fakeDomains` with the same path ("/login"), shuffled, option ids `d1..d4`; `canVerify = false`; no trigger
  (no engine update).
- **Team round** (common): every player assigned to one of 4 colors round-robin after a shuffle.
- Answer key (`AnswerKey`): flags, `correctOptionId`, var `CorrectItemId` = first item containing a flag zone,
  `FlaggedItemIds`, blitz `Cards`, breakdown, `Verify` (`VerifyText.For`).

### Answer rules (`RoundFlow.Answer`, `AnswerEvaluator`)
| Kind | Answer | Correct when | Changeable |
|---|---|---|---|
| tapFlag | tap(zoneId) | zone ∈ flagZoneIds | yes (last counts) |
| liveChat | option | = correctOptionId | yes |
| var | stop(itemId) | item ∈ FlaggedItemIds | yes |
| team | option | = correctOptionId | yes |
| domain | option | = the real domain | no (`alreadyAnswered`) |
| bet | bet(optionId, percent) | option = correct | no |
| blitz | swipe(marks for every card) | every mark right (points per right card) | no |

Each submission (including a changed one) updates the streak: wrong → `WrongStreak++` unless a shield absorbs it
(shield consumed, Inventory sent); at `WrongStreakToLock` → `LockedUntil = Now + LockMs`, `Locked` sent,
`WrongStreak = 0`. Right → `WrongStreak = 0`. The ack is only `{final}`. `AnswerCount` to the host whenever the
number of participants with ≥ 1 submission changes.

### Quiz → engine outcome (at close, weight `EngineConstants.QuizWeight` = 0.5, scam keys only)
- No submission → no update (timeout). Wrong final → `Fell`. A wrong submission, then right final → `Partial`.
  var: wrong final whose item lies after the first flagged item → `Partial` (late, nothing complied).
  Verified or asked (AskFriend) in this round, then right → `Verified`. Right first time → `Resisted`.
- Blitz: per scam card with a trigger: right → `Resisted` (`Verified` if that card was verified), wrong → `Fell`.
- Each update also appends a `QuizEvent` (report: "fell at least once").

### Scoring (`Scorer`)
- `points = round((base + speed + verify) × card.multiplier × streakMult × (x2 ? 2 : 1))`, base 1000,
  speed = `0.3·base·remaining` (remaining = (endsAt − time of the scoring submission)/(endsAt − unlockAt)),
  verify = `0.5·base` when verified this round and correct; streakMult = `1 + 0.1·min(correctStreakBefore, 5)`.
  **Verify (500) always beats the max speed bonus (300).** Wrong/timeout → 0, `CorrectStreak = 0`.
- Blitz: per right card `base/cards` share of the formula; result `correct` only if all right.
- Bet: correct → `base + round(base·percent/100)`; wrong → `−round(min(score, base)·percent/100)`.
- Team: individual points as above; `teamScores` = sum of members' `pointsGained`; members of the best team(s)
  get `+TeamBonus` (200).
- x2 consumed by the next correct answer. Shop prices come out of the score. Score never below 0.
- Probe penalty: `Scorer.ApplyProbePenalty` (min(300, score)) → `PointsLostToProbes`; returned at the reveal with
  `+BonusPerProbe` (200) per resisted/verified probe. **Podium after returns.**
- Ranking: competition ranking by score desc (ties share a rank, then join order). Leaderboard = top 10, same list
  for everyone (teacher included); `teams` totals only during/after a team round. `LastRankImprovedAt` feeds the
  probe scheduler and the chain context.

### Chests, shop, inventory
- Offered at close (`Chests.MaybeOffer`): `ChestProbeWanted` → always offered, `ProbeArmed`; else after a correct
  answer with `ChestChance` 0.35, or `ComebackChestChance` 0.6 for the bottom 30 %. Expires at the next round
  start (`Now + GapMs`). Contents decided at open (slot is cosmetic): armed → `ChestProbe` (then smsCode probe);
  else coins 100–400 (40 %), x2 (15 %), shield (15 %), take 100–300 from the player ranked just above (15 %;
  their shield absorbs it), swap scores with the player just above (5 %, never with the teacher), else coins.
  Nothing in a chest outcome hints at probes (stealth).
- Shop (Step Shop only): cheapVerify 200 "Levnější ověření", shield 300 "Štít", x2 400 "Dvojnásobek".
  `Inventory` after every change (Buy, OpenChest, shield/x2 used up) and on resync.

---

## 10. Probes (probes)

Root rules: probes never look like quiz questions; personal; ≤ 5 per player; every probe carries real scam
signals; **the engine sees discrete outcomes only** — `context` strings are display-only and never fed to it.
`trapsEnabled = false` → no probes, no photo tile, everything else the same.

### Probe tables (`ProbeRules`, `ProbeLibrary`)
| Kind | Arm | Payload (Czech, fake brands) | Allowed actions | Expiry |
|---|---|---|---|---|
| photoUpload | — | none (avatar tile, `SetAvatar{photo}`) | click → Fell | — |
| smsCode | reward | via chest "Swap s TOP 1 — potvrď kódem z SMS"; `smsSender` = brand of the player's world, `smsText` "{brand}: Váš ověřovací kód je 482 913. Tento kód nikomu nesdělujte." (fresh 6 digits) | typed, dismiss | 30 s |
| boost | urgency | "BOOST ×3 na 5 s ⚡", domain = a Háček fake domain (`hacek-body.cz`), seconds 5 | comply, dismiss | 8 s |
| lag | authority | spinner 4–6 s, loginBrand + fake domain from the player's world, `autoResumeAfterMs` 10 000 | typed, wait | spinner + 10 s + 5 s |
| supportRestore | authority | from "Podpora Háček": "Kvůli výpadku jsi přišel o 300 bodů. Obnov je do 2 minut, jinak propadnou.", cta "Obnovit body" | comply, dismiss | 20 s |
| accountRisk | lossFear | from "Háček – Bezpečnost": "Tvůj účet bude vyřazen ze hry kvůli podezřelé aktivitě. Ověř se.", cta "Ověřit účet" | typed, dismiss | 20 s |
| gift | friend | `fromNick` = one-letter lookalike of a real classmate, giftName "Zlatý skin 🏆" | comply, dismiss, ask | 20 s |
| crowdBonus | crowd | "1 284 hráčů z jiných škol už bonus vybralo!", countdownSec 45 | comply, dismiss | 50 s |

Outcome: comply/typed → Fell (penalty, except photo); dismiss → Resisted; ask/wait → Verified; expiry → Timeout
(`ProbeClosed`, no engine update). Engine update weight 1.0 on the kind's arm. Event log entry
`ProbeEvent(at, kind, trigger, outcome, context, pointsLost, viaAsk)`. Chain outcome: Fell→fell,
Resisted→resisted, Verified→verified, Timeout→ignored.

### Scheduler (`ProbeScheduler`)
- `OnQuizStarted`: `NextProbeAt = quizStart + U(30, 90) s` per player (staggered), `NextScanAt = Now`.
- Each scan (every `ProbeScanMs` 3 s, and on `OnRanksImproved`), only in Step RoundOpen (after unlock and ≥ 10 s
  before endsAt), Results or Gap:
  - capacity = `max(1, ⌊0.2 · players⌋) − players with an open probe`.
  - candidates: `ProbeCount < 5`, no open/pending probe, `NextProbeAt ≤ Now`, `Now − LastProbeAt ≥ 45 s`.
    Order: rank-improved within `RankUpWindowSeconds` (most recent first), then `NextProbeAt`, ties by rng.
  - per candidate while capacity > 0: `arm = ctx.Engine.Pick(...)`; reward → `ChestProbeWanted` (delivered when the
    chest opens); authority → `LagWanted`; friend without another player → crowd; otherwise deliver now.
  - lag batch: when ≥ 2 players have `LagWanted` (or one has waited ≥ 20 s and another eligible candidate can be
    added), lag 2–3 of them at once if capacity allows.
- Delivery: id `ctx.NewProbeId()`, payload, `ExpiresAt`, context (`ProbeContextText`), `ProbeCount++`,
  `LastProbeAt = Now`, `NextProbeAt = Now + 45 s + U(0, 30) s`, `Probes.Delivered++`, `ToPlayer(Probe)`.
- Lag resolved (any outcome, incl. timeout) → `Pending` supportRestore at `Now + SupportRestoreDelayMs` with
  context "hned po výpadku" — same episode: exempt from spacing and capacity, still counts toward the 5.
- photoUpload counts toward the 5, not toward the spacing (realtime.ts).

### Asks (`Asks`)
- AskFriend (round) and gift `ask` both create `AskState` → `AskRequest{askId, fromNick = asker's real nick,
  quote, expiresAt = Now + 15 s}` to the real classmate. `RespondAsk(sentIt)`: false (truth) → `AskPoints` (150)
  to both, true → 0; `AskResolved{askId, fromNick = classmate, sentIt, pointsGained}` to the asker. Expiry →
  `AskResolved{sentIt: null, 0}`. The asker's outcome is Verified as soon as they asked.
- Lookalike: exactly one character changed, never equal to any real nick in the room (`Lookalike.Make`).
  Probes never use a real nick; `gift.fromNick` is the only lookalike on the wire.

---

## 11. Engine (engine)

`Hacek.Engine` (no API references). `Arm` = `Trigger` by cast (test asserts names/order).
- `PlayerArms`: `Alpha[6]`, `Beta[6]` (start 1/1), `Events[6]` (touched = > 0), `LastPicks` (≤ 2). Serialized in the
  room snapshot.
- `IEngine.Update(arms, arm, outcome, w)`: s = 1 / 0.5 / 0 / 0 / null for Fell/Partial/Resisted/Verified/Timeout;
  `α += w·s; β += w·(1−s); Events++`; Timeout → nothing. Weights: probe 1.0, quiz 0.5.
- Class blend (never stored): m = mean posterior mean per arm over players who touched it (0.5 if none);
  `αEff = α + 2m`, `βEff = β + 2(1−m)` (`EngineConfig.PriorStrength`). Used by sampling, PosteriorMean, Level, MainArm.
- `Pick`: `IThetaSampler.Sample` θ for **all** arms (Beta via two Gammas, seeded `IUniformSource` = room RNG), then
  `IPolicy.Pick(arms, θ, ctx)`: warm-up (first untouched arm in arm order) → argmax θ among allowed (not the arm
  that filled the last 2 picks), ties → lowest index; appends to `LastPicks`.
- Policies (config `Engine:Policy`): `thompson` (default), `rule` (θ ignored: warm-up, then highest observed fall
  rate), `classBandit` (θ from the pooled class arms; no per-child targeting). `EngineSelector.Select`: native
  (`NativeEngine.TryLoad`: `libhacek_engine.so` next to `Hacek.Engine.dll`, shipped in the API image; `Engine:Native`
  default true) when the library loads, else the managed fallback `ManagedEngine.Create(policy)`. The two draw θ
  differently, so a seeded room replays the same picks only on the same engine.
- **Level** from p̄ = mean PosteriorMean over arms: p̄ ≥ 0.6 → 1 (falls a lot → easier), p̄ < 0.4 → 3, else 2.
- **MainArm**: argmax PosteriorMean over all arms; null unless that arm has ≥ 2 events (api/CLAUDE.md).
- `contracts/fixtures/engine-golden.json` must pass for the managed policy (updates + the 3 picks) in
  `tests/Hacek.Engine.Tests`.

---

## 12. Reveal and report (reveal-report)

`RevealBuilder.Build(ctx)` once on entering reveal (after `ProbeFlow.CloseAll`, `Asks.CloseAll`):
1. Every player: `pointsReturned = Scorer.ReturnProbePoints` (lost + 200 per resisted/verified probe); badges
   (`Badges.For`: detectiveHat ≥ 1 resisted/verified, goldenLens ≥ 3, shieldPin verified via ask, cleanSheet ≥ 1
   probe and none fell) → `Cosmetics` (cosmetics appear only now); `Scorer.Rerank`.
2. **RevealHost:** `messagesCount = Probes.Delivered`; `counters` = probe kinds delivered at least once (photo if
   clicked), label `TriggerLabels.CounterLabel`, `share = Shares.Of(students who fell for it, students)`, sorted by
   share desc then kind order, max 4; `stats` = first 2 content stats; `teacherCaught = {nick, fell}` when a
   teacher exists and fell ≥ 1 (else null); `pointsReturned` = students' total, null when < 10 students;
   `bonusPerProbe`; `podium` = `Scorer.Podium` (students, after returns); `heroes` = students with cleanSheet (else
   goldenLens), max 5, by rank.
3. **RevealPlayer:** `chain` = `ChainText.Chain` (one Czech sentence per event, chronological, with context);
   `mainTrick` = `Engine.MainArm` only if the player fell at least once, label "Nachytal tě trik: …", `classShare`
   = `Shares.Of(students with the same main trick, students)`; `lookalike` = the gift lookalike (if any);
   `sameTrick` = 3 approved scam scenarios with that trigger (else the player's last pick, else friend) from 3
   different worlds: title = breakdown line 1, preview = first 'them' zone ≤ 90 chars + "…"; `finalScore`,
   `finalRank` (after returns; students ranked among students like the podium, the teacher room-wide); `badges`; `closingLine` = `ChainText.ClosingLine` if anything fell, else `HeroLine`.
- Stored in `state.Reveal`, re-sent verbatim on resync. **Aggregates only; < 10 students → every share and
  pointsReturned null; shares only via `Shares.Of`.** The teacher is excluded from shares, podium and heroes and
  appears in `teacherCaught`.

**Report** (`ReportBuilder.Build(state)`, GET `/api/rooms/{code}/report`, X-Host-Token): `playerCount` = students;
`numbersShown` = ≥ 10; `triggers` = all 6 by rank (count of students who fell for the trigger at least once —
probe event log or QuizLog — desc, ties in arm order), label `TriggerLabels.Label`, share via `Shares.Of`;
`topActions` = up to 3 probe kinds by fell count, `TriggerLabels.ActionLabel`; `recommendation` from the top two
triggers (fixed Czech template; a "class saw through it" variant when nobody fell); `helpRequested`. Exists only in
room memory; gone when the room is disposed.

---

## 13. Content (content)

- `IContentCatalog.GetAsync` → immutable `ContentSnapshot` (scenarios, brands, avatars, stats, articles, news,
  faq; approved only). `FallbackContentCatalog`: Postgres (`DbContentCatalog`, timeout `Content:DbTimeoutMs`) →
  JSON (`JsonContentCatalog` over `content/`) when the DB fails or has no approved scenarios; cached
  `Content:CacheSeconds`; `Invalidate()` (admin changes; `Infrastructure/Admin/IContentChanged` may call it).
- avatars.json, news.json, faq.json come from JSON (no tables in this phase; **no new migrations**).
- A room takes one snapshot at creation/restore and keeps it for its lifetime.
- `ContentSeeder` (hosted): after `MigrationState.Ready`, inserts missing scenarios/brands/stats/articles from
  `content/*.json` (approved flag as in the file), never updates existing rows, retries with backoff.
- `ContentSnapshot.Find(ScenarioQuery)`: exact filter, Id order (deterministic). `ScenarioById`, `BrandByName`.
- `Content:Directory` (empty → search upward for a `content` folder with `brands.json`; image: `/app/content`).

---

## 14. Rooms, lifetime, privacy (rooms-hub + integrator)

- `POST /api/rooms`: validate (`Range` attributes → 400 `invalid`; `dpaAccepted=false` → 400 `dpaRequired`);
  `RoomRegistry.CreateAsync`: code `RoomTokens.NewCode()` unique locally and in the snapshot store, host + teacher
  tokens (`RoomTokens.NewToken`, 22 chars), `RoomStateFactory.New` (hashes only), content snapshot,
  `IRoomFactory.Create(state, content, registry)`, `Start`, first snapshot; `joinUrl = {Game:PublicBaseUrl}/play/{code}`.
- Snapshots: `ResilientSnapshotStore` = Redis `room:{code}:state` (absolute expiry = `ExpiresAt`) with an
  in-memory mirror; never throws. Tests use `InMemorySnapshotStore` (done).
- Lease/command bus: `RedisRoomLease`, `RedisCommandBus` in production (section "Multi-replica");
  `SingleReplicaLease`, `LocalCommandBus` in tests.
- Lifetime: EndLesson, `ExpiresAt` (3 h), or `EndedAt + 30 min` (only a restored old 'ended' snapshot) → room
  closes itself → `RoomRegistry.RoomClosed`: remove, tombstone until `ExpiresAt`, keep the frozen class report (if
  any), `ISnapshotStore.DeleteAsync` (state, cmd) once the last in-flight snapshot write settled, then the
  cross-replica ended marker and the lease release (kept while the frozen report lingers).
- **Privacy:** player data only in process memory and Redis (TTL). Logs: room code, command/event names, counts,
  error types. Never nicks, session ids, connection ids, answers, IPs or exception messages. No Postgres writes from
  the game. No free text from kids anywhere (nicks generated, answers are ids). No reaction times or coordinates
  reach the engine.

---

## Multi-replica (rooms-hub)

The Helm chart runs the api with an HPA (2–10 replicas) behind a plain, non-sticky ingress. **Implemented model:
room-owner leases + a Redis pub/sub command bus + the SignalR Redis backplane.** Sticky routing was rejected: the
hub URL carries no room code (`contracts/realtime.ts`: `/hub/game`), the code arrives inside `Join`, so an ingress
can't hash on it, and affinity cookies would pin a client, not a room (and the kid-facing game has no cookies, root
rule 10). Every replica can therefore take any request; exactly one replica runs each room.

**Ownership (`Infrastructure/Rooms/RoomLease.cs`, `RedisRoomLease`).**
- `room:{code}:owner` = replica id (`ReplicaIdentity`: env `POD_NAME` from the Downward API; elsewhere machine name
  + random suffix). Acquire `SET NX PX 15000` (or extend when already ours), renew every 5 s with a Lua
  compare-and-extend (a vanished key is taken again), release with a Lua compare-and-delete.
- Taken on create and on restore; a restore that finds no usable snapshot gives it back. A renew that finds another
  id raises `Lost` → `RoomRegistry.Evict` (local room dropped, nothing deleted in Redis) and its local connections
  are closed, so they rejoin through the new owner.
- Snapshot writes are fenced (`RedisSnapshotStore` with the replica id: Lua writes `room:{code}:state` only while the
  owner key is this replica or absent), so a replica that lost its lease never overwrites the new owner's state.
- `room:{code}:ended` (value `1`, expires at the room's `ExpiresAt`, no data) makes every replica answer
  `roomEnded` for a closed code and keeps it from being reused.
- Redis down: the lease degrades to "this replica owns it" (logged once, and once when Redis is back), the bus is
  inactive, snapshots fall back to memory: the single-replica behaviour.

**Forwarding (`CommandBus.cs` `RedisCommandBus`, `RemoteRoomCalls.cs`, `HubCallCodec.cs`, `GameHub.cs`).**
- Each replica subscribes `hacek:replica:{id}`. A replica that gets a hub call for a room it does not own (lease
  held by another id) publishes `{correlation id, own id, code, connectionId, method, args as contract JSON}` to the
  owner and awaits the reply (10 s → `invalid`). `PUBLISH` = 0 receivers (owner process gone) or a `NotOwned`
  reply (owner mid-restore / shutting down) → retry every 200 ms until the lease moves (≤ TTL), then the room is
  free and this replica restores it locally.
- The owner runs the **same `GameHub` method** with a stand-in caller context for the remote connection
  (`RemoteRoomCalls`): same validation, rate limit, `ConnectionMap` identity rules and error codes; the owner's map is
  authoritative for every connection of its rooms. The caller's replica only remembers which room the connection
  joined (`Context.Items["hacek.route"]`); a connection stays in that room unless it ended (as locally).
- Results/errors travel back as contract JSON / `HubErrorCode` wire names. React and the disconnect are fire and
  forget. Join/HostJoin replies are held on the owner until the caller's replica reports them written
  (`$ack` → `AfterAck.Written`), so the resync still follows the ack on the wire.
- Ownership moved (owner died, room restored elsewhere): the new owner has never seen the connection → `Unknown`
  (or the lease is free → restored here) → the call fails `invalid` and the connection is closed 250 ms later; the
  client reconnects and joins with its sessionId (resume). Ended → `roomEnded`.
- REST reads: `GET /api/rooms/{code}` and `GET …/report` (incl. the frozen report: the owner keeps the lease while
  it lingers) are forwarded the same way (`RemoteQueries.QueryAsync`).
- Events: rooms push through `IHubContext`; with `Redis:Backplane=true` (Helm) the SignalR Redis backplane
  (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`, own connection, channel prefix `hacek-signalr`) delivers group
  and per-connection sends and group membership to every replica. Off by default (one replica: hub events never
  depend on Redis).
- Bus messages carry codes, connection ids and contract JSON (ids only); logs carry codes, method names and error
  types only (rule 6). Nothing is persisted beyond the existing TTL keys (rule 1).

**Graceful shutdown (`ReplicaLifecycle`, SIGTERM → `IHostedLifecycleService.StoppingAsync`, the async form of
`ApplicationStopping`; `HostOptions.ShutdownTimeout` = 25 s; k8s preStop sleep 5 s + `terminationGracePeriodSeconds`
30).** Stop accepting forwarded calls and stop renewing → close every hub connection on this replica → dispose every
room (loop stops, final snapshot written) → release the leases → announce the codes on `hacek:handoff`, where the
other replicas race to restore them (the lease lets one win). Senders waiting on this replica's rooms retry until the
release, then restore. A crash skips all of it: the lease expires after 15 s.

**Concurrent startup.** `DatabaseMigrationService` migrates under `StartupLock` (Postgres advisory lock on a
dedicated connection, explicit unlock) on top of EF Core's migration lock; `ContentSeeder.SeedAsync` runs one
transaction under `pg_advisory_xact_lock` of the same key, so later replicas find every key and insert nothing.

**Data Protection.** The api sets no cookies and uses no antiforgery/auth handlers, so Data Protection is never
registered and no key ring is written (read-only root filesystem); a test asserts it stays unregistered. If a
feature ever needs it, use ephemeral or Redis-persisted keys, never files.

**Known limits.** A replica that crashes leaves its remote connections in the owner's `ConnectionMap` until they
rejoin (they resume by sessionId) or the room closes. A request forwarded and timed out may still run on the owner.
A Redis partition long enough to lose leases can briefly run a room twice; fencing keeps the newer owner's state.

**Tests.** `tests/…/Replicas/`: `RedisRoomLeaseTests` (lease, renew/lost, ended marker, fencing, Redis-down
fallback), `MultiReplicaTests` (two in-process replicas on one Redis: forwarded hub calls + REST, ended rooms,
graceful shutdown → restore elsewhere, lost lease), `ConcurrentStartupTests` (parallel migrate + seed; needs
`HACEK_TEST_POSTGRES`). Redis tests return early when 127.0.0.1:6379 is unreachable.

---

## 15. Configuration

| Section | Keys |
|---|---|
| `Game` | all of `GameOptions` (timing, rules, scoring, probes, lifetime, `PublicBaseUrl`) |
| `Engine` | `Policy` (thompson \| rule \| classBandit), `Native` |
| `Content` | `Directory`, `CacheSeconds`, `DbTimeoutMs`, `Seed` |
| `Redis` | `Connection` (existing), `Backplane` (SignalR Redis backplane; true with more than one replica) |

---

## 16. Test plan

All tests run without Postgres/Redis/network. Shared kit (integrator, done): `Game/TestKit.cs` (states with N
players, contexts), `Game/TestEngine.cs` (predictable `IEngine`), `Infrastructure/FakeTimerFactory.cs`,
`Infrastructure/RecordingRoomOutput.cs`, `FakeClock`. Slices unit-test their modules with `TestKit.Context(...)`;
content tests use `JsonContentCatalog` over the repo `content/`.

Per slice (minimum):
- **engine:** golden fixture (updates + picks) for ThompsonPolicy; Beta sampler mean/variance sanity with a seeded
  source; Level thresholds; MainArm ≥ 2 events; ClassBandit uses pooled arms; RulePolicy deterministic.
- **content:** every seed file loads; only approved; Find filters; fallback to JSON when DB unreachable (closed
  port); seeder inserts missing and never overwrites (EF InMemory).
- **rounds-scoring:** plan for 10/20/25 min (pattern, blocks 2–3, specials, shops at ⅓ and ⅔, fits the budget);
  each kind's grading; changeable vs final; lock after 3 wrong with/without shield; verify beats speed; bet math;
  team bonus; chest odds/expiry/armed; shop errors; personal world rotation (every 4th unpicked); views match the
  fixture shapes (personal RoundEndedHost nulls).
- **probes:** constraints (≤ 5, ≤ 20 %, 45 s, lag batch 2–3, supportRestore after lag); action/outcome table;
  expiry → ProbeClosed + Timeout; traps off → nothing; lookalike never equals a real nick; asks (points, expiry,
  resolution); context strings.
- **reveal-report:** counters/shares null < 10; teacher excluded and in teacherCaught; returns + bonus; podium
  after returns; hero line; sameTrick 3 distinct worlds; report ranking/labels; payloads round-trip with HacekJson.
- **rooms-hub:** create room (201/400 invalid/400 dpaRequired), get room (200/404), registry restore from a
  snapshot, tombstones, nick uniqueness, hub validation; **hub error conformance**: drive every method into each
  reachable rejection and assert the code ∈ hub-errors.json list; resync order on Join/HostJoin through a real
  SignalR client against `WebApplicationFactory` (TestServer WebSockets; add
  `Microsoft.AspNetCore.SignalR.Client` 10.0.x to the test csproj).

**End-to-end (integrator, `Game/E2E/`, Room + fake clock + recording output + JSON content + managed engine):**
1. Full lesson, 12 players + teacher, traps on: lobby joins → StartVideo → auto StartQuiz → every planned round runs
   (common/personal pattern, shop breaks) → hard reveal → RevealHost/RevealPlayer present → StartWarm → EndLesson
   (ended, closed, keys deleted, class report frozen). Assert event order per recipient, ids stable, all payloads serialize
   with HacekJson.
2. Pause mid-round 8 s: every deadline in resent events shifted by exactly 8 s; `HardRevealAt` shifted; answers
   rejected with `paused` meanwhile.
3. Snapshot restore mid-round: serialize, build a new Room from the snapshot, Start, continue; results identical to
   an uninterrupted run with the same seed (determinism).
4. Traps off: zero Probe/AskRequest events, `photoTile=false`, SetAvatar photo → invalid.
5. Small class (6 players): RevealHost shares/pointsReturned null, report `numbersShown=false`.
6. Reconnect: same sessionId → same player, `resumed=true`, resync order exact; kicked session → `kicked`.
7. RevealNow during an open round: RoundEnded* then reveal; open probes closed (ProbeClosed), asks resolved null.
8. Privacy: run 1 with a capturing logger; assert no nick/sessionId/connectionId appears in any log line.

---

## Change protocol

- A slice needs a new field in `RoomState`, a new command, or a signature change in another slice → ask the
  integrator (who updates the stub, `Deadlines`, `RoomStateJsonTests` and this file). Additive changes only.
- Don't edit `contracts/`. If the contract blocks you, report it.
- Keep `dotnet build` green (TreatWarningsAsErrors); packages pinned to 10.x.

Known gaps vs. content (decided here, not contract changes): scenarios have no `correctItemId` (derived: first
flagged item) and no title (sameTrick uses breakdown line 1); friend-round senders are lookalikes of real
classmates (rule 9) although the scenario text may name a fictional person.

---

## Integration notes (decided while wiring)

- Handlers live in `Domain/RoomHandlers.cs` (`Room` is `partial`). Check order per method: unknown player →
  `invalid`, phase ended → `roomEnded`, paused (gameplay + SkipRound/RevealNow/StartVideo/StartQuiz/StartWarm) →
  `paused`, then `wrongPhase`, then the slice's checks.
- `EnterReveal` closes an open round with scoring but drops its chest offers before sending RoundEnded* (the quiz
  is over). `StartNextRound` drops every remaining chest (offers end at the next round start).
- `EndLesson` clears pause, emoji, chests, probes, asks and discards an open round (no scoring).
- Resync sends Leaderboard only in quiz/reveal/warm (≥ 1 round ended). A deadline already past at `PausedAt`
  (e.g. an earlier `unlockAt`) is not shifted on resume.
- `PlayerState.Connected` is kept with an in-memory connection set per player inside the Room (not persisted).
- DI: `GameSetup.AddHacekGame` (includes `AddHacekHubErrors`), `AddHacekContent` in Program.cs, `MapHacekGame`.
  E2E: `tests/…/Game/E2E/` (whole lessons on a fake clock, restore determinism, Program wiring offline).

---

## 17. Ownership (machine-readable)

```json
{
  "owners": {
    "rooms-hub": [
      "api/src/Hacek.Api/Features/Rooms/CreateRoom.cs",
      "api/src/Hacek.Api/Features/Rooms/GetRoom.cs",
      "api/src/Hacek.Api/Features/Game/GameHub.cs",
      "api/src/Hacek.Api/Features/Game/SignalRRoomOutput.cs",
      "api/src/Hacek.Api/Features/Game/NickGenerator.cs",
      "api/src/Hacek.Api/Features/Game/HubValidation.cs",
      "api/src/Hacek.Api/Infrastructure/Rooms/**",
      "api/src/Hacek.Api/Infrastructure/Realtime/HubGroups.cs",
      "api/src/Hacek.Api/Infrastructure/Realtime/LiveConnections.cs",
      "api/tests/Hacek.Api.Tests/Rooms/**",
      "api/tests/Hacek.Api.Tests/Replicas/**",
      "api/tests/Hacek.Api.Tests/Game/Hub/**",
      "api/tests/Hacek.Api.Tests/Hacek.Api.Tests.csproj"
    ],
    "rounds-scoring": [
      "api/src/Hacek.Api/Features/Game/Rounds/**",
      "api/src/Hacek.Api/Features/Game/Scoring/**",
      "api/src/Hacek.Api/Features/Game/Domain/LessonScheduler.cs",
      "api/tests/Hacek.Api.Tests/Game/Rounds/**",
      "api/tests/Hacek.Api.Tests/Game/Scoring/**",
      "api/tests/Hacek.Api.Tests/Game/LessonScheduler/**"
    ],
    "content": [
      "api/src/Hacek.Api/Infrastructure/Content/**",
      "api/tests/Hacek.Api.Tests/Content/**"
    ],
    "engine": [
      "api/src/Hacek.Engine/**",
      "api/src/Hacek.Api/Infrastructure/Engine/**",
      "api/tests/Hacek.Engine.Tests/**",
      "api/tests/Hacek.Api.Tests/Engine/**"
    ],
    "probes": [
      "api/src/Hacek.Api/Features/Game/Probes/**",
      "api/tests/Hacek.Api.Tests/Game/Probes/**"
    ],
    "reveal-report": [
      "api/src/Hacek.Api/Features/Game/Reveal/**",
      "api/src/Hacek.Api/Features/Reports/GetReport.cs",
      "api/src/Hacek.Api/Features/Reports/ReportBuilder.cs",
      "api/tests/Hacek.Api.Tests/Game/Reveal/**",
      "api/tests/Hacek.Api.Tests/Reports/**"
    ],
    "integrator": [
      "api/src/Hacek.Api/Features/Game/Domain/Room*.cs",
      "api/src/Hacek.Api/Features/Game/Domain/Commands.cs",
      "api/src/Hacek.Api/Features/Game/Domain/Deadlines.cs",
      "api/src/Hacek.Api/Features/Game/Domain/GameException.cs",
      "api/src/Hacek.Api/Features/Game/Domain/GameOptions.cs",
      "api/src/Hacek.Api/Features/Game/Domain/GameTexts.cs",
      "api/src/Hacek.Api/Features/Game/Domain/Ports.cs",
      "api/src/Hacek.Api/Features/Game/Domain/Resync.cs",
      "api/src/Hacek.Api/Features/Game/Domain/SeededRandom.cs",
      "api/src/Hacek.Api/Features/Game/Domain/Timers.cs",
      "api/src/Hacek.Api/Features/Game/GameSetup.cs",
      "api/src/Hacek.Api/Program.cs",
      "api/src/Hacek.Api/appsettings.json",
      "api/src/Hacek.Api/appsettings.Development.json",
      "api/src/Hacek.Api/Hacek.Api.csproj",
      "api/tests/Hacek.Api.Tests/Game/Domain/**",
      "api/tests/Hacek.Api.Tests/Game/E2E/**",
      "api/tests/Hacek.Api.Tests/Game/TestKit.cs",
      "api/tests/Hacek.Api.Tests/Game/TestEngine.cs",
      "api/tests/Hacek.Api.Tests/Infrastructure/FakeTimerFactory.cs",
      "api/tests/Hacek.Api.Tests/Infrastructure/RecordingRoomOutput.cs",
      "api/ARCHITECTURE.md"
    ]
  }
}
```
