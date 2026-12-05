/** /pro-skoly: parent letter, teacher guide, processing terms. Rules: web/COPY.md. */
export const schools = {
	title: 'Pro školy · Hodina s háčkem',
	description: 'Dopis rodičům k vytištění, návod na hodinu pro učitele a podmínky zpracování údajů.',
	h1: 'Podklady pro školy',
	tocLabel: 'Obsah stránky',
	toc: [
		{ id: 'dopis', label: 'Dopis rodičům' },
		{ id: 'navod', label: 'Návod na hodinu' },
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
			'proběhne preventivní hodina o podvodech na internetu a v mobilu. Budeme hrát hru Hodina s háčkem.',
			'Děti budou na svých telefonech hrát kvíz. Hra jim mezitím pošle několik zpráv, jaké píšou podvodníci, třeba žádost o kód z SMS. Při připojení se dozvědí, že ve hře můžou být podrazy. Na konci každý uvidí, na co reagoval, a společně probereme, jak takovou zprávu poznat a co dělat.',
			'Do hry děti nepíšou jméno. Závěrečná zpráva pro mě obsahuje jen souhrn za třídu, bez jmen a přezdívek. Po hodině se všechno smaže.',
			'Prosím, neříkejte dětem předem, o čem hodina bude. Hra funguje jen tehdy, když to nevědí.'
		],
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
		title: 'Návod na hodinu',
		steps: [
			{
				t: 'Před hodinou',
				d: 'Na stránce Začít hodinu zvolte ročník a délku kvízu. Stránku otevřete na počítači u projektoru. Žákům předem neříkejte, o čem hodina bude.'
			},
			{
				t: 'Připojení, 0–3 min',
				d: 'Na projektoru je kód a QR kód. Žáci se připojí telefonem a dostanou přezdívku. Sami se připojíte tlačítkem Připojit se jako hráč.'
			},
			{
				t: 'Video a kvíz, 3–25 min',
				d: 'Hru ovládáte mezerníkem nebo panelem v rohu projektoru. Když se žák zeptá, jestli je hra rozbitá, odpovězte, že nevíte a hrajete taky.'
			},
			{
				t: 'Odhalení, 25–33 min',
				d: 'Projektor ukáže, kolik podvodných zpráv hra poslala. Žáci si na telefonu projdou, jak na ně reagovali, a ztracené body dostanou zpět.'
			},
			{
				t: 'Závěr, 33–38 min',
				d: 'Projektor ukáže pravidlo Zastav – Zavěs – Zkontroluj, čísla 158 a 116 111 a QR kód na stránku Pomoc.'
			},
			{
				t: 'Po hodině',
				d: 'Souhrnnou zprávu za třídu si vytiskněte hned po hodině. Smaže se spolu s ostatními údaji, nejpozději po 3 hodinách.'
			}
		],
		disclosure: {
			title: 'Když se žák svěří',
			text: 'Pokud žák řekne, že se mu něco podobného skutečně stalo, dejte mu číslo Linky bezpečí 116 111.'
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
			{ k: 'Uložení', v: 'V operační paměti serveru, ne v databázi.' },
			{ k: 'Doba', v: 'Údaje se smažou po skončení hodiny, nejpozději po 3 hodinách.' },
			{
				k: 'Cookies',
				v: 'Hra cookies nepoužívá. Telefon si do zavření karty prohlížeče pamatuje jen to, do které hry patří.'
			},
			{
				k: 'Zpráva pro učitele',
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
