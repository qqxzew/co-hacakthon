# Fixtures

Example payloads that match `../realtime.ts` and `../openapi.yaml` (contract v1).

## What they are for
- **Frontend mocks:** the mock hub replays `mock-lesson.json`; the mock REST layer serves the other files.
- **Backend `ContractTests`** (`api/tests/Hacek.Api.Tests/Contract/`): every file is deserialized into its C# record (chosen by file name, see the table) and serialized back to identical JSON (after `$ref` resolution).
- **Shared engine test:** `engine-golden.json` (updates + picks for a given θ) is run by `api/tests/Hacek.Engine.Tests` against both the managed policy and the native Rust library, and by `engine/tests/golden.rs`. All three must agree.

## Conventions
- **`$ref`:** a value `{ "$ref": "file.json" }` is replaced by the whole content of that file. Use it only where the whole value equals that file. Loaders resolve it before deserializing.
- **Times:** `Iso` strings are UTC with milliseconds, e.g. `"2026-12-05T09:15:40.000Z"`. Lesson day is 2026-12-05, the lesson starts at `09:05:00.000Z`.
- **Relative times** (`"+20000"` = the event's `atMs` + 20 000 ms; `"-60000"` = 60 000 ms before it, used for past times such as `RevealPlayer.chain[].at`) exist **only inside `mock-lesson.json`**. There, *all* times, including `serverNow`, are relative to the `atMs` of the event or response that carries them. The mock converts them to `Iso` strings. Every other file uses absolute times.
- **Optional vs nullable:** `field?: T` → the key is omitted when unset. `field: T | null` → the key is always present (`null` when unset). No unknown keys. `Int` fields are integers.
- **Unions:** the discriminator key (`kind`, `item`) comes first.
- **`mock-lesson.json` responses:** keys are hub method names; `"Method.variant"` (e.g. `"SetAvatar.photo"`) is the response for one specific input. An array means successive calls get successive values.
- **Comments:** only `mock-lesson.json` and `hub-errors.json` may have a top-level `"comment"` key.
- **Shares** are 0..1 rounded to 0.1. With fewer than 10 players every numeric aggregate is `null` (`RevealHost` counter shares and `pointsReturned`, `Report` shares, `mainTrick.classShare`, `RoundEndedHost.blitzCounts`).

## File name → type
A file whose name matches a pattern holds exactly one value of that type. Suffixes (`-small`, `-legit`, `-none`, …) are variants of the same type.

### Realtime (`realtime.ts`)
| Pattern | Type |
|---|---|
| `scenario-*.json` | `Scenario` |
| `round-started-player*.json` | `RoundStartedPlayer` |
| `round-started-host*.json` | `RoundStartedHost` |
| `round-ended-player*.json` | `RoundEndedPlayer` |
| `round-ended-host*.json` | `RoundEndedHost` |
| `probe-*.json` | `Probe` |
| `answers.json` | `Answer[]` |
| `chest-items.json` | `ChestItem[]` |
| `avatar-choices.json` | `AvatarChoice[]` |
| `leaderboard*.json` | `Leaderboard` |
| `inventory.json` | `Inventory` |
| `join-request*.json` | `JoinRequest` |
| `join-result*.json` | `JoinResult` |
| `host-state*.json` | `HostState` |
| `ask-request.json` | `AskRequest` |
| `ask-resolved*.json` | `AskResolved` |
| `phase-changed-*.json` | `PhaseChanged` |
| `reveal-host*.json` | `RevealHost` |
| `reveal-player*.json` | `RevealPlayer` |

### REST (`openapi.yaml` schemas)
| Pattern | Schema |
|---|---|
| `create-room.json` | `CreateRoom` |
| `room-created.json` | `RoomCreated` |
| `room-info.json` | `RoomInfo` |
| `report*.json` | `Report` |
| `article-summary.json` | `ArticleSummary` |
| `article.json` | `Article` |
| `stat.json` | `Stat` |
| `check-result*.json` | `CheckResult` |
| `check-ask-request.json` | `CheckAskRequest` |
| `check-ask-chunk*.json` | `CheckAskChunk` |
| `problem-*.json` | `Problem` |
| `admin-scenario-input.json` | `ScenarioInput` |
| `admin-scenario*.json` (other) | `ScenarioRecord` |
| `admin-article-input.json` | `ArticleInput` |
| `admin-article.json` | `ArticleRecord` |
| `admin-stat.json` | `StatRecord` |
| `news-items.json` | `NewsItem[]` |
| `faq-items.json` | `FaqItem[]` |

Match the most specific pattern first (`*-input` before `admin-scenario*`, `article-summary` before `article`).

### Special files (not round-tripped as a single type)
| File | Content |
|---|---|
| `mock-lesson.json` | `{ comment, responses, timeline }`: scripted lesson for the frontend mock. Each timeline entry is `{ atMs, to: host\|player\|both, event, payload }`; the payload is checked against the event's type. |
| `engine-golden.json` | Engine test vectors: Beta updates and picks for a given θ. |
| `hub-errors.json` | `{ comment, methods }`: for every `PlayerHub`/`HostHub` method, the `HubErrorCode`s it can reject with. Backend tests assert no other code is thrown; the frontend uses it to map errors to UI. |

## Content rules
- **Brands:** only names from `content/brands.json`. Real messages use `brand.domain`, scams use `brand.fakeDomains`. No real brand names anywhere, file names included.
- **Avatars, cosmetics, badges:** only ids from `content/avatars.json`.
- **Shared roster** (use exactly; 24 players unless a file is the small-class variant with 6):

  | playerId | nick | avatar |
  |---|---|---|
  | `me` | Lagující Krtek | skin `cap-red` (the mock's own player) |
  | `p2` | Mlžný Sumec | animal `catfish` |
  | `p3` | Rychlý Tapír | skin `glasses-gold` |
  | `p4` | Turbo Jezevec | animal `badger` (the teacher, flagged player) |

- **Lookalikes** change exactly one character of a real classmate's nick, never the receiver's own. The canonical lookalike shown to `me` is `Mlzný Sumec` (from `Mlžný Sumec`, ž→z).
- **Probes** follow `api/CLAUDE.md` → Probes (≤ 5 per player, ≥ 45 s apart except `supportRestore` right after that player's `lag`, `lag.autoResumeAfterMs` = 10000, `lag` `expiresAt` ≥ arrival + `spinnerMs` + `autoResumeAfterMs` + 5 s).
- **Czech text:** natural teen slang for friends, dry for banks and couriers, emoji spam for giveaways (patterns from `docs/research.md`). AI check fixtures use fake demo messages only and never say "bezpečné".
- **Facts and sources:** stats and `realCase` use real Czech public sources (policie.gov.cz preferred) with exact URLs.

## Ownership
Only the backend edits fixtures. Every contract change updates or adds the affected fixtures (and `../CHANGELOG.md`) in the same PR, labelled `contract`.
