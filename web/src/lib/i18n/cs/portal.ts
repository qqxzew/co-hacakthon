import type { Trigger } from '$lib/api/types';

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
		description: 'Policie 158, Linka bezpečí 116 111 a co udělat, když už k podvodu došlo.',
		h1: 'Pomoc při podvodu',
		call: 'Volat',
		otherLines: 'Další linky',
		steps: { title: 'Co udělat hned' },
		/** A first sentence for telling an adult, shown under step 1. */
		firstSentence: {
			label: 'Jak začít',
			text: '„Potřebuju ti něco říct. Stalo se mi něco na internetu a nevím, co s tím.“'
		},
		threat: { title: 'Když ti někdo vyhrožuje' },
		report: { title: 'Kde ještě podvod nahlásit', colWhat: 'Co', colWhere: 'Kam' },
		flags: { title: 'Znaky podvodu', check: 'Kontrola podezřelé zprávy' },
		parents: { title: 'Pro rodiče' },
		sources: { title: 'Zdroje', retrieved: 'navštíveno' }
	},
	start: {
		title: 'Založit hodinu · Hodina s háčkem',
		h1: 'Založit hodinu',
		lead: 'Po založení se na projektoru zobrazí kód a QR kód pro žáky.',
		grade: { label: 'Třída', options: [7, 8, 9], suffix: '. třída' },
		minutes: {
			label: 'Délka kvízu',
			hint: 'Po uplynutí času přejde hra sama k odhalení.',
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
			hintOff: 'Proběhne jen kvíz a shrnutí kol.'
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
				'Hodinu založte na počítači připojeném k projektoru.',
				'Žáci potřebují telefon s internetem.',
				'Můžete hrát se žáky ze svého telefonu. Při odhalení projektor ukáže, jestli podvodné zprávy zabraly i na vás.',
				'Žákům předem neříkejte, o čem hodina bude.'
			]
		},
		errors: {
			network: 'Server neodpovídá. Zkontrolujte připojení a zkuste to znovu.',
			invalid: 'Zkontrolujte třídu a délku kvízu.',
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
		phoneCaption: 'Ukázka z kola Najdi háček. Žák označí místa, která mu připadají podezřelá.',
		timeline: {
			title: 'Průběh hodiny',
			lead: 'Kvíz může trvat 10 až 25 minut, nastavíte to při založení hodiny. Časy v rozpisu platí pro 20 minut.',
			colPhase: 'Část',
			colWhat: 'Co se děje',
			colWhen: 'Minuta',
			phases: [
				{
					from: 0,
					to: 3,
					name: 'Připojení',
					text: 'Žáci naskenují QR kód z projektoru a vyberou si avatara.'
				},
				{ from: 3, to: 5, name: 'Video', text: 'Úvodní video na 60–90 sekund. Slovo podvod v něm nezazní.' },
				{
					from: 5,
					to: 25,
					name: 'Kvíz',
					text: 'Kola na čas a průběžné pořadí. Mezi koly a v truhlách přicházejí podvodné zprávy.'
				},
				{
					from: 25,
					to: 33,
					name: 'Odhalení',
					text: 'Projektor ukáže výsledky třídy, každý žák vidí na telefonu jen své. Body ztracené kvůli podvodným zprávám se vrátí.'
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
					text: 'Otázky a diskuse. Na projektoru můžete otevřít report z hodiny.'
				}
			]
		},
		probes: {
			title: 'Podvodné zprávy ve hře',
			lead: 'Hra je schovává do truhel, bonusů, dárků a hlášení o výpadku. Každá zpráva využívá jeden ze šesti triků.',
			colTrick: 'Trik',
			colExample: 'Příklad ze hry',
			/** Keyed by contract Trigger; the trick names come from common.triggers. */
			items: [
				{ trigger: 'reward', what: 'Truhla „Swap s TOP 1“ si řekne o kód z SMS.' },
				{ trigger: 'urgency', what: 'Odkaz „BOOST ×3 na 5 sekund“ vede na cizí adresu.' },
				{ trigger: 'authority', what: 'Po výpadku napíše „podpora“, že žák přišel o body.' },
				{
					trigger: 'lossFear',
					what: 'Hláška „Tvůj účet bude vyřazen ze hry, ověř se“ a klávesnice na kód.'
				},
				{
					trigger: 'friend',
					what: 'Dárek od hráče, jehož přezdívka se od spolužákovy liší jedním písmenem.'
				},
				{ trigger: 'crowd', what: 'Bonus s odpočtem „1 284 hráčů z jiných škol už bonus vybralo“.' }
			] satisfies { trigger: Trigger; what: string }[],
			join: 'Past je i dlaždice „Nahrát vlastní fotku“, kterou hra ukáže při připojení mezi avatary.',
			engine: 'Podle odpovědí každého žáka hra volí, který trik mu pošle příště.',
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
			/** Same wording as the game's ask dialog (play.askIncoming). */
			chat: { q: 'Posílal jsi mi tohle?', a: 'Ne, to jsem nebyl já' }
		},
		data: {
			title: 'Co hra zpracovává',
			paragraphs: [
				'Žáci do hry nezadávají jméno ani jiné osobní údaje, přezdívku jim přidělí hra. Odpovědi drží server jen v paměti a po hodině je smaže. Hra nepoužívá cookies.',
				'Učitel dostane report za celou třídu bez jmen. Čísla v něm jsou jen při 10 a více hráčích.'
			],
			link: 'Podmínky zpracování'
		},
		faq: {
			title: 'Časté otázky',
			tabsLabel: 'Pro koho',
			teacher: 'Učitelé',
			parent: 'Rodiče'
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
