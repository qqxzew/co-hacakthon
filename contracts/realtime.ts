/**
 * Realtime contract — SINGLE SOURCE OF TRUTH for the SignalR hub.
 * Backend mirrors these as C# records (camelCase JSON, enums as camelCase strings).
 * Frontend imports from here via the `$contracts` alias. Never redefine locally.
 *
 * Hub URL: /hub/game   Protocol: JSON
 * Times: ISO-8601 UTC strings. Client computes serverOffset from `serverNow`.
 * Change policy: see CHANGELOG.md. Version: v1-draft
 */

export type Iso = string;
export type Id = string;

// ───────────────────────── Enums ─────────────────────────
export type Phase = 'lobby' | 'video' | 'quiz' | 'reveal' | 'warm' | 'ended';
export type Trigger = 'urgency' | 'reward' | 'authority' | 'lossFear' | 'friend' | 'crowd';
export type World = 'gaming' | 'marketplace' | 'social' | 'family' | 'easyMoney' | 'sms';
export type RoundKind = 'tapFlag' | 'liveChat' | 'var' | 'domain' | 'blitz' | 'bet' | 'team';
export type RoundMode = 'common' | 'personal';
export type Modifier = 'chaos' | 'fog' | 'streak' | 'flip';
export type TeamColor = 'red' | 'blue' | 'green' | 'yellow';
export type Emoji = '😂' | '💀' | '🤨' | '🔥';
export type ProbeKind =
  | 'photoUpload' | 'smsCode' | 'boost' | 'supportRestore'
  | 'accountRisk' | 'gift' | 'crowdBonus' | 'lag';
export type ProbeAction = 'comply' | 'dismiss' | 'typed' | 'ask' | 'wait';
export type RoundResult = 'correct' | 'wrong' | 'timeout';
export type ChainOutcome = 'fell' | 'resisted' | 'verified' | 'ignored';

// ───────────────────────── Players ─────────────────────────
export interface Avatar { kind: 'skin' | 'animal'; id: string }
export type AvatarChoice = Avatar | { kind: 'photo' }; // 'photo' = probe; server returns a default skin

export interface PlayerPublic {
  playerId: Id;
  nick: string;
  avatar: Avatar;
  cosmetics: string[];          // e.g. 'detectiveHat', 'goldenLens'
  team?: TeamColor;
}

// ───────────────────────── Scenario content ─────────────────────────
/** One tappable/visible piece of text. `isFlag` is NEVER sent during a round; flags arrive in RoundEnded*. */
export interface Zone { zoneId: Id; text: string; kind?: 'text' | 'link' | 'button' | 'image' }

export interface ScenarioItem {
  itemId: Id;
  from: 'them' | 'me' | 'system';
  parts: Zone[];
  delayMs?: number;             // liveChat/var: when this item appears after round start
}

