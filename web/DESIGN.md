# Design guide (web/)

The living reference is `/dev/ui` (mock mode). Tokens are in `src/app.css`. This file says how to use them.

## Idea

The lesson _is_ a lure. The game looks like a slick night-time mobile game played on a dark lake, in
fishing-lure colours: chartreuse and blaze orange. Kids never feel "police lesson" until the reveal.
The portal (for teachers, parents and the jury) is the opposite: a sober civic information site, the kind
a police force or a ministry would publish. White page, navy text, blue links, plain cards. It must not
borrow the game look.

Two surfaces:

|                   | **lake** (game: `/play`, `/host`)                                                                            | **paper** (portal, `/start`, report, admin)                    |
| ----------------- | ------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------- |
| Wrapper class     | `lake` (+ `ripple` for the background)                                                                       | `paper` (no texture)                                           |
| Background / text | `bg-ink` `text-bone`, muted `text-mute`                                                                      | white `bg-paper`, `text-print` (navy), `text-print-2/3`        |
| Accent            | `lure` (primary), `blaze` (secondary), `alarm`, `ok`; `pop` and `sky` for highlights                         | `signal` blue (links, buttons, focus), `warn` red, `mark` tint |
| Display type      | Archivo, `font-black wide` (expanded)                                                                        | Archivo `font-semibold`, sentence case, no italics             |
| UI type           | Archivo                                                                                                      | Archivo                                                        |
| Buttons           | `.btn` (+ `btn-blaze`, `btn-ghost`, `btn-alarm`, `btn-ok`, `btn-bone`, `btn-sm`, `btn-lg`): chunky, 3D press | `.pbtn` solid blue / `.pbtn-outline` white with border         |
| Radius            | big and soft: `rounded-2xl`, `rounded-[1.6rem]`                                                              | small: `rounded-md` / `rounded-lg` (`.card`)                   |

Scenario content (`ScenarioView`) always renders in the device font (`font-phone`), so a fake message looks real.

`.card`, `.pbtn`, `.pbtn-outline` and `.plink` belong to paper: `.card` only takes effect inside a `.paper` wrapper, so game
screens build their panels from lake tokens (`bg-ink-2`, `rounded-2xl`) and never use it.

## Rules that keep it human (and not "AI-generated")

- **No** purple/blue gradients, glassmorphism cards, glowing blobs, "✨", emoji used as section icons, or a centered hero with a pill badge above the headline.
- **No** grid of 3 identical cards, each with an icon in a circle, a title and two lines. If you have 3 things, give them different weights: a big numeral, a pull quote, a real example.
- **No** lorem ipsum, "Lorem", "Feature 1" or generic marketing filler ("Unlock the power of…"). Every line is real Czech copy for this product.
- Game layouts can be loud and asymmetric: big numerals (`wide font-black`), offset columns, real content (a scam message, a number with its source). The portal is calm and aligned (see below).
- Use our own `Icon.svelte` set, sparingly. Don't add icon libraries.
- Real data from contracts/fixtures or real sources only. Never invent numbers, cases or quotes.
- Motion has a purpose: things arrive (`animate-rise`), wobble on a wrong answer (`animate-wobble`), the caron dangles. Svelte transitions are fine. Always respect `prefers-reduced-motion` (already global).

## Game (lake) specifics

- Phone first: 360 px wide minimum, tap targets ≥ 44 px, thumbs at the bottom. Primary actions sit in a bottom bar (`sticky bottom-0`, safe-area padding `pb-[env(safe-area-inset-bottom)]`).
- One decision per screen. Big type. Countdown always visible during a round.
- The projector (`/host`) is read from 8 m away: `text-4xl` minimum for anything important; the scenario uses `ScenarioView size="projector"`. The teacher's controls are small and quiet in a corner, not in the class's face.
- **Probes must not look like quiz questions.** They imitate the phone (iOS/Android-style banners in `font-phone`, system blur) or the game shell (reward popups, connection errors, a "support" dialog in our own game style). They overlay the current screen; they don't replace it.
- Colours carry meaning: `lure` = go/correct/primary, `blaze` = verify/attention, `alarm` = stop/wrong/time running out, `ok` = success. Team colours: `team-red/blue/green/yellow`.
- A disabled `.btn` is a flat navy slab (`ink-3`, `mute` text) in every variant and lights up when it unlocks. Never fade or desaturate lure/blaze over ink: it turns olive and brown.
- `ScenarioView` tap zones get invisible hit slop (40+ px) from `::before`/`::after`. Don't put a `filter` or `z-index` on `.zone-btn`: it would lift the slop over the neighbouring zones.
- Sound only through `$lib/game/sound` (respects the room setting and the gesture rule).
- `.eyebrow` (small spaced caps) is a game label. Portal headings don't get one.
- `Countdown` fits its own digits ("7", "45", "1:02") at any `size`. Don't restyle its number from outside.

