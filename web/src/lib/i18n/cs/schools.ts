/** /pro-skoly: parent letter, one-page teacher methodology, processing terms. Rules: web/COPY.md. */
export const schools = {
	title: 'Pro školy · Hodina s háčkem',
	description: 'Dopis rodičům a metodika hodiny k vytištění, podmínky zpracování údajů.',
	h1: 'Podklady pro školy',
	tocLabel: 'Obsah stránky',
	toc: [
		{ id: 'dopis', label: 'Dopis rodičům' },
		{ id: 'navod', label: 'Metodika hodiny' },
		{ id: 'zpracovani', label: 'Podmínky zpracování' }
	],
	letter: {
		title: 'Dopis rodičům',
		print: 'Vytisknout dopis',
		hint: 'Datum a třídu doplňte ručně. Vytiskne se jen dopis.',
		subtitle: 'Informace pro rodiče',
		greeting: 'Vážení rodiče,',
		blanks: { date: 'dne', klass: 've třídě' },
		paragraphs: [
			'proběhne preventivní hodina o podvodech na internetu a v mobilu. Použijeme při ní hru Hodina s háčkem.',
			'Děti budou na svých telefonech hrát kvíz. Hra jim mezitím pošle několik zpráv, které napodobují podvody, třeba žádost o kód z SMS. Při připojení hra upozorní, že v ní mohou být podrazy. Na konci každý uvidí, na které zprávy reagoval, a společně probereme, jak takovou zprávu poznat a co dělat.',
			'Prosím, neříkejte dětem předem, že hodina bude o podvodech.'
		],
		/** The letter is printed, so the data terms are referenced by address, not repeated. */
		dataNote: (address: string) => `Podmínky zpracování údajů jsou na adrese ${address}.`,
		talk: {
			title: 'Jak o hodině mluvit doma',
			items: [
				'Zeptejte se, které zprávy dítě ve hře poznalo a na které reagovalo.',
				'Domluvte se, že když po dítěti někdo chce peníze, kód nebo heslo, nejdřív to řekne vám.',
				'Když vám dítě napíše z nového čísla, zavolejte mu na to staré.'
			]
		},
		helpTitle: 'Kam volat',
		closing: 'S pozdravem',
		signature: 'podpis vyučujícího'
	},
	guide: {
		title: 'Metodika hodiny',
		hint: 'Jedna strana A4. Vytiskne se jen metodika.',
		print: 'Vytisknout metodiku',
		subtitle: 'Metodika pro vyučující',
		meta: [
			{ k: 'Pro koho', v: '7.–9. třída, žáci 13–15 let' },
			{ k: 'Délka', v: '45 minut, z toho kvíz 10–25 minut' },
			{
				k: 'Kam zařadit',
				v: 'Informatika, výchova k občanství nebo třídnická hodina. RVP ZV: digitální kompetence.'
			},
			{
				k: 'Potřebujete',
				v: 'Počítač s projektorem a internetem. Žáci hrají na svých telefonech, kdo telefon nemá, hraje ve dvojici.'
			}
		],
		goals: {
			title: 'Cíle',
			lead: 'Žák po hodině:',
			items: [
				'pozná, čím na něj zpráva tlačí: spěchem, odměnou, autoritou, strachem ze ztráty, falešným kamarádem nebo tím, že „to už udělali všichni“,',
				'ověří zprávu jinou cestou, než kterou přišla, například zavolá na číslo, které zná,',
				'použije pravidlo Policie ČR Zastav – Zavěs – Zkontroluj,',
				'ví, že to má hned říct dospělému, a zná čísla 158 a 116 111.'
			]
		},
		plan: {
			title: 'Průběh',
			head: { time: 'Čas', what: 'Co se děje', you: 'Co děláte vy' },
			rows: [
				{
					time: 'Předem',
					what: 'Rodiče dostanou dopis. Žáci téma hodiny neznají.',
					you: 'Na stránce Založit hodinu zvolte ročník a délku kvízu. Vyzkoušejte projektor a zvuk.'
				},
				{
					time: '0–3 min',
					what: 'Žáci se připojí přes QR kód a dostanou přezdívku. Hra je upozorní, že v ní mohou být podrazy.',
					you: 'Počkejte, až počet hráčů odpovídá třídě. Můžete se připojit jako hráč.'
				},
				{
					time: '3–25 min',
					what: 'Video a kvíz. Mezi koly hra posílá žákům zprávy, které napodobují podvody.',
					you: 'Zprávy nekomentujte a neraďte. Na otázku, jestli je hra rozbitá, odpovězte, že nevíte. Pauza je klávesa P.'
				},
				{
					time: '25–33 min',
					what: 'Odhalení. Projektor ukáže, kolik takových zpráv přišlo. Každý žák vidí v telefonu, na co reagoval, a body dostane zpět.',
					you: 'Kroky posouvejte mezerníkem. Nechte žákům čas projít si karty v telefonu. Nikoho nejmenujte.'
				},
				{
					time: '33–38 min',
					what: 'Pravidlo 3Z, čísla 158 a 116 111 a QR kód na stránku Pomoc.',
					you: 'Přečtěte pravidlo nahlas. Nechte čas na vyfocení QR kódu.'
				},
				{
					time: '38–45 min',
					what: 'Rozhovor ve třídě.',
					you: 'Použijte otázky níže. Ptejte se na triky, ne na to, kdo naletěl.'
				}
			]
		},
		questions: {
			title: 'Otázky do rozhovoru',
			items: [
				'Která zpráva vás nachytala? Čím byla věrohodná?',
				'Co jste mohli udělat, než jste odpověděli?',
				'Kamarád vám píše z nového čísla a chce kód z SMS. Jak ověříte, že je to on?',
				'Co uděláte, když už jste kód nebo peníze poslali?'
			],
			answer:
				'K poslední otázce: hned to říct dospělému a s ním kontaktovat banku, nic nemazat a udělat snímky obrazovky, změnit hesla, nahlásit to Policii ČR na 158. Rychlá reakce může pomoct.'
		},
		rules: {
			title: 'Jak hodinu vést',
			items: [
				'„Podlehnout podvodu není otázkou inteligence, ale nepřipravenosti a zbrklosti.“ (Policie ČR) Nikoho nezesměšňujte.',
				'Chvalte ověřování, ne rychlost. Ve hře se ověření vždy vyplatí.',
				'Když je žák rozrušený, připomeňte mu, že body dostal zpět a ve hře o nic nepřišel.'
			]
		},
		after: {
			title: 'Po hodině',
			items: [
				'Vytiskněte si report. Server ho po konci hodiny smaže.',
				'Doporučení v reportu navrhne téma navazující hodiny podle triků, které ve třídě nejvíc zabraly.',
				'Články na webu ukazují každý trik na příkladu s cvičením Najdi háčky. Hodí se na navazující hodinu i za domácí úkol.',
				'Když report ukáže žádost o pomoc, řekněte třídě, že se mohou ozvat vám nebo Lince bezpečí 116 111.',
				'Reporty jednotlivých tříd si schovejte. Porovnáte, které triky zabírají v kterém ročníku.'
			],
			grading: 'Hra nehodnotí jednotlivé žáky a report neobsahuje jména. Na známky ji nepoužívejte.'
		},
		disclosure: {
			title: 'Když se žák svěří',
			text: 'Když žák řekne, že se mu něco podobného skutečně stalo, dejte mu číslo Linky bezpečí 116 111.'
		}
	},
	terms: {
		title: 'Podmínky zpracování',
		intro: 'Platí pro hru i pro Kontrolu zprávy.',
		rows: [
			{
				k: 'Co hra zpracovává',
				v: 'Přezdívku od hry, vybraného avatara, zvolené odpovědi a místa, která žák ve zprávě označil.'
			},
			{
				k: 'Co hra nezjišťuje',
				v: 'Jméno, e-mail, telefonní číslo, polohu, fotografie, kontakty, volný text, číslice napsané na herní klávesnici ani rychlost reakcí.'
			},
			{ k: 'Uložení', v: 'V operační paměti serveru, bez zápisu na disk.' },
			{ k: 'Doba', v: 'Údaje se smažou po skončení hodiny, nejpozději po 3 hodinách.' },
			{
				k: 'Cookies',
				v: 'Hra cookies nepoužívá. Telefon si do zavření karty prohlížeče pamatuje jen to, do které hry patří.'
			},
			{
				k: 'Report pro učitele',
				v: 'Souhrn za třídu, podíly zaokrouhlené na desítky procent. Při méně než 10 hráčích bez čísel.'
			},
			{
				k: 'Kontrola zprávy',
				v: 'Text nebo snímek pošleme jazykovému modelu, který připraví odpověď. My ho neukládáme, provozovatel modelu ale dotazy zaznamenává. Proto do kontroly neposílejte jména, čísla účtů ani jiné osobní údaje.'
			}
		],
		note: 'Prototyp z hackathonu. Před použitím ve škole je potřeba právní kontrola a smluvní podmínky.'
	}
};
