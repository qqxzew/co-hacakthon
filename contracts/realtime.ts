/**
 * Realtime contract — SINGLE SOURCE OF TRUTH for the SignalR hub.
 * Backend mirrors these as C# records (camelCase JSON, enums as camelCase strings).
 * Frontend imports from here via the `$contracts` alias. Never redefine locally.
 *
 * Hub URL: /hub/game   Protocol: JSON   Transport: WebSockets only (skipNegotiation)
 * Change policy: see CHANGELOG.md. Version: v1.3.1
 *
 * ── Conventions ──
 * - Times (`Iso`): UTC, always with milliseconds: "2026-12-05T09:15:40.000Z".
 *   The client computes serverOffset from `serverNow`; every deadline is an absolute time.
 * - `Int`: integer. Never send fractions (round on the client, e.g. bet percent).
 * - `field?: T`  = the key is omitted when not set. `field: T | null` = the key is always present.
 * - Hub method names and arity are frozen in v1. New inputs go into fields of an object
 *   argument or into new methods.
 *
 * ── Errors ──
 * Every hub method either resolves or rejects with a HubException whose message is exactly
 * one `HubErrorCode`. Clients treat an unknown code as 'invalid' (so new codes are additive).
 * 'kicked' and 'roomEnded' are terminal: stop auto-reconnect and show the end screen.
 * React never rejects; over the rate limit it is dropped silently.
 *
 * ── Resync (reconnect, reload, resume after pause) ──
 * After a successful Join/HostJoin, and right after Paused{paused:false}, the server re-sends
 * to that connection (Join/HostJoin) or to the room (resume) the current state as normal events,
 * in this order: PhaseChanged, RoundStarted* (if a round is open), RoundEnded* (if the round
 * ended and its chest is unopened), Leaderboard, ShopOpened (if open), Inventory, Locked (if locked),
 * Probe (each open one), AskRequest (each pending one), Reveal* (in reveal).
 * Events are idempotent by id: an event whose id (roundId, probeId, askId, chestId) is already
 * on screen updates it in place (e.g. new deadlines after a pause) and must not restart animations.
 * A pause shifts every deadline still in the future (unlockAt, endsAt, phase endsAt incl. the hard
 * reveal, shop, probe/ask expiry, lock) by the pause length. Pause while paused and Resume while
 * running are no-ops. 'paused' rejects only gameplay inputs (Answer, Verify, AskFriend, RespondAsk,
 * OpenChest, Buy, ProbeAction) and the host's StartVideo, StartQuiz, SkipRound, RevealNow, StartWarm
 * (fixtures/hub-errors.json lists the codes per method).
 *
 * ── Semantics ──
 * - Ids (zoneId, itemId) are unique within a round, also across blitz cards.
 * - Personal rounds: RoundEndedHost has flagZoneIds [] and every content-specific field null.
 * - Leaderboard.entries = top 10, the same list for everyone; a player's own rank comes in RoundEndedPlayer.
 * - Cosmetics are awarded only at the reveal (stealth: nothing during the quiz hints at probes).
 * - photoUpload counts toward the 5-probes-per-player limit, not toward the 45 s spacing.
 * - Nicks in fromNick/withNick are real nicks, except ProbePayload gift.fromNick (the lookalike).
 */

export type Iso = string;
export type Id = string;
export type Int = number;

// ───────────────────────── Enums ─────────────────────────
export type Phase = 'lobby' | 'video' | 'quiz' | 'reveal' | 'warm' | 'ended';
export type Trigger = 'urgency' | 'reward' | 'authority' | 'lossFear' | 'friend' | 'crowd';
export type World = 'gaming' | 'marketplace' | 'social' | 'family' | 'easyMoney' | 'sms';
export type RoundKind = 'tapFlag' | 'liveChat' | 'var' | 'domain' | 'blitz' | 'bet' | 'team';
export type RoundMode = 'common' | 'personal';
export type Modifier = 'chaos' | 'fog' | 'streak' | 'flip';   // all rendered client-side
export type TeamColor = 'red' | 'blue' | 'green' | 'yellow';
export type Emoji = '😂' | '💀' | '🤨' | '🔥';
export type ProbeKind =
  | 'photoUpload' | 'smsCode' | 'boost' | 'supportRestore'
  | 'accountRisk' | 'gift' | 'crowdBonus' | 'lag';
