# Copy rules (Czech UI)

Every Czech string must read like a person wrote it for this product: a teacher writing to colleagues, a police officer writing a leaflet, or a game designer labelling a button. Readers notice generated text fast. The usual giveaways are listed below. Avoid all of them.

Why model text sounds generic: models pick the most probable phrasing. The specific, odd, true detail drops out. Common, positive filler comes in, the claims get louder, and the content gets vaguer. The fix is always the same: say the concrete thing once and stop.

## The rules

1. **Say a fact once, in one place.** The privacy facts ("nic se neukládá", "žádné cookies", "bez účtů") live on `/pro-skoly#zpracovani` and in one short block on the landing page. Don't repeat them in badges, footers, hints and checkboxes on every page.
2. **No slogans or punchlines.** Not "Hodina, ve které se dá naletět nanečisto", not "Ověřit se vyplatí. Ve hře i venku.", not "Pětačtyřicet minut, které se nedají prospat". Headings are plain labels: "Průběh hodiny", "Kam volat", "Data", "Pro rodiče".
3. **No rule of three by default.** Not "Bez účtů, bez instalace, bez starostí", not three parallel bullets of equal length. List what's actually there: two items, four items, one sentence.
4. **No "not X but Y" contrasts** ("Není to přednáška, ale zážitek", "nejde o X, jde o Y") and no correcting a misconception nobody had.
5. **No colon reveals or rhetorical questions** in headings or leads: not "Výsledek? …", not "Stalo se to?", not "Proč teď?".
6. **No dashes as dramatic pauses.** Use a comma, a full stop or a new sentence. Exception: names such as "Zastav – Zavěs – Zkontroluj" and number ranges "13–15".
7. **No reassurance padding.** Not "Nejsi v tom sám", "Nebojte se", "Bezpečně", "Je to úplně v pořádku", "Naletět může každý" (once, in the right place, is fine). Calm comes from concrete steps, not from soothing words.
8. **No marketing verbs or adjectives:** objevte, zjistěte, posuňte, odemkněte, unikátní, jedinečný, zábavný, interaktivní, moderní, komplexní, klíčový, zásadní, efektivní, „v dnešní digitální době“, „hraje důležitou roli“, „nedílná součást“.
9. **Don't explain the obvious.** No "Klepni na tlačítko níže a…", no "Na této stránce najdete…", no hint under every control. Labels should be enough.
10. **Concrete beats general.** "Kód z SMS", "odkaz na wearly-platby.cz", "Linka bezpečí 116 111, do 26 let". Never "různé triky", "moderní hrozby", "online svět".
11. **Vague sources are banned.** No "odborníci uvádějí" or "studie ukazují". Name the source (Policie ČR, 2025) or drop the claim. Numbers only with a source.
12. **Formatting:** sentence case, no emoji in headings or bullets, bold only for the one thing that matters, no "Label: text" bullets repeated in every item.

## Voice per audience

- **Kids (game, `/play`):** game UI language. Short labels and verbs: "Ověřit", "Zeptat se", "Hotovo", "+120". Casual "ty". No lessons and no moralising during the game. At the reveal: direct and specific ("Napsal jsi kód 4 s po postupu na 2. místo"), never blaming.
- **Projector (`/host`):** big, few words, readable at 8 m. Teacher controls are terse ("Pauza", "Přeskočit kolo").
- **Teachers and parents (portal):** formal "vy", factual and short, like a good school or police leaflet. One idea per paragraph. No storytelling.
- **Help (`/pomoc`):** imperative, numbered steps, numbers first. No intro paragraph before the phone numbers.

## Quick check before you commit copy

- Could this sentence appear on any other product's site? If yes, rewrite it with a specific detail or delete it.
- Did I already say this somewhere on the page or in the app? If yes, delete it.
- Is this a heading that tries to be clever? Make it a plain label.
- Are there three parallel items because three felt complete? Cut to what's true.
