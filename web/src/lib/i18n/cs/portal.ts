/** Portal shell + landing (teachers, parents, jury). Calm "vy", concrete, no marketing filler. */
export const portal = {
	nav: [
		{ href: '/jak-to-funguje', label: 'Jak to funguje' },
		{ href: '/clanky', label: 'Články' },
		{ href: '/kontrola', label: 'Zkontrolovat zprávu' },
		{ href: '/pomoc', label: 'Pomoc' }
	],
	navMore: [
		{ href: '/statistiky', label: 'Čísla' },
		{ href: '/novinky', label: 'Novinky' },
		{ href: '/pro-skoly', label: 'Pro školy a rodiče' }
	],
	cta: 'Začít hodinu',
	menu: 'Menu',
	close: 'Zavřít',
	skip: 'Přeskočit na obsah',
	helpStrip: {
		lead: 'Stalo se něco právě teď?',
		link: 'Co dělat'
	},
	footer: {
		claim: 'Hodina, ve které se dá naletět nanečisto.',
		cols: [
			{
				title: 'Pro učitele',
				links: [
					{ href: '/start', label: 'Začít hodinu' },
					{ href: '/jak-to-funguje', label: 'Jak hra funguje' },
					{ href: '/pro-skoly', label: 'Dopis rodičům a podklady' }
				]
			},
			{
				title: 'Pro rodiče a děti',
				links: [
					{ href: '/pomoc', label: 'Už se to stalo' },
					{ href: '/kontrola', label: 'Zkontrolovat zprávu' },
					{ href: '/clanky', label: 'Jak triky fungují' }
				]
			},
			{
				title: 'Přehled',
				links: [
					{ href: '/statistiky', label: 'Čísla a zdroje' },
					{ href: '/novinky', label: 'Novinky' }
				]
			}
		],
		data: 'Hra neukládá nic o dětech. Žádné cookies, žádné účty žáků, po hodině se vše smaže.',
		origin: 'Vzniklo pro výzvu Policie ČR na Co-Hackathonu 2026.'
	},
	start: {
		title: 'Začít hodinu · Hodina s háčkem',
		eyebrow: 'Nová hodina',
		h1: 'Založte hodinu. Trvá to minutu.',
		lead: 'Nastavení si hra pamatuje jen v tomto prohlížeči. Na projektoru pak uvidíte kód a QR kód pro žáky.',
		grade: { label: 'Třída', options: [7, 8, 9], suffix: '. třída' },
		minutes: {
			label: 'Délka kvízu',
			hint: 'Zbytek 45 minut patří odhalení a závěru. Po uplynutí času hra kvíz sama ukončí.',
			unit: 'min'
		},
		plan: {
			lobby: 'Lobby',
			video: 'Video',
			quiz: 'Kvíz',
			reveal: 'Odhalení',
			warm: 'Co dělat',
			buffer: 'Rezerva'
		},
		traps: {
			label: 'Skryté podrazy',
			on: 'Zapnuté',
			off: 'Vypnuté',
			hintOn: 'Doporučeno. Bez podrazů je to obyčejný kvíz a odhalení na konci bude krátké.',
			hintOff: 'Žáci zahrají jen kvíz. Odhalení ukáže jen výsledky kol.'
		},
		sound: { label: 'Zvuky na projektoru', on: 'Zapnuté', off: 'Vypnuté' },
		dpa: {
			label: 'Souhlasím s podmínkami zpracování za školu.',
			detail:
				'Hra zpracovává jen vylosované přezdívky a odpovědi, jen v paměti a jen po dobu hodiny. Nic se neukládá.',
			link: 'Podmínky zpracování',
			required: 'Bez souhlasu s podmínkami nejde hodinu založit.'
		},
		submit: 'Založit a otevřít projektor',
		submitting: 'Zakládám…',
		summary: 'Vaše hodina',
		checklist: {
			title: 'Než začnete',
			items: [
				'Otevřete tuto stránku na počítači připojeném k projektoru.',
				'Žáci potřebují telefon s internetem. Účet ani aplikaci ne.',
				'Svůj telefon si nechte u sebe: můžete hrát s nimi.',
				'Žákům předem neříkejte, o čem hodina je.'
			]
		},
		errors: {
			network: 'Server teď neodpovídá. Zkontrolujte připojení a zkuste to znovu.',
			invalid: 'Něco v nastavení nesedí. Zkontrolujte třídu a délku kvízu.',
			unknown: 'Hodinu se nepodařilo založit. Zkuste to prosím znovu.'
		}
	},
	home: {
		title: 'Hodina s háčkem · preventivní hodina o podvodech pro 13–15 let',
		eyebrow: 'Preventivní hodina · 45 minut · 8. a 9. třída',
		h1a: 'Hodina, ve které vaše třída',
		h1mark: 'naletí podvodníkům',
		h1b: '. Nanečisto, a pak každý uvidí, čím se prozradil.',
		lead: 'Navenek je to rychlý kvíz na telefonech. Uvnitř chodí žákům podrazy, které vypadají jako skutečné podvody: kód z SMS, falešná podpora, „spolužák“ s jiným písmenem v přezdívce. Na konci hodiny si každý na svém telefonu projde, kde se nechal nachytat.',
		ctaSecondary: 'Jak to funguje',
		needs: 'Stačí projektor a telefony žáků. Bez účtů, bez instalace.',
		annotations: [
			{ zone: 'z5', note: 'cizí adresa, ne appka' },
			{ zone: 'z6', note: 'odpočet = spěch' },
			{ zone: 'z3', note: 'tlak na rychlou odpověď' }
		],
		phoneCaption: 'Ukázka z kola „Najdi háček“: žák klepne na to, co mu nesedí.',
		timeline: {
			eyebrow: 'Průběh hodiny',
			title: 'Pětačtyřicet minut, které se nedají prospat',
			phases: [
				{
					from: 0,
					to: 3,
					name: 'Lobby',
					text: 'Žáci naskenují QR kód. Hra jim vylosuje přezdívku a avatar.'
				},
				{ from: 3, to: 5, name: 'Video', text: 'Krátký temný klip. Slovo „podvod“ v něm nezazní.' },
				{
					from: 5,
					to: 25,
					name: 'Kvíz',
					text: 'Kola na čas, žebříček, truhly, obchod. A mezi tím podrazy, které nejsou součástí kvízu.'
				},
				{
					from: 25,
					to: 33,
					name: 'Odhalení',
					text: '„Během hry vám přišlo N zpráv, které nebyly součástí kvízu.“ Každý vidí své karty.'
				},
				{ from: 33, to: 38, name: 'Co dělat', text: 'Zastav – Zavěs – Zkontroluj. Čísla, kam volat.' },
				{ from: 38, to: 45, name: 'Rezerva', text: 'Otázky, diskuse. Učitel má souhrnnou zprávu za třídu.' }
			]
		},
		hidden: {
			eyebrow: 'Co se děje pod povrchem',
			quote: 'Věděl jsi, že tu jsou podrazy. A stejně jsi to udělal. Venku tě nikdo neupozorní.',
			quoteNote: 'Poslední karta, kterou žák uvidí na svém telefonu.',
			count: '7',
			countLabel: 'druhů podrazů',
			intro:
				'Každý podraz nese skutečné znaky podvodu, takže je férový. Hra je skrývá do věcí, které žáci ze her znají: truhly, bonusy, výpadky.',
			probes: [
				{ trick: 'Odměna', what: 'Truhla „Swap s TOP 1“ chce potvrdit kód z SMS.' },
				{ trick: 'Spěch', what: '„BOOST ×3 na 5 sekund“ na cizí adrese.' },
				{ trick: 'Autorita', what: 'Po výpadku napíše „podpora“, že žák přišel o body.' },
				{ trick: 'Strach ze ztráty', what: '„Tvůj účet bude vyřazen ze hry, ověř se.“' },
				{ trick: 'Kamarád', what: 'Dárek od spolužáka, který má v přezdívce jiné písmeno.' },
				{ trick: 'Dav', what: '„1 284 hráčů z jiných škol už bonus vybralo.“' },
				{ trick: 'Zvědavost', what: 'Dlaždice „Nahrát vlastní fotku“ hned při připojení.' }
			],
			engine:
				'Hra si všímá, na který trik žák reaguje, a další kola i podrazy míří tam, kde je nejslabší. Vypadá to jako náhoda: losování truhel, karty, události.',
			engineLink: 'Podívejte se, jak to počítá'
		},
		verify: {
			eyebrow: 'Co si žáci odnesou',
			title: 'Ověřit se vyplatí. Ve hře i venku.',
			points: [
				{
					k: 'Ověřit',
					text: 'Stojí tři vteřiny a ukáže skutečného odesílatele. Vždy přinese víc bodů než rychlost.'
				},
				{
					k: 'Zeptat se',
					text: 'Když „spolužák“ něco chce, hra se zeptá toho skutečného: „Posílal jsi to?“ Odpověď ne = body pro oba.'
				},
				{
					k: 'Zastav – Zavěs – Zkontroluj',
					text: 'Na konci hodiny to žáci mají spojené s vlastní zkušeností, ne s přednáškou.'
				}
			]
		},
		data: {
			eyebrow: 'Data',
			title: 'O dětech neukládáme nic',
			kept: {
				title: 'Co hra potřebuje',
				items: [
					'vylosovanou přezdívku (nikdy skutečné jméno)',
					'odpovědi v kvízu jako čísla variant',
					'souhrn za třídu, jen když hraje aspoň 10 žáků'
				],
				note: 'Vše jen v paměti serveru. Po konci hodiny se to smaže.'
			},
			never: {
				title: 'Co hra nikdy nedělá',
				items: [
					'neukládá cookies ani účty žáků',
					'nečte fotky, kontakty ani hesla',
					'nenechá žáky psát volný text',
					'nesleduje rychlost reakcí ani emoce'
				]
			}
		},
		numbers: {
			eyebrow: 'Proč teď',
			more: 'Všechna čísla a zdroje'
		},
		faq: {
			eyebrow: 'Časté otázky',
			teacher: 'Učitelé',
			parent: 'Rodiče',
			student: 'Žáci'
		},
		closing: {
			title: 'Vyzkoušejte to na jedné hodině.',
			text: 'Založení trvá minutu. Žáci se připojí kódem nebo QR kódem z projektoru.',
			secondary: 'Dopis rodičům'
		}
	}
};