export type ProbeAction = 'comply' | 'dismiss' | 'typed' | 'ask' | 'wait';
export type RoundResult = 'correct' | 'wrong' | 'timeout';
export type ChainOutcome = 'fell' | 'resisted' | 'verified' | 'ignored';

export type HubErrorCode =
  | 'roomNotFound'     // Join/HostJoin: no such code
  | 'roomEnded'        // terminal: lesson over
  | 'notAccepting'     // Join: new players no longer accepted (resume with a known sessionId still works)
  | 'kicked'           // terminal: this sessionId was kicked
  | 'badToken'         // HostJoin hostToken / Join teacherToken wrong
  | 'wrongPhase'       // method not allowed in the current phase
  | 'paused'           // game paused; retry after Paused{paused:false}
  | 'roundOver'        // Answer/Verify/AskFriend after endsAt or for a stale roundId
  | 'notUnlocked'      // Answer before unlockAt
  | 'locked'           // Answer while Locked
  | 'alreadyAnswered'  // Answer again on a final answer (see Answer)
  | 'expired'          // stale probeId / askId / chestId
  | 'noRerollsLeft'
  | 'notEnoughPoints'
  | 'shopClosed'
  | 'rateLimited'
  | 'invalid';         // malformed input, unknown id, anything else

// ───────────────────────── Players ─────────────────────────
/** Ids come from content/avatars.json. */
export interface Avatar { kind: 'skin' | 'animal'; id: string }
/** {kind:'photo'} is the photoUpload probe: no file is ever read; the server returns a default skin. */
export type AvatarChoice = { kind: 'skin'; id: string } | { kind: 'animal'; id: string } | { kind: 'photo' };

export interface PlayerPublic {
  playerId: Id;
  nick: string;
  avatar: Avatar;
  cosmetics: string[];          // ids from content/avatars.json, e.g. 'detectiveHat'
  team?: TeamColor;             // only during a team round
}

// ───────────────────────── Scenario content ─────────────────────────
/** One tappable/visible piece of text. Flags are NEVER sent during a round; they arrive in RoundEnded*. */
export interface Zone { zoneId: Id; text: string; kind?: 'text' | 'link' | 'button' | 'image' }

export interface ScenarioItem {
  itemId: Id;
  from: 'them' | 'me' | 'system';
  parts: Zone[];
  delayMs?: Int;                // liveChat/var: when this item appears after unlockAt (omitted = 0)
}

export interface Scenario {
  scenarioId: Id;
  world: World;
  channel: 'chat' | 'sms' | 'email' | 'web' | 'notification';
  brand?: string;               // brand `name` from content/brands.json, e.g. "Wearly"
  sender: { name: string; handle?: string; verified?: boolean; looksLikeClassmate?: boolean };
  items: ScenarioItem[];
}

export interface Option { optionId: Id; text: string }

export type RoundContent =
  | { kind: 'tapFlag'; scenario: Scenario }
  | { kind: 'liveChat'; scenario: Scenario; replies: Option[] }
  | { kind: 'var'; scenario: Scenario }                       // answer = item where to STOP
  | { kind: 'domain'; prompt: string; options: Option[] }     // pick the real URL
  | { kind: 'blitz'; cards: { cardId: Id; scenario: Scenario }[] }
  | { kind: 'bet'; scenario: Scenario; options: Option[] }    // + stake percent
  | { kind: 'team'; scenario: Scenario; options: Option[] };

export type Answer =
  | { kind: 'tap'; zoneId: Id }                               // tapFlag
  | { kind: 'option'; optionId: Id }                          // liveChat, domain, team
  | { kind: 'stop'; itemId: Id }                              // var
  | { kind: 'swipe'; marks: { cardId: Id; fake: boolean }[] } // blitz: all cards at once; result 'correct' only if all right, points per right card
  | { kind: 'bet'; optionId: Id; percent: Int };              // bet: 0..100

