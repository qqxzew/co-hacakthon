/** Portal shell + landing, /start and /pomoc. Rules: web/COPY.md (formal "vy" for adults, "ty" on /pomoc). */
export const portal = {
	nav: [
		{ href: '/jak-to-funguje', label: 'Jak hra funguje' },
		{ href: '/clanky', label: 'Články' },
		{ href: '/kontrola', label: 'Kontrola zprávy' },
		{ href: '/pro-skoly', label: 'Pro školy' },
		{ href: '/pomoc', label: 'Pomoc' }
	],
	navMore: [
		{ href: '/statistiky', label: 'Statistiky' },
		{ href: '/novinky', label: 'Novinky' }
	],
	cta: 'Začít hodinu',
	menu: 'Menu',
	close: 'Zavřít',
	skip: 'Přeskočit na obsah',
	navLabel: 'Hlavní navigace',
	helpStrip: {
		link: 'Pomoc při podvodu',
		short: 'Pomoc',
		police: 'Policie'
	},
	footer: {
		linesTitle: 'Kam volat',
		cols: [
			{
				title: 'Pro učitele',
				links: [
					{ href: '/start', label: 'Začít hodinu' },
					{ href: '/jak-to-funguje', label: 'Jak hra funguje' },
					{ href: '/pro-skoly#navod', label: 'Návod na hodinu' },
					{ href: '/pro-skoly#dopis', label: 'Dopis rodičům' }
				]
			},
			{
				title: 'Informace',
				links: [
					{ href: '/pomoc', label: 'Pomoc při podvodu' },
					{ href: '/kontrola', label: 'Kontrola zprávy' },
					{ href: '/clanky', label: 'Články' },
					{ href: '/statistiky', label: 'Statistiky' },
					{ href: '/novinky', label: 'Novinky' },
					{ href: '/pro-skoly#zpracovani', label: 'Podmínky zpracování' }
				]
			}
		],
		origin: 'Prototyp z Co-Hackathonu 2026 pro výzvu Policie ČR.'
	},
	pomoc: {
		title: 'Pomoc při podvodu · Hodina s háčkem',
		description: 'Čísla na policii a Linku bezpečí a postup, když už k podvodu došlo.',
		h1: 'Pomoc při podvodu',
		call: 'Volat',
		otherLines: 'Další linky',
		steps: { title: 'Co udělat hned' },
		threat: { title: 'Když ti někdo vyhrožuje' },
		report: { title: 'Kde podvod nahlásit', colWhat: 'Co', colWhere: 'Kam' },
		flags: { title: 'Znaky podvodu', check: 'Kontrola podezřelé zprávy' },
		parents: { title: 'Pro rodiče' },
		sources: { title: 'Zdroje', retrieved: 'navštíveno' }
	},
	start: {
		title: 'Založit hodinu · Hodina s háčkem',
		h1: 'Založit hodinu',
		lead: 'Po založení se na projektoru zobrazí kód a QR kód pro žáky.',
		grade: { label: 'Ročník', options: [7, 8, 9], suffix: '. třída' },
		minutes: {
			label: 'Délka kvízu',
			hint: 'Po uplynutí času hra kvíz ukončí sama a přejde k odhalení.',
			unit: 'min'
		},
		plan: {
			label: 'Rozvržení 45 minut',
			lobby: 'Připojení',
			video: 'Video',
			quiz: 'Kvíz',
			reveal: 'Odhalení',
			warm: 'Závěr',
			buffer: 'Rezerva'
		},
		traps: {
			label: 'Podvodné zprávy během kvízu',
			on: 'Zapnuto',
			off: 'Vypnuto',
			/** Shown only when the switch is off. */
			hintOff: 'Proběhne jen kvíz a shrnutí kol. Žáci na konci neuvidí, jak reagovali na podvodné zprávy.'
		},
		sound: { label: 'Zvuk na projektoru', on: 'Zapnuto', off: 'Vypnuto' },
		dpa: {
			label: 'Za školu souhlasím s',
			link: 'podmínkami zpracování údajů',
			newTab: 'otevře se v nové kartě',
			required: 'Potvrďte souhlas s podmínkami zpracování.'
		},
		submit: 'Založit hodinu',
		submitting: 'Zakládá se…',
		checklist: {
			title: 'Než začnete',
			items: [
				'Stránku otevřete na počítači připojeném k projektoru.',
				'Žáci potřebují telefon s internetem.',
				'Můžete hrát s žáky z vlastního telefonu. Na konci uvidíte, jestli vás hra nachytala.',
				'Žákům předem neříkejte, o čem hodina bude.'
			]
		},
		errors: {
			network: 'Server neodpovídá. Zkontrolujte připojení a zkuste to znovu.',
			invalid: 'Zkontrolujte ročník a délku kvízu.',
			unknown: 'Hodinu se nepodařilo založit. Zkuste to znovu.'
		}
	},
	home: {
		title: 'Hodina s háčkem · preventivní hodina o podvodech pro žáky 13–15 let',
		description:
			'Hodina pro 7.–9. třídu. Žáci hrají na telefonech kvíz, do kterého hra přimíchává podvodné zprávy.',
		h1: 'Preventivní hodina o podvodech v telefonu a na internetu',
		lead: [
			'Žáci na svých telefonech hrají kvíz. Mezi otázkami jim přicházejí zprávy, které napodobují skutečné podvody, například žádost o kód z SMS nebo zpráva od falešné podpory.',
			'Na konci hodiny každý uvidí, na které zprávy reagoval a podle čeho šly poznat.'
		],
		ctaSecondary: 'Jak hra funguje',
		facts: [
			{ k: 'Pro koho', v: '7.–9. třída, 13–15 let' },
			{ k: 'Potřebujete', v: 'Počítač s projektorem, žáci vlastní telefon s internetem' }
		],
		annotations: [
			{ zone: 'z3', note: 'Prý už zaplatila' },
			{ zone: 'z4', note: 'K přijetí peněz stačí číslo účtu' },
			{ zone: 'z5', note: 'wearly-platby.cz není Wearly' },
			{ zone: 'z6', note: 'Odkaz platí jen 15 minut' }
		],
		phoneCaption: 'Ukázka z kola Najdi háček. Žák označí místa, která mu nesedí.',
		timeline: {
			title: 'Průběh hodiny',
			lead: 'Kvíz může trvat 10 až 25 minut, nastavíte to při založení hodiny. Časy v rozpisu platí pro 20 minut.',
			phases: [
				{
					from: 0,
					to: 3,
					name: 'Připojení',
					text: 'Žáci naskenují QR kód z projektoru. Přezdívku dostanou od hry, avatara si vyberou.'
				},
				{ from: 3, to: 5, name: 'Video', text: 'Úvodní video na 60–90 sekund. Slovo podvod v něm nezazní.' },
				{
					from: 5,
					to: 25,
					name: 'Kvíz',
					text: 'Kola na čas a průběžné pořadí. Mezi koly a v truhlách chodí podvodné zprávy.'
				},
				{
					from: 25,
					to: 33,
					name: 'Odhalení',
					text: 'Projektor ukáže výsledky třídy, telefon výsledky každého žáka. Body ztracené kvůli podvodným zprávám se vrátí.'
				},
				{
					from: 33,
					to: 38,
					name: 'Závěr',
					text: 'Pravidlo Zastav – Zavěs – Zkontroluj, čísla 158 a 116 111.'
				},
				{
					from: 38,
					to: 45,
					name: 'Rezerva',
					text: 'Otázky a diskuse. Můžete otevřít souhrnnou zprávu za třídu.'
				}
			]
		},
		probes: {
			title: 'Podvodné zprávy ve hře',
			lead: 'Hra je schovává do truhel, bonusů, dárků a hlášení o výpadku.',
			colTrick: 'Trik',
			colExample: 'Příklad ze hry',
			items: [
				{ trick: 'Odměna', what: 'Truhla „Swap s TOP 1“ chce potvrdit kód z SMS.' },
				{ trick: 'Spěch', what: '„BOOST ×3 na 5 sekund“ na cizí adrese.' },
				{ trick: 'Autorita', what: 'Po výpadku napíše „podpora“, že žák přišel o body.' },
				{
					trick: 'Strach ze ztráty',
					what: 'Hláška „Tvůj účet bude vyřazen ze hry, ověř se“ a klávesnice na kód.'
				},
				{ trick: 'Kamarád', what: 'Dárek od spolužáka, který má v přezdívce jiné písmeno.' },
				{ trick: 'Dav', what: 'Bonus s odpočtem: „1 284 hráčů z jiných škol už bonus vybralo.“' },
				{ trick: 'Zvědavost', what: 'Dlaždice „Nahrát vlastní fotku“ hned po připojení.' }
			],
			engine: 'Podle odpovědí každého žáka hra volí, jaký typ zprávy mu pošle příště.',
			engineLink: 'Jak hra zprávy vybírá'
		},
		verify: {
			title: 'Ověřování ve hře',
			points: [
				{
					k: 'Ověřit odesílatele',
					text: 'Tlačítko Ověřit stojí 3 sekundy a ukáže skutečného odesílatele. Ověření přinese víc bodů než bonus za rychlost.'
				},
				{
					k: 'Zeptat se spolužáka',
					text: 'Když po žákovi něco chce „spolužák“, hra se zeptá skutečného spolužáka, jestli zprávu poslal. Když odpoví „ne“, dostanou body oba.'
				}
			],
			chat: { q: 'Posílal jsi to?', a: 'Ne, to nejsem já.' }
		},
		data: {
			title: 'Co hra zpracovává',
			paragraphs: [
				'Žáci do hry nepíšou jméno ani jiné osobní údaje, přezdívku jim přidělí hra. Odpovědi drží server jen v paměti a po hodině je smaže. Hra nepoužívá cookies.',
				'Učitel dostane souhrn za celou třídu bez jmen. Čísla v něm jsou jen při 10 a více hráčích.'
			],
			link: 'Podmínky zpracování'
		},
		faq: {
			title: 'Časté otázky',
			tabsLabel: 'Pro koho',
			teacher: 'Učitelé',
			parent: 'Rodiče',
			student: 'Žáci'
		},
		before: {
			title: 'Před hodinou',
			links: [
				{ href: '/pro-skoly#dopis', label: 'Dopis rodičům k vytištění' },
				{ href: '/pro-skoly#navod', label: 'Návod na hodinu pro učitele' }
			]
		}
	}
};
