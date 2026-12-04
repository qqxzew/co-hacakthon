# Design guide (web/)

The living reference is `/dev/ui` (mock mode). Tokens are in `src/app.css`. This file says how to use them.

## Idea

The lesson _is_ a lure. The game looks like a slick night-time mobile game played on a dark lake, in
fishing-lure colours: chartreuse and blaze orange. Kids never feel "police lesson" until the reveal.
The portal (for teachers, parents and the jury) is the opposite: warm paper, ink and a highlighter pen.
It feels like a well-made public-service magazine, where someone marked the hooks in a scam message by hand.

Two surfaces:

|                   | **lake** (game: `/play`, `/host`)                                                                            | **paper** (portal, `/start`, report, admin)        |
| ----------------- | ------------------------------------------------------------------------------------------------------------ | -------------------------------------------------- |
| Wrapper class     | `lake` (+ `ripple` for the background)                                                                       | `paper` (+ `grain` for texture)                    |
| Background / text | `bg-ink` `text-bone`, muted `text-mute`                                                                      | `bg-paper` `text-print`, muted `text-print-2/3`    |
| Accent            | `lure` (primary), `blaze` (secondary), `alarm`, `ok`                                                         | `mark` (highlighter), `signal` (links, focus)      |
| Display type      | Archivo, `font-black wide` (expanded)                                                                        | Newsreader serif (`font-serif`) for headlines      |
| UI type           | Archivo                                                                                                      | Archivo                                            |
| Buttons           | `.btn` (+ `btn-blaze`, `btn-ghost`, `btn-alarm`, `btn-ok`, `btn-bone`, `btn-sm`, `btn-lg`): chunky, 3D press | `.pbtn` / `.pbtn-outline`: ink, hard offset shadow |
| Radius            | big and soft: `rounded-2xl`, `rounded-[1.6rem]`                                                              | small: `rounded-md`, max `rounded-xl`              |

Scenario content (`ScenarioView`) always renders in the device font (`font-phone`), so a fake message looks real.

## Rules that keep it human (and not "AI-generated")

- **No** purple/blue gradients, glassmorphism cards, glowing blobs, "✨", emoji used as section icons, or a centered hero with a pill badge above the headline.
- **No** grid of 3 identical cards, each with an icon in a circle, a title and two lines. If you have 3 things, give them different weights: a big numeral, a pull quote, a real example.
- **No** lorem ipsum, "Lorem", "Feature 1" or generic marketing filler ("Unlock the power of…"). Every line is real Czech copy for this product.
- Layouts are asymmetric and editorial: use a 12-col grid, offset columns, margin notes, rules (`border-rule`), big numerals (`wide font-black`), and real content (a scam message, a number with its source).
- Use our own `Icon.svelte` set, sparingly. Don't add icon libraries.
- Real data from contracts/fixtures or real sources only. Never invent numbers, cases or quotes.
- Motion has a purpose: things arrive (`animate-rise`), wobble on a wrong answer (`animate-wobble`), the caron dangles. Svelte transitions are fine. Always respect `prefers-reduced-motion` (already global).

## Game (lake) specifics

- Phone first: 360 px wide minimum, tap targets ≥ 44 px, thumbs at the bottom. Primary actions sit in a bottom bar (`sticky bottom-0`, safe-area padding `pb-[env(safe-area-inset-bottom)]`).
- One decision per screen. Big type. Countdown always visible during a round.
- The projector (`/host`) is read from 8 m away: `text-4xl` minimum for anything important; the scenario uses `ScenarioView size="projector"`. The teacher's controls are small and quiet in a corner, not in the class's face.
- **Probes must not look like quiz questions.** They imitate the phone (iOS/Android-style banners in `font-phone`, system blur) or the game shell (reward popups, connection errors, a "support" dialog in our own game style). They overlay the current screen; they don't replace it.
- Colours carry meaning: `lure` = go/correct/primary, `blaze` = verify/attention, `alarm` = stop/wrong/time running out, `ok` = success. Team colours: `team-red/blue/green/yellow`.
- Sound only through `$lib/game/sound` (respects the room setting and the gesture rule).

## Portal (paper) specifics

- Readable measure: `max-w-[68ch]` for body text, `text-[17px]/[1.6]` or larger.
- Headlines in Newsreader, sentence case, can use `.mark` on the key phrase (one per screen, not everywhere).
- Sources are visible and real: a small `↗` external link with the source name, e.g. "Policie ČR".
- Calls to action: `.pbtn`. Secondary links: `.plink`.

## Copy (Czech)

- Kids (game): casual "ty", short, game slang where natural, never moralizing, never blaming ("Naletěl jsi" is fine at the reveal; "Měl jsi být opatrnější" is not).
- Teachers/parents (portal): calm, concrete, "vy". Say what happens and why.
- All strings live in `src/lib/i18n/cs/*.ts`, one file per area.
- Allowed facts only: 3Z = Zastav – Zavěs – Zkontroluj; 158 police, 112 emergency, 116 111 Linka bezpečí (children and young people up to 26, nonstop, anonymous, also chat), 116 006 Bílý kruh bezpečí. Never promise money comes back ("Rychlá reakce může pomoct" is the most we say).
- Never render the word "bezpečné" in AI-check results.

## Accessibility

- WCAG AA contrast. `lure` on `ink` and `print` on `paper` are both fine; don't put `mute` text on `ink-3`.
- Every interactive thing is a `<button>` or `<a>`, with a visible focus ring (global).
- Live regions for countdowns/toasts where useful (`aria-live="polite"`).