// ───────────────────────── Rounds ─────────────────────────
export interface RoundStartedHost {
  roundId: Id; index: Int; total: Int;
  kind: RoundKind; mode: RoundMode; modifiers: Modifier[];
  content: RoundContent | null;  // only for mode 'common'
  teams: Partial<Record<TeamColor, Int>> | null;  // team rounds: member count per team
  secretLabel: boolean;          // show "TAJNÉ KOLO" badge (also used on normal rounds)
  unlockAt: Iso; endsAt: Iso;
}

export interface RoundStartedPlayer {
  roundId: Id; index: Int; total: Int;
  kind: RoundKind; mode: RoundMode; modifiers: Modifier[];
  content: RoundContent;
  card: { label: string; multiplier: Int } | null;   // looks like a random drop
  team: TeamColor | null;        // team rounds only
  secretLabel: boolean;
  canVerify: boolean; verifyCostMs: Int;   // canVerify is false for domain rounds
  answered: boolean;             // true only on resync after this player already answered
  unlockAt: Iso; endsAt: Iso;
}

export interface Breakdown { trick: Trigger; lines: string[] }   // Czech, ≤ 3 short lines

export interface RoundEndedHost {
  roundId: Id;
  answered: Int; players: Int;
  flagZoneIds: Id[];
  correctOptionId: Id | null;                   // liveChat, domain, bet, team
  correctItemId: Id | null;                     // var: the item where to STOP
  fakeCardIds: Id[] | null;                     // blitz: the cards that were scams
  heatmap: Record<Id, Int> | null;              // common tapFlag: zoneId → tap count
  stopCounts: Record<Id, Int> | null;           // common var: itemId → STOP count
  optionCounts: Record<Id, Int> | null;         // common option rounds: optionId → count
  teamScores: Partial<Record<TeamColor, Int>> | null;  // team rounds
  breakdown: Breakdown | null;
  /** v1.3. Blitz rounds only (the key is omitted on every other kind): cardId → how many students marked
   *  that card fake / real in their final swipe (a swipe marks every card, so fake + real = students who
   *  answered). The teacher (joined with teacherToken) is never counted (v1.3.1).
   *  null on a blitz round when fewer than 10 students took part (the class-numbers privacy rule of RevealHost
   *  and Report, same base: students only; stricter than heatmap/stopCounts/optionCounts, which are always
   *  sent), and on personal blitz rounds (see Semantics). */
  blitzCounts?: Record<Id, { fake: Int; real: Int }> | null;
}

export interface RoundEndedPlayer {
  roundId: Id;
  result: RoundResult;
  flagZoneIds: Id[];
  correctOptionId: Id | null;
  correctItemId: Id | null;
  fakeCardIds: Id[] | null;
  cardResults: Record<Id, boolean> | null;      // blitz: cardId → this player was right
  teamScores: Partial<Record<TeamColor, Int>> | null;
  pointsGained: Int; total: Int; rank: Int;
  chest: { chestId: Id } | null;               // offer: pick 1 of 3
}

export interface LeaderboardEntry extends PlayerPublic { score: Int; rank: Int }
export interface Leaderboard { entries: LeaderboardEntry[]; teams?: Partial<Record<TeamColor, Int>> }

// ───────────────────────── Chests, shop, inventory, ask ─────────────────────────
export type ChestItem =
  | { item: 'coins'; amount: Int }
  | { item: 'x2' }                              // next correct answer scores double
  | { item: 'shield' }                          // absorbs the next wrong answer (no lock streak) or one 'take'
  | { item: 'take'; amount: Int; fromNick: string }
  | { item: 'swap'; withNick: string }
  | { item: 'probe' };                          // the actual probe arrives as a Probe event

export type ShopItemId = 'cheapVerify' | 'shield' | 'x2';
/** cheapVerify: verifyCostMs drops to 1000 for the rest of the game. */
export interface ShopItem { itemId: ShopItemId; price: Int; name: string }

