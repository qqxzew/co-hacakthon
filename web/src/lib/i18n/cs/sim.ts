/**
 * /jak-to-funguje: lesson flow, hidden probes, the engine, data, the AI Act and the live engine
 * simulation. Audience: teachers and the jury, formal "vy". See web/COPY.md.
 */
export const sim = {
	meta: {
		title: 'Jak hra funguje · Hodina s háčkem',
		description:
			'Průběh hodiny, podrazy ve hře, jak engine vybírá triky pro jednotlivé žáky a s jakými daty pracuje.'
	},
	hero: {
		title: 'Jak hra funguje',
		lead: 'Žáci hrají na telefonech kvíz. Hra jim mezitím posílá podrazy se znaky podvodu a engine každému vybírá hlavně triky, na které zatím naletěl.'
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
		lead: 'Na projektoru běží společná hra, na telefonu má každý žák vlastní. Délku kol hlídá server.',
		head: { time: 'Minuta', phase: 'Fáze', projector: 'Projektor', phones: 'Telefony žáků' },
		minute: (time: string) => `${time}. min`,
		rows: [
			{
				time: 'do 3',
				phase: 'Lobby',
				projector: 'QR kód, seznam připojených, reakce třídy',
				phones: 'Připojení kódem už před zvoněním, vylosovaná přezdívka a avatar, výběr světů, pravidlo hry'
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
					'Kolik podrazů třída dostala a na kolik z nich naletěla. Body ztracené kvůli podrazům se vracejí.',
				phones: 'Karty s tím, kdy a na jaký trik žák naletěl'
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
				projector: 'Otázky třídy. Učitel má k dispozici zprávu z hodiny.',
				phones: ''
			}
		],
		notes: [
			'Při připojení žáci vidí pravidlo „Nikomu nevěř. Ve hře můžou být podrazy.“',
			'Ve společném kole mají všichni stejnou zprávu a projektor ukáže, kam třída klepala. V osobním kole dostane každý jinou zprávu podle toho, s čím má zatím potíže.',
			'Tlačítko Ověřit stojí 3 sekundy a ukáže skutečného odesílatele. Přinese vždy víc bodů než rychlá odpověď.',
			'Učitel hraje na svém telefonu s ostatními a dostává podrazy jako žáci. Když žák řekne, že mu hra spadla, učitel odpoví „nevím, já hraju taky“.'
		]
	},
	probes: {
		title: 'Podrazy',
		lead: 'Podraz má podobu upozornění telefonu nebo události ve hře, třeba truhly nebo zprávy od podpory. Každý obsahuje skutečné znaky podvodu.',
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
				probe:
					'Truhla „SWAP s TOP 1“ chce potvrdit kód, který právě přišel ve falešné SMS s větou „Tento kód nikomu nesdělujte.“',
				fell: 'kód opíše.'
			},
			{ trick: 'Spěch', probe: 'Tlačítko „BOOST ×3 na 5 s“ vede na cizí doménu.', fell: 'klepne.' },
			{
				trick: 'Autorita',
				probe: 'Po výpadku napíše „Podpora Háček“, že žák mohl přijít o body.',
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
		limits: {
			title: 'Limity',
			rows: [
				{ k: 'Podrazů na žáka', v: 'nejvýš 5 za hodinu' },
				{ k: 'Žáků v podrazu najednou', v: 'nejvýš 20 % třídy' },
				{ k: 'Odstup podrazů u žáka', v: 'nejméně 45 s' }
			]
		},
		lag: {
			title: 'Výpadek',
			text: 'Dvěma nebo třem žákům se 4–6 sekund točí kolečko, pak se objeví „Relace vypršela, přihlas se znovu“ s klávesnicí. Správně je počkat. Po 10 sekundách se hra sama obnoví.'
		}
	},
	engine: {
		title: 'Jak engine vybírá',
		lead: 'U každého žáka si engine ke každému triku kromě zvědavosti vede dvě čísla, α a β. Rozdělení Beta(α, β) říká, jak pravděpodobně žák na trik naletí a jak jistý je ten odhad.',
		steps: [
			'Na začátku vychází odhad z průměru třídy.',
			'Každá událost skončí jednou z pěti značek výsledku a čísla se upraví podle vzorce níže. Vypršení se nezapočítá.',
			'Dokud některý trik nebyl vyzkoušen, engine vybere ten. Potom ve hře běží pravidlo: vybere trik, na který žák zatím naletěl nejčastěji. Stejný trik nepošle třikrát za sebou.',
			'Výstupem je hlavní trik každého žáka pro jeho karty při odhalení a podíly za třídu pro zprávu učiteli.'
		],
		formula: {
			label: 'Vzorec po každé události',
			legendS: 's = 1 naletěl · 0,5 napůl · 0 odolal nebo ověřil si',
			legendW: 'w = 1 podraz · 0,5 kvízové kolo'
		},
		why: {
			title: 'Proč pravidlo místo losování',
			text: 'Ve hře běží pravidlo: nejdřív vyzkouší každý trik, pak míří na ten nejslabší. Ve 13 kolech (délka jedné hodiny) porazí Thompsonův sampling — průzkum se na tak krátkém úseku nestihne vyplatit a deterministické pravidlo je navíc snáz vysvětlitelné podle AI Actu. Od 30 událostí výš už Thompson pravidlo předčí.'
		},
		stealth: 'Žák rozhodnutí enginu nevidí. Ve hře vypadají jako náhoda, třeba jako obsah truhly.',
		rust: 'Engine je napsaný v Rustu. Na serveru běží jako nativní knihovna, pro prohlížeč se překládá do WebAssembly. Štítek u simulace ukazuje, jestli právě běží Rust/WASM, nebo přepis v TypeScriptu. Obě verze musí projít stejným testovacím souborem.'
	},
	lab: {
		title: 'Simulace enginu',
		lead: 'Simulace pracuje s vymyšlenými žáky, z nichž každý má jeden nejslabší trik. Grafy porovnávají výchozí pravidlo ze hry, Thompson sampling a náhodný výběr.',
		badge: {
			wasm: 'běží v prohlížeči · Rust/WASM',
			ts: 'běží v prohlížeči · TypeScript',
			loading: 'Načítám engine…'
		},
		loadError: 'Simulaci se nepodařilo načíst. Zkuste obnovit stránku.',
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
			preset13: '13 (hodina)',
			preset30: '30 (delší běh)',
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
		policies: { rule: 'Pravidlo (ve hře)', thompson: 'Thompson sampling', random: 'Náhodný výběr' },
		policiesShort: { rule: 'Pravidlo', thompson: 'Thompson', random: 'Náhodně' },
		crowd: {
			title: 'Velká skupina',
			size: (n: number) => `${n.toLocaleString('cs-CZ')} žáků`,
			lead: 'Stejný model jako u třídy níže, jen s více žáky, takže křivky skoro nekolísají.',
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
			text: 'Ve hře běží pravidlo: nejdřív vyzkouší každý trik, pak míří na ten nejslabší. Ve 13 kolech porazí Thompsonův sampling — přepnutím na 30 událostí uvidíte, kdy ho Thompson předčí.'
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
			found: 'trik určen správně',
			wrong: 'určen špatně',
			none: 'zatím neurčen',
			count: 'správně',
			hit: 'právě přišel nejslabší trik',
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
			log: 'Co engine dostane (pravidlo)',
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
			'Na nejslabší trik naletí vymyšlený žák s pravděpodobností 55–85\u00a0%, na ostatní triky s pravděpodobností 5–40\u00a0%. Událost je v 35\u00a0% případů podraz, jinak kvízové kolo, a 5\u00a0% událostí vyprší. Hodina má 13 událostí na žáka.'
	},
	data: {
		title: 'Data a AI Act',
		lead: 'Nařízení EU o umělé inteligenci (2024/1689, čl.\u00a05 odst.\u00a01 písm.\u00a0f) zakazuje ve školách systémy, které odvozují emoce. Engine proto dostává jen značku výsledku každé události.',
		rows: [
			{ k: 'Engine dostane', v: 'naletěl, napůl, odolal, ověřil si, vypršelo' },
			{ k: 'Engine nedostane', v: 'čas reakce, souřadnice klepnutí, napsaný text, fotky, jména' }
		],
		points: [
			'Karta při odhalení uvádí, který trik na žáka zabral. Nepopisuje jeho povahu ani pocity.',
			'Engine lze v nastavení serveru přepnout z výchozího pravidla na Thompson sampling, nebo na jednu sadu čísel pro celou třídu. S jednou sadou pro třídu hra žádný odhad pro jednotlivé žáky nevede. Hra vypadá stejně.'
		],
		more: 'Podmínky zpracování'
	},
	closing: {
		cta: 'Začít hodinu',
		secondary: 'Kontrola zprávy'
	}
};
