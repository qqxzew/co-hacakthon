# Scam patterns (for content writing and RAG)

Real Czech/teen scams, verified Dec 2026. Use these as the base for `content/scenarios` and articles.
In game content, replace every real brand with its fake brand from `content/brands.json`. Quotes are real wording; keep the style, not the brand.

## Model
- **Trigger** (why it works): urgency · reward · authority · lossFear · friend · crowd (+ flattery, curiosity as flavor).
- **Ask** (what the victim does): give a code · log in via link/QR · pay upfront · give card details (incl. a parent's) · move off-platform (WhatsApp/Discord/Telegram) · download a file / lend a bank account.
- **Shell** (world): gaming · marketplace · social · family · easyMoney · sms.

The behavior is the same everywhere; only the shell changes.

## Patterns by world
| world | scenario | trigger | ask | source |
|---|---|---|---|---|
| gaming | "friend" invites you to a CS/Dota tournament, log in via Steam (Czech campaign 2025, perfect Czech + gamer slang) | friend, urgency | login | Lupa.cz 11/2025 |
| gaming | "I accidentally reported you, message the admin on Discord" | lossFear, authority | code | Malwarebytes |
| gaming | cheap skins/currency/accounts; fake admin / game master | reward, authority | login, money | Policie ČR "hraní her" |
| gaming | free Robux / V-Bucks / Nitro, QR code "only 10 minutes" | reward, urgency | login, QR scan | Roblox, NÚKIB, Discord |
| gaming | "can you test my game?" | friend | run a file | Kaspersky |
| marketplace | buyer: "Hotovo, zaplatila jsem… kurýr si to vyzvedne", link styled as courier | reward, authority | card + SMS code | most common scam type reported to Policie ČR |
| marketplace | tickets: discount because "other buyers", pay upfront (two 14-year-old girls lost 2,600 CZK) | urgency, crowd | pay | Novinky 5/2024 |
| social | "Ahoj mami, mám nové číslo. Můžeš hlasovat pro mou dceru v soutěži?" → account takeover → friends asked for money | friend | number + code | Deník 2026; ESET: 13 % of phishing Q1 2026 |
| social | "Přišlo mi varování WhatsApp, že se někdo snažil dostat do mého účtu přes tvé číslo" | friend, lossFear | code | Echo24 / Policie ČR 2025 |
| social | "sell me your nick", "love your style! DM to collab", pay the shipping | flattery, reward | login, pay | EnergoZrouti, VICE |
| family | "Ahoj mami, mám nové číslo… napiš mi na WhatsApp"; "Tati, pošli mi peníze" | friend, urgency | transfer | Policie ČR Kladno 2025 |
| family | "skins for a photo of mom's card" | reward | card photo | foreign case; Policie ČR warns kids use parents' cards |
| easyMoney | paid likes → small first payout → "invest your own" → withdrawal "code expired, pay" | reward, crowd | money | Novinky 2024 |
| easyMoney | side job "receive a payment and forward it" = money mule (1–5 years in prison) | reward | bank account | Policie ČR "Nebuď bílým koněm" |
| sms | "Česká pošta: Váš balíček nemohl být doručen, protože náš systém zjistil neúplné informace o adrese." | urgency, authority | card | iPrima 2025 |
| sms | "Na Vaše jméno bylo podáno trestní oznámení, pro více informací zkontrolujte datovou schránku." | lossFear, authority | link | ČT24 2025 |

## Red flags (use in breakdowns and the AI check)
Urgency/countdown · asks for a code ("nikomu nesdělujte" codes) · link to a domain that isn't the app · moves you off-platform · too good to be true · new number / lookalike name · authority demanding immediate action ("Musíte jednat hned", "Účet může být zmrazen", "Nikomu nevolejte") · pay first, goods later.

## Correct reactions (use in the warm phase, articles and the AI check)
- **Zastav – Zavěs – Zkontroluj.** Verify through another channel: call the known number, open the app yourself, ask the friend in person.
- **A code from SMS is never shared.** Banks/police never move money by phone; never "bezpečný účet".
- **"Ahoj mami":** call the old number, ask something only the real person knows.
- **Already happened:** stop, pay nothing more → tell an adult → call the bank right away → delete nothing (screenshots, numbers, links) → change passwords, turn on 2FA → report to 158 / any police station.
- **Don't:** promise the money will come back (police only say fast action "může pomoci"). Don't moralize or scare.

## Help contacts
158 Policie ČR · 112 emergency · 116 111 Linka bezpečí ("děti a studenti do 26 let"; phone nonstop, free, anonymous; chat only daily 9–13 and 15–19 h, NOT nonstop) · 116 006 Bílý kruh bezpečí (victims) · SMS 7726 (free, all operators: forward a spam SMS; reporting scam calls as "Podvod (číslo volajícího, čas volání)" works only with some operators). 3Z = ZASTAV – ZAVĚS – ZKONTROLUJ (Policie ČR); NÚKIB uses "Zastavit. Zkontrolovat. Ověřit." — never mix them.

## Numbers (for /statistiky and the reveal; always show the source)
- 21,137 cybercrimes in CZ in 2025, +14.3 %, 12.4 % of all crime — https://policie.gov.cz/clanek/vyvoj-registrovane-kriminality-v-roce-2025.aspx
- Bank customers lost CZK 2.13 bn in 2025 (+53 %) — https://www.ceskenoviny.cz/zpravy/2784382
- Q1–Q3 2026: > 75,000 attacks, > CZK 2.2 bn — https://seznamzpravy.cz/clanek/ekonomika-finance-skody-rostou-kybersmejdi-uz-letos-lidem-z-uctu-ukradli-pres-dve-miliardy-320072
- Teens 12–17 are the weakest group in the ČBA Kybertest — https://ct24.ceskatelevize.cz/clanek/domaci/kyberutoky-na-klienty-bank-loni-vzrostly-o-ctvrtinu-357557
- ~40 % of high-schoolers have met fake prizes/contests; only 26 % of parents have talked about scams with their child — https://www.e15.cz/finexpert/banky-a-ucty/deti-utraceji-na-internetu-bez-dohledu-rodice-podcenuji-rizika-podvodu-ukazal-pruzkum-1437601
- Nobody measures how many Czech 13–15-year-olds fall for scams (no data in E-Bezpečí, Linka bezpečí or EU Kids Online). Our class reports would be the first signal.