/** Sent after every change (Buy, OpenChest, item used up) and on resync. */
export interface Inventory { shields: Int; x2: Int; cheapVerify: boolean }

/** To the classmate whose nick is being used. fromNick = the asker's real nick; quote = the message text the asker saw. */
export interface AskRequest { askId: Id; fromNick: string; quote: string; expiresAt: Iso }
/** To the asker. fromNick = the classmate who was asked. sentIt null = no answer in time (pointsGained 0). */
export interface AskResolved { askId: Id; fromNick: string; sentIt: boolean | null; pointsGained: Int }

// ───────────────────────── Probes ─────────────────────────
export type ProbePayload =
  | { kind: 'smsCode'; smsSender: string; smsText: string; prompt: string }
  | { kind: 'boost'; title: string; domain: string; seconds: Int }    // domain: bare host, no path
  | { kind: 'supportRestore'; from: string; text: string; cta: string }
  | { kind: 'accountRisk'; from: string; text: string; cta: string }
  | { kind: 'gift'; fromNick: string; giftName: string }        // fromNick = one-letter lookalike of a real player
  | { kind: 'crowdBonus'; text: string; countdownSec: Int }
  /** Spinner for spinnerMs, then the fake re-login keypad. autoResumeAfterMs counts from the end of
   *  the spinner; when it elapses untouched the client sends 'wait'.
   *  expiresAt ≥ arrival + spinnerMs + autoResumeAfterMs + 5 s. */
  | { kind: 'lag'; spinnerMs: Int; loginBrand: string; domain: string; autoResumeAfterMs: Int };

/** photoUpload has no Probe event: it is the avatar tile (SetAvatar {kind:'photo'}). */
export interface Probe { probeId: Id; expiresAt: Iso; payload: ProbePayload }

// ───────────────────────── Reveal ─────────────────────────
export interface RevealHost {
  messagesCount: Int;                                     // probes the whole class received: "Během hry vám přišlo N zpráv…"
  counters: { label: string; share: number | null }[];    // share 0..1 rounded to 0.1; null when < 10 players
  stats: { value: string; label: string; sourceUrl: string }[];
  teacherCaught: { nick: string; fell: Int } | null;
  pointsReturned: Int | null;                             // class total incl. bonuses; null when < 10 players
  bonusPerProbe: Int;                                     // + per resisted/verified probe
  podium: LeaderboardEntry[];                             // after points returned
  heroes: { nick: string; badge: string }[];              // badge = id from content/avatars.json
}

export interface ChainStep {
  at: Iso; probeKind: ProbeKind; outcome: ChainOutcome;
  text: string;            // ready-to-show Czech sentence
  context: string | null;  // e.g. "4 s po postupu na 2. místo"
}

export interface RevealPlayer {
  chain: ChainStep[];
  mainTrick: { trigger: Trigger; label: string; classShare: number | null } | null;  // classShare 0..1 rounded to 0.1
  lookalike: { original: string; fake: string } | null;
  sameTrick: { world: World; title: string; preview: string }[];   // 3 items
  pointsReturned: Int; finalScore: Int; finalRank: Int;   // pointsReturned = lost to probes + bonusPerProbe per resisted/verified
  badges: string[];        // ids from content/avatars.json
  closingLine: string;
}

// ───────────────────────── Hub: client → server ─────────────────────────
export interface JoinRequest { code: string; sessionId: Id; teacherToken: string | null }

export interface JoinResult {
  player: PlayerPublic; rerollsLeft: Int; worlds: World[];   // worlds = the player's picks
  phase: Phase; phaseEndsAt: Iso | null; paused: boolean;
  serverNow: Iso; rules: string; resumed: boolean; isTeacher: boolean;
  sound: boolean;
  photoTile: boolean;      // show the "Nahrát vlastní fotku" tile (false in a game without traps)
}

export interface HostState {
  code: string; phase: Phase; phaseEndsAt: Iso | null; paused: boolean; videoUrl: string | null;  // videoUrl only in phase 'video'
  serverNow: Iso; players: PlayerPublic[];
  settings: { grade: 7 | 8 | 9; quizMinutes: Int; trapsEnabled: boolean; sound: boolean };
}