export interface Scenario {
  scenarioId: Id;
  world: World;
  channel: 'chat' | 'sms' | 'email' | 'web' | 'notification';
  brand?: string;               // fake brand from content/brands.json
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
  | { kind: 'tap'; zoneId: Id }
  | { kind: 'option'; optionId: Id }
  | { kind: 'stop'; itemId: Id }
  | { kind: 'swipe'; marks: { cardId: Id; fake: boolean }[] }
  | { kind: 'bet'; optionId: Id; percent: number };           // 0..100

// ───────────────────────── Rounds ─────────────────────────
export interface RoundStartedHost {
  roundId: Id; index: number; total: number;
  kind: RoundKind; mode: RoundMode; modifiers: Modifier[];
  content: RoundContent | null;  // only for mode 'common'
  secretLabel: boolean;          // show "TAJNÉ KOLO" badge (also used on normal rounds)
  unlockAt: Iso; endsAt: Iso;
}

export interface RoundStartedPlayer {
  roundId: Id; index: number; total: number;
  kind: RoundKind; mode: RoundMode; modifiers: Modifier[];
  content: RoundContent;
  card: { label: string; multiplier: number } | null;   // looks like a random drop
  secretLabel: boolean;
  canVerify: boolean; verifyCostMs: number;
  unlockAt: Iso; endsAt: Iso;
}

export interface RoundEndedHost {
  roundId: Id;
  answered: number; players: number;
  flagZoneIds: Id[];
  heatmap: Record<Id, number> | null;          // zoneId → tap count (common tap rounds)
  optionCounts: Record<Id, number> | null;
  correctOptionId: Id | null;
  breakdown: { trick: Trigger; lines: string[] } | null;  // Czech, ≤ 3 short lines
}

export interface RoundEndedPlayer {
  roundId: Id;
  result: RoundResult;
  flagZoneIds: Id[];
  correctOptionId: Id | null;
  pointsGained: number; total: number; rank: number;
  chest: { chestId: Id } | null;               // offer: pick 1 of 3
}

export interface LeaderboardEntry extends PlayerPublic { score: number; rank: number }
export interface Leaderboard { entries: LeaderboardEntry[]; teams?: Record<TeamColor, number> }

// ───────────────────────── Chests, shop, ask ─────────────────────────
export type ChestItem =
  | { item: 'coins'; amount: number }
  | { item: 'x2' }
  | { item: 'shield' }
  | { item: 'take'; amount: number; fromNick: string }
  | { item: 'swap'; withNick: string }
  | { item: 'probe' };                          // the actual probe arrives as a Probe event

export interface ShopItem { itemId: 'cheapVerify' | 'shield' | 'xray' | 'silent'; price: number; name: string }

export interface AskRequest { askId: Id; fromNick: string; quote: string }  // to the classmate being impersonated
export interface AskResolved { askId: Id; sentIt: boolean; pointsGained: number }

// ───────────────────────── Probes ─────────────────────────
export type ProbePayload =
  | { kind: 'smsCode'; smsSender: string; smsText: string; prompt: string }
  | { kind: 'boost'; title: string; domain: string; seconds: number }
  | { kind: 'supportRestore'; from: string; text: string; cta: string }
  | { kind: 'accountRisk'; from: string; text: string; cta: string }
  | { kind: 'gift'; fromNick: string; giftName: string }        // fromNick = one-letter lookalike
  | { kind: 'crowdBonus'; text: string; countdownSec: number }
  | { kind: 'lag'; spinnerMs: number; loginBrand: string; domain: string; autoResumeAfterMs: number };

export interface Probe { probeId: Id; expiresAt: Iso; payload: ProbePayload }

// ───────────────────────── Reveal ─────────────────────────
export interface RevealHost {
  messagesCount: number;                                  // "Během hry vám přišlo N zpráv…"
  counters: { label: string; count: number | null; total: number }[];  // null when < 10 players
  stats: { value: string; label: string; sourceUrl: string }[];
  teacherCaught: { nick: string; fell: number } | null;
  podium: LeaderboardEntry[];                             // after points returned
  heroes: { nick: string; badge: string }[];
}

export interface ChainStep {
  at: Iso; probeKind: ProbeKind; outcome: ChainOutcome;
  text: string;            // ready-to-show Czech sentence
  context: string | null;  // e.g. "4 s po postupu na 2. místo"
}

export interface RevealPlayer {
  chain: ChainStep[];
  mainTrick: { trigger: Trigger; label: string; classShare: number | null } | null;
  lookalike: { original: string; fake: string } | null;
  sameTrick: { world: World; title: string; preview: string }[];   // 3 items
  pointsReturned: number; finalScore: number; finalRank: number;
  badges: string[];
  closingLine: string;
}

// ───────────────────────── Hub: client → server ─────────────────────────
export interface JoinResult {
  player: PlayerPublic; rerollsLeft: number; phase: Phase;
  serverNow: Iso; rules: string; resumed: boolean; isTeacher: boolean;
}
export interface HostState {
  code: string; phase: Phase; serverNow: Iso; players: PlayerPublic[];
  settings: { grade: 7 | 8 | 9; quizMinutes: number; trapsEnabled: boolean; sound: boolean };
}

export interface PlayerHub {
  Join(code: string, sessionId: Id, teacherToken?: string): Promise<JoinResult>;
  RerollNick(): Promise<{ nick: string; rerollsLeft: number }>;
  SetAvatar(choice: AvatarChoice): Promise<{ avatar: Avatar }>;
  SetWorlds(worlds: World[]): Promise<void>;
  Answer(roundId: Id, answer: Answer): Promise<{ accepted: boolean }>;
  Verify(roundId: Id): Promise<{ realSender: string; hint: string | null }>;
  AskFriend(roundId: Id): Promise<{ askId: Id }>;
  RespondAsk(askId: Id, sentIt: boolean): Promise<void>;
  OpenChest(chestId: Id, slot: 0 | 1 | 2): Promise<ChestItem>;
  Buy(itemId: ShopItem['itemId']): Promise<{ ok: boolean; total: number }>;
  ProbeAction(probeId: Id, action: ProbeAction): Promise<void>;   // never send typed characters
  React(emoji: Emoji): Promise<void>;                             // server rate-limits 1 / 10 s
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
export interface HostEvents {
  PlayerJoined(p: PlayerPublic): void;
  PlayerLeft(e: { playerId: Id }): void;
  PlayerUpdated(p: PlayerPublic): void;
  PhaseChanged(e: { phase: Phase; endsAt: Iso | null; videoUrl?: string }): void;
  RoundStartedHost(e: RoundStartedHost): void;
  AnswerCount(e: { roundId: Id; answered: number; players: number }): void;
  RoundEndedHost(e: RoundEndedHost): void;
  Leaderboard(e: Leaderboard): void;
  ShopOpened(e: { endsAt: Iso }): void;
  ShopClosed(): void;
  EmojiBurst(e: { emoji: Emoji; count: number }): void;
  RevealHost(e: RevealHost): void;
  Paused(e: { paused: boolean }): void;
}

export interface PlayerEvents {
  PhaseChanged(e: { phase: Phase; endsAt: Iso | null }): void;
  RoundStartedPlayer(e: RoundStartedPlayer): void;
  RoundEndedPlayer(e: RoundEndedPlayer): void;
  Leaderboard(e: Leaderboard): void;
  ShopOpened(e: { items: ShopItem[]; endsAt: Iso }): void;
  ShopClosed(): void;
  Probe(e: Probe): void;
  ProbeClosed(e: { probeId: Id }): void;        // server-side expiry
  AskRequest(e: AskRequest): void;
  AskResolved(e: AskResolved): void;
  Locked(e: { until: Iso; reason: 'wrongStreak' }): void;
  RevealPlayer(e: RevealPlayer): void;
  Kicked(): void;
  Paused(e: { paused: boolean }): void;
}
