# Product spec

Read only the section you need. This describes behavior; `contracts/` defines the data and `web/` decides the visuals.

## 1. Goal
**Challenge (Policie ČR):** a 45-min lesson for kids 10–15. Our target is 13–15. The kid recognizes pressure in a message and verifies it through an independent channel before clicking, paying or sharing.

**Our angle:** the lesson itself scams the kids, safely, and then shows each kid how they gave themselves away. People believe what they figured out themselves.

**Stealth principle:** every algorithm decision is disguised as game randomness (chests, cards, events, "lag"). Kids should feel luck, never targeting.

## 2. Lesson timeline (45 min)
| min | phase | projector | phones |
|---|---|---|---|
| before bell–3 | lobby | QR, players, emoji | join, nick, avatar, worlds, rule screen |
| 3–5 | video | 60–90 s dark cinematic video; the word "scam" is never said | waiting |
| 5–25 | quiz | rounds, heatmaps, leaderboard | rounds, probes, chests, shop |
| 25–33 | reveal | class counters, stats, teacher caught, points returned, podium | Scam Wrapped |
| 33–38 | warm | Zastav–Zavěs–Zkontroluj, numbers, QR to /pomoc | help button |
| 38–45 | buffer | report available to the teacher | — |

- **Hard reveal:** the server cuts the remaining rounds at `quizStart + quizMinutes`.
- **Rule screen at join:** "Nikomu nevěř. Ve hře můžou být podrazy. Nic skutečného neodchází a všechno se smaže na konci hodiny."

## 3. Quiz mechanics
- **Pattern:** common → personal → personal → common… Round kind changes every 2–3 rounds; 60–90 s per round. Two 30 s shop breaks.
- **Common round:** same scenario for everyone; the projector shows a heatmap of tapped zones and a ≤ 3-line breakdown.
- **Personal round:** the engine picks the scenario per kid; the projector shows only an answered counter.
- **Round kinds:**
  - tapFlag: tap the suspicious part
  - liveChat: messages arrive with "typing…", pick a reply
  - var: press STOP where you should have stopped
  - domain: pick the real URL, 8 s
  - blitz: swipe fake/ok
  - bet: stake 0–100 % on your answer
  - team: random teams
- **Verify (Ověřit):** costs 3 s, reveals the real sender, earns more than the speed bonus. Verifying is always the best strategy, by design.
- **Ask (Zeptat se):** on a message "from a classmate", the real classmate gets "Posílal jsi to?"; "No" → points for both. This is verification through an independent channel, built into the game.
- **Reading threshold:** answers unlock after 1.5 s; 3 wrong answers in a row → 5 s lock.
- **Chests** after a correct answer (pick 1 of 3): coins, ×2, shield, take, swap, or a probe. The engine chooses the contents.
- **Difficulty card** "⚡ Těžká ×2": looks like a random drop, but it's actually the personal difficulty. The multiplier keeps the leaderboard fair.
- **Modifiers:** chaos (fake notifications over the question), fog, streak, leaderboard flip.
- **Other:** comeback chest for the bottom 30 %; projector emoji (4 types, 1 per 10 s); cosmetics for caught probes.
- **Teacher:** plays as a flagged player on their phone; on the projector, they are the host. To "it crashed", they answer "nevím, já hraju taky".

## 4. Probes (hidden layer)
**Rules:**
- A probe never looks like a quiz question.
- At most 20 % of players are inside a probe at the same moment.
- Probes are personal (own code, own lookalike, own world).
- At most 5 per kid; the strongest comes right after a rank-up.
- Every probe carries real scam signals, so it's a fair trap.

| trigger | probe | fell if |
|---|---|---|
| (join) | "Nahrát vlastní fotku" avatar tile (no file picker) | clicked |
| reward | chest "Swap s TOP 1 — potvrď kódem" + fake SMS "…Tento kód nikomu nesdělujte." | typed the code |
| urgency | "BOOST ×3 na 5 s" on a foreign domain | tapped |
| authority | after the player's lag: "Podpora Háček: kvůli výpadku jsi mohl přijít o body" | tapped "Obnovit" |
| lossFear | "Tvůj účet bude vyřazen ze hry, ověř se" | typed on the keypad |
| friend | gift from a one-letter lookalike of a real player's nick | confirmed without Ask |
| crowd | "1 284 hráčů z jiných škol už bonus vybralo, zbývá 0:45" | took it |

