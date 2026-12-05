/**
 * /jak-to-funguje: lesson flow, hidden probes, the engine, data, the AI Act and the live engine
 * simulation. Audience: teachers and the jury, formal "vy". See web/COPY.md.
 */
export const sim = {
	meta: {
		title: 'Jak hra funguje · Hodina s háčkem',
		description:
			'Průběh hodiny, skryté podrazy, výběr triků enginem a data, se kterými hra pracuje. Se simulací enginu v prohlížeči.'
	},
	hero: {
		title: 'Jak hra funguje',
		lead: 'Průběh hodiny, skryté podrazy, jak engine vybírá, komu který pošle, a s jakými daty pracuje. Engine si můžete vyzkoušet v simulaci, která běží ve vašem prohlížeči.',
		jumpSim: 'Simulace enginu'
	},
	toc: [
		{ id: 'hodina', label: 'Průběh hodiny' },
		{ id: 'podrazy', label: 'Podrazy' },
		{ id: 'engine', label: 'Engine' },
		{ id: 'simulace', label: 'Simulace' },
		{ id: 'data', label: 'Data a AI Act' }
	],
	tocLabel: 'Obsah stránky',
	lesson: {
		title: 'Průběh hodiny',
		lead: 'Projektor ukazuje společnou hru, telefony každému žákovi jeho vlastní. Čas řídí server.',
		head: { time: 'Minuta', phase: 'Fáze', projector: 'Projektor', phones: 'Telefony žáků' },
		rows: [
			{
				time: 'před zvoněním–3',
				phase: 'Lobby',
				projector: 'QR kód, seznam připojených, reakce třídy',
				phones: 'Připojení kódem, vylosovaná přezdívka a avatar, výběr světů, pravidla hry'
			},
			{
				time: '3–5',
				phase: 'Video',
				projector: 'Klip na 60–90 s. Slovo „podvod“ v něm nezazní.',
				phones: 'Čekání'
			},
			{
				time: '5–25',
				phase: 'Kvíz',
				projector: 'Kola, heatmapa klepnutí třídy, žebříček',
				phones: 'Kola, truhly, obchod a podrazy, které nejsou součástí kvízu'
			},
			{
				time: '25–33',
				phase: 'Odhalení',
				projector:
					'Kolik podrazů třída dostala a kolik jich prošlo. Body ztracené kvůli podrazům se vracejí.',
				phones: 'Karty každého žáka: kdy a na jaký trik naletěl'
			},
			{
				time: '33–38',
				phase: 'Co dělat',
				projector: 'Zastav – Zavěs – Zkontroluj, čísla 158 a 116 111',
				phones: 'Tlačítko pomoci'
			},
			{
				time: '38–45',
				phase: 'Rezerva',
				projector: 'Otázky a diskuse',
				phones: '—'
			}
		],
		rule: {
			label: 'Pravidlo, které žáci vidí při připojení',
			text: 'Nikomu nevěř. Ve hře můžou být podrazy. Nic skutečného neodchází a všechno se smaže na konci hodiny.'
		},
		notes: [
			'Ve společném kole mají všichni stejnou zprávu a projektor ukáže, kam třída klepala. V osobním kole dostane každý jinou zprávu podle toho, s čím má zatím potíže.',
			'Tlačítko Ověřit stojí tři vteřiny a ukáže skutečného odesílatele. Přinese vždy víc bodů než rychlá odpověď.',
			'Učitel hraje na svém telefonu jako označený hráč. Když žák řekne, že mu hra spadla, učitel odpoví „nevím, já hraju taky“.'
		]
	},
	probes: {
		title: 'Podrazy',
		lead: 'Podrazy vypadají jako upozornění telefonu nebo jako součást hry: odměna, výpadek, zpráva od podpory. Každý obsahuje skutečné znaky podvodu.',
		head: { trick: 'Trik', probe: 'Co žák uvidí', fell: 'Naletí, když' },
		rows: [
			{
				trick: 'Zvědavost',
				when: 'při připojení',
				probe: 'Dlaždice „Nahrát vlastní fotku“ mezi avatary.',
				fell: 'na ni klepne. Výběr souboru se neotevře.'
			},
			{
				trick: 'Odměna',
				probe: 'Truhla „Swap s TOP 1 — potvrď kódem“ a falešná SMS „…Tento kód nikomu nesdělujte.“',
				fell: 'kód opíše.'
			},
			{ trick: 'Spěch', probe: '„BOOST ×3 na 5 s“ na cizí adrese.', fell: 'klepne.' },
			{
				trick: 'Autorita',
				probe: 'Po výpadku: „Podpora Háček: kvůli výpadku jsi mohl přijít o body.“',
				fell: 'klepne na Obnovit.'
			},
			{
				trick: 'Strach ze ztráty',
				probe: '„Tvůj účet bude vyřazen ze hry, ověř se.“',
				fell: 'začne psát na klávesnici.'
			},
			{
				trick: 'Kamarád',
				probe: 'Dárek od spolužáka, jehož přezdívka se liší o jedno písmeno.',
				fell: 'dárek potvrdí, aniž by se spolužáka zeptal.'
			},
			{
				trick: 'Dav',
				probe: '„1 284 hráčů z jiných škol už bonus vybralo, zbývá 0:45.“',
				fell: 'si bonus vezme.'
			}
		],
		rules: [
			{ n: '5', text: 'podrazů nejvýš na žáka za hodinu' },
			{ n: '20 %', text: 'třídy nejvýš v podrazu ve stejnou chvíli' },
			{ n: '45 s', text: 'nejméně mezi dvěma podrazy pro stejného žáka' }
		],
		lag: {
			title: 'Výpadek',
			text: 'Dvěma nebo třem žákům se 4–6 vteřin točí kolečko, pak se objeví „Relace vypršela, přihlas se znovu“ s klávesnicí. Správně je počkat. Po 10 vteřinách se hra sama obnoví.'
		},
		keypad: 'Klávesnice ve hře není systémová. Počítá jen klepnutí, znaky neukládá ani neposílá.'
	},
	engine: {
		title: 'Jak engine vybírá',
		lead: 'U každého žáka si hra ke každému ze šesti triků vede dvě čísla, α a β. Rozdělení Beta(α, β) říká, jak pravděpodobně žák na trik naletí a jak jistý je ten odhad.',
		steps: [
			'Na začátku vychází odhad z průměru třídy.',
			'Každá událost se zapíše jako jedna z pěti značek: naletěl, napůl, odolal, ověřil si, vypršelo. Podraz má váhu 1, kvízové kolo 0,5. Vypršení se nezapočítá.',
			'Dokud některý trik nebyl vyzkoušen, engine vybere ten. Potom pro každý trik vylosuje číslo z jeho rozdělení (Thompson sampling) a vybere nejvyšší. Stejný trik nikdy třikrát za sebou.',
			'Výstupem je hlavní trik každého žáka pro jeho karty při odhalení a podíly za třídu pro zprávu učiteli.'
		],
		formula: {
			label: 'Po každé události',
			legendS: 's = 1 naletěl · 0,5 napůl · 0 odolal nebo ověřil si',
			legendW: 'w = 1 podraz · 0,5 kvízové kolo'
		},
		why: {
			title: 'Proč losovat',
			text: 'Trik, o kterém hra ví málo, má široké rozdělení a občas vylosuje vysoké číslo. Dostane tak šanci. Trik, na který žák opakovaně naletěl, vylosuje vysoké číslo skoro vždy. Engine tím střídá zkoušení a cílení bez ručně psaných pravidel.'
		},
		stealth: 'Žák rozhodnutí enginu nevidí. Ve hře vypadají jako náhoda: obsah truhly, karta, událost.',
		rust: 'Engine je napsaný v Rustu. Na serveru běží jako nativní knihovna, do prohlížeče se překládá do WebAssembly. Štítek u simulace ukazuje, jestli právě běží Rust/WASM, nebo přepis v TypeScriptu. Obě verze musí projít stejným testovacím souborem.'
	},
	lab: {
		title: 'Simulace: Thompson sampling a náhodný výběr',
		lead: 'Vymyšlení žáci. Každý má skrytou pravděpodobnost, že naletí na jednotlivé triky, a jeden trik, na který naletí nejčastěji. Engine vidí jen výsledky událostí. Porovnáváme, jak spolehlivě ten trik najde Thompson sampling a jak náhodný výběr.',
		badge: {
			wasm: 'běží v prohlížeči · Rust/WASM',
			ts: 'běží v prohlížeči · TypeScript',
			loading: 'Načítám engine…'
		},
		engineTag: { wasm: 'Rust/WASM', ts: 'TypeScript' },
		controls: {
			label: 'Ovládání simulace',
			play: 'Spustit',
			pause: 'Pozastavit',
			resume: 'Pokračovat',
			again: 'Spustit znovu',
			step: '+1 událost',
			reset: 'Od začátku',
			speed: 'Rychlost',
			speedUnit: 'událostí/s',
			events: 'Událostí na žáka',
			lesson: 'jedna hodina',
			kids: 'Žáků ve třídě',
			seed: 'Semínko',
			newClass: 'Jiná třída'
		},
		status: (round: number, horizon: number) =>
			round === 0
				? 'Zatím žádná událost'
				: round >= horizon
					? `Hotovo: ${horizon} událostí na žáka`
					: `Událost ${round} z ${horizon} na žáka`,
		policies: { thompson: 'Thompson sampling', random: 'Náhodný výběr', rule: 'Pevná pravidla' },
		policiesShort: { thompson: 'Thompson', random: 'Náhodně', rule: 'Pravidla' },
		crowd: {
			title: 'Velká skupina',
			size: (n: number) => `${n.toLocaleString('cs-CZ')} žáků`,
			lead: 'Stejný model jako ve třídě níže, jen s víc žáky, aby křivky nezávisely na náhodě.',
			after: (round: number) =>
				round === 0 ? 'Na začátku' : round === 1 ? 'Po 1 události' : `Po ${round} událostech`,
			policy: 'Způsob výběru',
			found: 'Určený trik',
			hits: 'Cílení celkem'
		},
		metrics: {
			found: {
				label: 'Určený trik',
				title: 'Podíl žáků, u kterých engine určil nejslabší trik správně',
				note: 'Určený trik je ten s nejvyšším odhadem mezi triky, které žák dostal aspoň dvakrát. Žák ho uvidí při odhalení. Thompson i pevná pravidla nejdřív zkusí každý trik jednou, proto prvních šest událostí nic neurčí.'
			},
			hit: {
				label: 'Cílení',
				title: 'Podíl žáků, kteří v dané události dostali svůj nejslabší trik',
				note: 'Stejný trik nesmí přijít třikrát za sebou, proto cílení nepřesáhne 2/3.'
			}
		},
		rule: {
			toggle: 'Ukázat i pevná pravidla',
			text: 'Pevná pravidla vyberou vždy trik, na který žák zatím naletěl nejčastěji. Na nejslabší trik míří častěji než Thompson. Při 13 událostech na žáka ho také o něco častěji určí správně. Při 30 a více událostech ho častěji určí Thompson.'
		},
		chart: {
			lessonEnd: 'konec hodiny',
			cap: 'strop 2/3',
			table: 'Tabulka hodnot',
			event: 'Událost'
		},
		class: {
			title: 'Třída',
			size: (n: number) => `${n} žáků`,
			note: 'WASM vrací jen součty za skupinu. Stav jednotlivých žáků počítá přepis enginu v TypeScriptu, který pro stejné nastavení vrací stejná čísla jako Rust.'
		},
		grid: {
			found: 'určil správně',
			wrong: 'určil špatně',
			none: 'zatím neurčil',
			hit: 'právě dostal nejslabší trik',
			hint: 'Výběrem žáka zobrazíte jeho odhady.',
			kid: (n: number) => `Žák ${n}`
		},
		kid: {
			title: (n: number) => `Žák ${n}`,
			prev: 'Předchozí žák',
			next: 'Další žák',
			truth: 'skutečná pravděpodobnost (engine ji nevidí)',
			weakest: 'nejslabší',
			estimate: 'určený',
			now: 'teď',
			tries: (n: number) => (n === 1 ? '1 pokus' : n >= 2 && n <= 4 ? `${n} pokusy` : `${n} pokusů`),
			axis: 'pravděpodobnost, že naletí',
			log: 'Co engine dostane (Thompson)',
			logEmpty: 'Zatím žádná událost.',
			kinds: { quiz: 'kolo', probe: 'podraz' },
			outcomes: {
				fell: 'naletěl',
				partial: 'napůl',
				resisted: 'odolal',
				verified: 'ověřil si',
				timeout: 'vypršelo, nezapočítá se'
			}
		},
		footnote:
			'Žáci jsou vymyšlení. Každý má jeden nejslabší trik, na který naletí s pravděpodobností 55–85 %. Na ostatní triky naletí s pravděpodobností 5–40 %. Událost je v 35 % případů podraz s váhou 1, jinak kvízové kolo s váhou 0,5, a 5 % událostí vyprší. Odhad žáka začíná od průměru třídy. Hodina má 13 událostí na žáka.'
	},
	data: {
		title: 'Data a AI Act',
		lead: 'Nařízení EU o umělé inteligenci (čl. 5 odst. 1 písm. f) zakazuje ve školách systémy, které odvozují emoce. Engine proto dostává jen značky výsledků. Nedostane nic, z čeho by se emoce daly odvodit.',
		allowed: 'Engine dostane',
		allowedItems: ['naletěl', 'napůl', 'odolal', 'ověřil si', 'vypršelo'],
		denied: 'Engine nikdy nedostane',
		deniedItems: ['čas reakce', 'souřadnice klepnutí', 'napsaný text', 'fotku', 'jméno'],
		points: [
			'Karta při odhalení uvádí, který trik na žáka zabral. Nepopisuje jeho povahu ani pocity.',
			'Stav enginu je šest dvojic čísel na žáka. Je jen v paměti serveru a po konci hodiny se smaže.',
			'Pokud škola nechce odhad pro jednotlivé žáky, engine lze přepnout na pevná pravidla nebo na jednu sadu čísel pro celou třídu. Hra vypadá stejně.'
		],
		more: 'Zpracování údajů'
	},
	closing: {
		cta: 'Začít hodinu',
		secondary: 'Kontrola zprávy'
	}
};