## Portal (paper) specifics

Think of a well-made Czech government or police information page, without copying any real branding or logo.

- **Page:** white, container `max-w-7xl px-5 md:px-8`, one 12-column grid. Sections repeat one pattern: heading in
  `lg:col-span-4`, content in `lg:col-span-8`. Light grey bands (`bg-paper-2` with `border-y border-rule`) are used
  sparingly, for one or two sections per page.
- **Type:** headings are plain labels in sentence case, `font-semibold`: h1 `text-[2rem] md:text-[2.5rem]`, section h2
  `text-2xl md:text-[1.75rem]`. No italics, no eyebrows above every heading, no decorative numerals. Body
  `text-[15.5px]`–`text-[17px]`, `text-print-2`, measure `max-w-[60ch]`–`max-w-[68ch]`.
- **Components:** `.card` (white, 1px `border-rule`, small shadow) for grouped content; lists inside cards use
  `divide-y divide-rule` with `px-5 py-4` rows. Tables and `dl` for facts. Numbered steps as `1.`, `2.` in a card.
  Accent box: `.card border-l-4 border-l-signal` (or `border-l-warn` for threats).
- **Colour:** navy text, blue (`signal`) for links, buttons, pins and focus; `warn` red only for errors and threat
  boxes. `mark` is a quiet light-blue tint (selected states, the quiz segment of a timeline), never a highlighter.
- **Header:** thin navy help strip (Pomoc při podvodu, 158, 116 111; hidden on `/pomoc`, which lists the numbers
  itself), then a white bar with a bottom border: wordmark,
  nav (active item gets a 2px blue underline), one `.pbtn`. **Footer:** navy, simple columns (Kam volat, links).
- **Figures:** `AnnotatedPhone` is an explanatory figure: a small numbered blue marker after each signal in the
  message (no highlight on the text) and a numbered list of short sans labels beside or under the phone, which sits
  in a bordered screen frame. No hand-drawn marks, no leader lines across the text.
- **Don't:** highlighter marks, sticker or hard offset shadows, rotated ornaments, watermarks, the dark lake band,
  serif pull quotes.
- Sources are visible and real: the source name as a link, e.g. "Policie ČR – Pomoc v nouzi". Long source lists go
  at the bottom of the page.
- Czech typography: glue one-letter prepositions and number+unit with `nbsp()` from `$lib/ui/portal/nbsp`.
- Calls to action: `.pbtn`. Secondary: `.pbtn-outline`. Text links: `.plink`.

## Copy (Czech)

Read `COPY.md` before writing any Czech string. It lists the patterns that make text read as generated
(slogans, triads, "not X but Y", rhetorical questions, reassurance padding, repeated privacy facts) and bans them.

- Kids (game): casual "ty", short, game slang where natural, never moralizing, never blaming ("Naletěl jsi" is fine at the reveal; "Měl jsi být opatrnější" is not).
- Teachers/parents (portal): formal "vy", factual and short, like a good school or police leaflet. `/pomoc`: imperative "ty", numbers first.
- All strings live in `src/lib/i18n/cs/*.ts`, one file per area.
- Allowed facts only: 3Z = Zastav – Zavěs – Zkontroluj; 158 police, 112 emergency, 116 111 Linka bezpečí (children and students up to 26; phone nonstop, free, can be anonymous; chat only 9–13 and 15–19 h), 116 006 Bílý kruh bezpečí. Never promise money comes back ("Rychlá reakce může pomoct" is the most we say).
- Never render the word "bezpečné" in AI-check results.

## Accessibility

- WCAG AA contrast. `lure` on `ink` and `print` on `paper` are both fine; `mute` on `ink-3` is 6.7:1.
- Lake text colours (`bone`, `mute`, `lure`, `blaze`, `ok`, `pop`, `sky`, team colours) pass on `ink` and `ink-2`.
  `alarm` text only on `ink`/`ink-2` (4.1:1 on `ink-3`). On a bright fill (`lure`, `blaze`, `alarm`, `ok`, `pop`,
  `sky`) the text is `ink`; white on `alarm` is only 3.4:1.
- Paper text colours (`print`, `print-2`, `print-3`, `signal`, `warn`) pass on `paper`, `paper-2`, `paper-3` and `mark`.
  `rule` is for borders and dividers, never for text.
- Every interactive thing is a `<button>` or `<a>`, with a visible focus ring (global).
- Live regions for countdowns/toasts where useful (`aria-live="polite"`).