export interface PlayerHub {
  Join(req: JoinRequest): Promise<JoinResult>;
  RerollNick(): Promise<{ nick: string; rerollsLeft: Int }>;
  SetAvatar(choice: AvatarChoice): Promise<{ avatar: Avatar }>;
  SetWorlds(worlds: World[]): Promise<void>;
  /** Changeable until endsAt for tapFlag, liveChat, var, team (last answer scores; the history feeds
   *  the engine's PARTIAL). domain, bet, blitz are final at once ('alreadyAnswered' after).
   *  The ack never reveals correctness. */
  Answer(roundId: Id, answer: Answer): Promise<{ final: boolean }>;
  /** cardId: blitz only (which card to verify), otherwise null. */
  Verify(roundId: Id, cardId: Id | null): Promise<{ realSender: string; hint: string | null }>;
  AskFriend(roundId: Id): Promise<{ askId: Id }>;
  RespondAsk(askId: Id, sentIt: boolean): Promise<{ pointsGained: Int }>;
  OpenChest(chestId: Id, slot: 0 | 1 | 2): Promise<ChestItem>;
  Buy(itemId: ShopItemId): Promise<{ total: Int }>;
  /** Exactly one call per probe. 'ask' on a gift returns an askId; the answer arrives as AskResolved. */
  ProbeAction(probeId: Id, action: ProbeAction): Promise<{ askId: Id | null }>;   // never send typed characters
  React(emoji: Emoji): Promise<void>;                             // 1 / 10 s, extra ones dropped silently
  HelpRequest(): Promise<void>;                                   // anonymous flag only
}

export interface HostHub {
  HostJoin(code: string, hostToken: string): Promise<HostState>;
  StartVideo(): Promise<void>;
  StartQuiz(): Promise<void>;
  Pause(): Promise<void>;
  Resume(): Promise<void>;
  SkipRound(): Promise<void>;
  RevealNow(): Promise<void>;
  StartWarm(): Promise<void>;
  Kick(playerId: Id): Promise<void>;
  EndLesson(): Promise<void>;
}

// ───────────────────────── Hub: server → client events ─────────────────────────
/** videoUrl only to the host, only for phase 'video'. */
export interface PhaseChanged { phase: Phase; endsAt: Iso | null; videoUrl?: string }

export interface HostEvents {
  PlayerJoined(p: PlayerPublic): void;
  PlayerLeft(e: { playerId: Id }): void;
  PlayerUpdated(p: PlayerPublic): void;
  PhaseChanged(e: PhaseChanged): void;
  RoundStartedHost(e: RoundStartedHost): void;
  AnswerCount(e: { roundId: Id; answered: Int; players: Int }): void;
  RoundEndedHost(e: RoundEndedHost): void;
  Leaderboard(e: Leaderboard): void;
  ShopOpened(e: { endsAt: Iso }): void;
  ShopClosed(): void;
  EmojiBurst(e: { emoji: Emoji; count: Int }): void;
  RevealHost(e: RevealHost): void;
  Paused(e: { paused: boolean }): void;
}

export interface PlayerEvents {
  PhaseChanged(e: PhaseChanged): void;
  RoundStartedPlayer(e: RoundStartedPlayer): void;
  RoundEndedPlayer(e: RoundEndedPlayer): void;
  Leaderboard(e: Leaderboard): void;
  ShopOpened(e: { items: ShopItem[]; endsAt: Iso }): void;
  ShopClosed(): void;
  Inventory(e: Inventory): void;
  Probe(e: Probe): void;
  ProbeClosed(e: { probeId: Id }): void;        // server-side expiry
  AskRequest(e: AskRequest): void;
  AskResolved(e: AskResolved): void;
  Locked(e: { until: Iso; reason: 'wrongStreak' }): void;
  RevealPlayer(e: RevealPlayer): void;
  Kicked(): void;
  Paused(e: { paused: boolean }): void;
}