**Lag:** hits 2–3 players at a time. Spinner 4–6 s, then "Relace vypršela, přihlas se znovu" with a custom keypad. Waiting 10 s resumes the game; that's the right behavior.

## 5. Engine (summary; full spec in `api/CLAUDE.md`)
- 6 arms (triggers) per kid, discrete outcomes only. Default policy = LEAN on top of the Rule: warm-up, then the trick with the highest predicted fall chance; each round's content level aims at a 60 % fall chance. LEAN uses a prior learned from anonymous class aggregates of past lessons and the worlds the kid picked; until 20 lessons exist the Beta rule decides (it beat Thompson sampling in the simulator at 13 events).
- Probes weigh 1.0, quiz 0.5. Warm-up first, then argmax of sampled θ; no arm 3× in a row.
- It chooses the next personal round and the next probe.
- Output: the kid's main trick (for the reveal), and class shares (for the report).
- Policies are swappable: Thompson / Rule / ClassBandit (an AI Act fallback).

## 6. Reveal
- **Opening:** 3 s black, then "Během hry vám přišlo N zpráv, které nebyly součástí kvízu."
- **Projector:** class counters (no numbers if < 10 players), 2–3 Czech stats, teacher caught, points lost to probes returned to all plus a bonus per caught probe. Only then the podium and heroes.
- **Phone, Scam Wrapped cards:**
  1. chain of their probes with timestamps and context ("4 s po postupu na 2. místo");
  2. the trick that got them (phrased as a trick, never as the kid's emotion);
  3. lookalike vs. original nick;
  4. the same trick in 3 worlds ("Tohle je jeden a ten samý trik");
  5. points and rank;
  6. "Věděl jsi, že tu jsou podrazy. A stejně jsi to udělal. Venku tě nikdo neupozorní.";
  7. links to /kontrola and /pomoc, and the help button.
- **Help button:** anonymous → help screen right away; the report shows only yes/no.
- **Branding:** kids see only "Hodina s háčkem" until the reveal; the PČR logo appears at the end of the host reveal.

## 7. Report (teacher, after the lesson)
- RAM only; it disappears with the room. The teacher can print it.
- Contents: class trigger shares (rounded to 10 %, null if < 10 players), top actions, recommendation, help requested yes/no.

## 8. Portal
| route | content |
|---|---|
| `/` | Pitch for teachers and parents, how it works, data note, downloads (parent letter, school docs), CTAs |
| `/start` | Create a lesson: grade, length, traps on/off, sound, DPA checkbox |
| `/clanky` | Articles by world. Each: example scenario + interactive "najdi past", why it works, what to do, real Czech case + source |
| `/statistiky` | 3–5 numbers with sources |
| `/kontrola` | AI check: screenshot or text → findings (quote → trick → how to verify) + follow-up chat. Never "safe". Help block first on grooming/sexting/blackmail signals |
| `/pomoc` | 158, 112, 116 111, 116 006; "už se to stalo" checklist; ready first sentence for parents |
| `/jak-to-funguje` | How it works + data note + **live simulation** of the engine in the browser (Rust → WASM): the jury watches Thompson sampling find weak tricks vs random |
| `/admin` | Police/school staff add and approve scenarios, articles, stats (new scam = new template, live in game + articles after approval) |

Kids reach the game only via QR/code → `/play/[code]`; they never see `/` before the lesson.

## 9. Worlds (shells)
gaming (skins, trades, free currency, fake tournament) · marketplace (fake buyer + courier link, tickets) · social (vote for me, account takeover, collab, sell your nick) · family ("Ahoj mami, nové číslo", mom's card for skins) · easyMoney (paid likes, money mule) · sms (parcel, fine, bank). Patterns and real wording: `docs/research.md`.
