/** /pro-skoly: parent letter, processing terms, teacher guide. */
export const schools = {
	title: 'Pro školy a rodiče · Hodina s háčkem',
	description: 'Dopis rodičům k vytištění, podmínky zpracování a krátký návod pro učitele.',
	eyebrow: 'Podklady',
	h1: 'Co poslat rodičům a co si přečíst před hodinou',
	toc: [
		{ id: 'dopis', label: 'Dopis rodičům' },
		{ id: 'navod', label: 'Návod pro učitele' },
		{ id: 'zpracovani', label: 'Podmínky zpracování' }
	],
	letter: {
		eyebrow: 'K vytištění',
		title: 'Dopis rodičům',
		print: 'Vytisknout dopis',
		hint: 'Doplňte datum a třídu ručně. Dopis se vytiskne bez webu okolo.',
		greeting: 'Vážení rodiče,',
		blanks: { date: 'dne', klass: 've třídě', teacher: 'vyučující' },
		paragraphs: [
			'proběhne preventivní hodina „Hodina s háčkem“ o podvodech na internetu a v telefonu. Je určená žákům od 13 do 15 let.',
			'Navenek jde o rychlý kvíz na telefonech. Během hry žákům přijdou i zprávy, které vypadají jako skutečné podvody: falešný kód z SMS, „podpora“, která chce přihlášení, nebo spolužák s jiným písmenem v přezdívce. Žáci o tom vědí předem: hra je na začátku upozorní, že v ní můžou být podrazy. Na konci hodiny každý uvidí, čím se nechal nachytat, a proberete, jak to poznat a co dělat.',
			'Nic skutečného z telefonu neodchází. Hra nechce jméno, e-mail ani telefonní číslo, neukládá cookies, nečte fotky ani kontakty a po konci hodiny se všechno smaže. Žádné hodnocení jednotlivých žáků nevzniká.'
		],
		talk: {
			title: 'Jak o tom mluvit doma',
			items: [
				'Zeptejte se, co ve hře poznalo a na co skočilo. Bez výčitek: naletět může každý.',
				'Domluvte se, že když dítěti někdo píše o penězích, kódech nebo heslech, nejdřív to řekne vám.',
				'Ukažte mu, jak si ověřit zprávu jinou cestou: zavolat na známé číslo, otevřít aplikaci sám, zeptat se kamaráda osobně.'
			]
		},
		helpTitle: 'Kdyby se něco stalo',
		closing: 'S pozdravem',
		signature: 'podpis vyučujícího'
	},
	guide: {
		eyebrow: 'Pro učitele',
		title: 'Návod na hodinu',
		steps: [
			{
				t: 'Před hodinou',
				d: 'Na stránce Začít hodinu zvolte třídu a délku kvízu. Otevřete ji na počítači u projektoru. Žákům předem neříkejte, o čem hodina je.'
			},
			{
				t: 'Lobby (0–3 min)',
				d: 'Na projektoru je kód a QR kód. Žáci se připojí telefonem, hra jim vylosuje přezdívku. Můžete se připojit i vy, tlačítkem Připojit se jako hráč.'
			},
			{
				t: 'Video a kvíz (3–25 min)',
				d: 'Hru řídíte mezerníkem a malým panelem v rohu. Když se žák zeptá, jestli se hra pokazila, stačí: „Nevím, já hraju taky.“'
			},
			{
				t: 'Odhalení (25–33 min)',
				d: 'Hra sama ukáže, kolik zpráv nebylo součástí kvízu. Každý žák si projde své karty na telefonu. Body ztracené kvůli podrazům se všem vrátí.'
			},
			{
				t: 'Co dělat (33–38 min)',
				d: 'Zastav – Zavěs – Zkontroluj a čísla, kam volat. Na projektoru je QR kód na stránku Pomoc.'
			},
			{
				t: 'Po hodině',
				d: 'Souhrnná zpráva za třídu je k dispozici, dokud je místnost otevřená. Můžete si ji vytisknout. Pak zmizí.'
			}
		],
		note: 'Pokud žák během hodiny řekne, že se mu něco podobného opravdu stalo, nechte ho promluvit mimo třídu a nabídněte Linku bezpečí 116 111.'
	},
	terms: {
		eyebrow: 'Ochrana dat',
		title: 'Podmínky zpracování',
		intro: 'Hra je navržená tak, aby o dětech nic nevěděla. Tady je přesně, co zpracovává.',
		rows: [
			{
				k: 'Co zpracováváme',
				v: 'Vylosovanou přezdívku, vybraný avatar a odpovědi v kvízu jako čísla variant.'
			},
			{
				k: 'Co nezpracováváme',
				v: 'Jméno, e-mail, telefonní číslo, polohu, fotky, kontakty, volný text, rychlost reakcí.'
			},
			{ k: 'Kde to je', v: 'Jen v operační paměti serveru po dobu hodiny. Nic se nezapisuje do databáze.' },
			{ k: 'Jak dlouho', v: 'Do konce hodiny. Nejpozději po třech hodinách se místnost smaže sama.' },
			{
				k: 'Cookies',
				v: 'Žádné. Telefon si pamatuje jen to, aby se po obnovení stránky vrátil do stejné hry.'
			},
			{
				k: 'Zpráva pro učitele',
				v: 'Jen souhrn za třídu, zaokrouhlený na desítky procent. Při méně než 10 žácích bez čísel.'
			},
			{
				k: 'Kontrola zprávy',
				v: 'Snímek nebo text zpracujeme jen v paměti, abychom odpověděli. Neukládáme ho.'
			}
		],
		note: 'Prototyp vznikl na hackathonu. Před nasazením ve škole projde právní kontrolou a doplní se smluvní podmínky.'
	}
};
