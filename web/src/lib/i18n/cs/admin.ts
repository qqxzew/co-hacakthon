/**
 * Admin ("redakce") copy. Adults only: police and school staff. Calm, concrete, "vy".
 */
import type { Trigger, World } from '$lib/api/types';

type Kind = 'tapFlag' | 'liveChat' | 'var' | 'blitz' | 'bet' | 'team';

const plural = (n: number, one: string, few: string, many: string) =>
	n === 1 ? one : n >= 2 && n <= 4 ? few : many;

export const admin = {
	title: 'Redakce',
	titleSuffix: 'Háček · redakce',
	desk: 'redakce',
	nav: [
		{ href: '/admin', label: 'Přehled' },
		{ href: '/admin/scenarios', label: 'Scénáře' },
		{ href: '/admin/articles', label: 'Články' },
		{ href: '/admin/stats', label: 'Statistiky' }
	],
	draftsBadge: (n: number) => `${n} ${plural(n, 'koncept', 'koncepty', 'konceptů')}`,
	sessionUntil: (time: string) => `Přihlášeno do ${time}`,
	logout: 'Odhlásit',
	toPortal: 'Na web',
	mockBanner: 'Ukázková data (PUBLIC_MOCK). Změny se po restartu serveru ztratí.',

	login: {
		title: 'Přihlášení do redakce',
		lead: 'Správa scénářů, článků a statistik Hodiny s háčkem.',
		password: 'Heslo redakce',
		submit: 'Přihlásit',
		wrong: 'Heslo nesedí.',
		attemptsLeft: (n: number) =>
			n === 1 ? 'Zbývá poslední pokus.' : `Zbývají ${n} ${plural(n, 'pokus', 'pokusy', 'pokusů')}.`,
		rateLimited: (min: number) =>
			`Moc neúspěšných pokusů. Zkuste to znovu za ${min} ${plural(min, 'minutu', 'minuty', 'minut')}.`,
		notConfigured: 'Přihlášení není nastavené (na serveru chybí PRIVATE_ADMIN_PASSWORD).',
		loggedOut: 'Odhlášeno.',
		margin: 'Hodina s háčkem · preventivní hodina Policie ČR'
	},

	states: {
		draft: 'Koncept',
		approved: 'Schváleno',
		all: 'Vše',
		drafts: 'Koncepty',
		approvedPl: 'Schválené'
	},

	dashboard: {
		title: 'Přehled',
		queue: 'Ke schválení',
		queueEmpty: 'Žádné koncepty.',
		review: 'Zkontrolovat',
		counts: 'Obsah',
		live: 'schváleno',
		drafts: 'v konceptu',
		recent: 'Poslední změny',
		recentEmpty: 'Zatím žádné změny.',
		create: 'Přidat',
		entity: { scenario: 'Scénář', article: 'Článek', stat: 'Číslo' },
		entityPl: { scenario: 'Scénáře', article: 'Články', stat: 'Statistiky' },
		newEntity: { scenario: 'Nový scénář', article: 'Nový článek', stat: 'Nové číslo' },
		rulesTitle: 'Pravidla redakce',
		rules: [
			'Značky jen ze seznamu fiktivních (Wearly, Vapor, Disko…). Skutečné neprojdou.',
			'Každé číslo a každý skutečný případ má zdroj, odkaz začíná https://.',
			'Žádná skutečná jména dětí, přezdívky ani fotky.',
			'Kontakty jen 158, 112, 116 111 a 116 006. Neslibujeme, že se peníze vrátí.'
		],
		unavailable: 'Obsah se nepodařilo načíst, API neodpovídá.'
	},

	list: {
		filterState: 'Stav',
		filterWorld: 'Svět',
		allWorlds: 'Všechny',
		empty: 'Filtru nic neodpovídá.',
		emptyAll: 'Zatím prázdné.',
		reset: 'Zrušit filtr',
		updated: 'Upraveno',
		count: (n: number) => `${n} ${plural(n, 'záznam', 'záznamy', 'záznamů')}`
	},

	scenarios: {
		title: 'Scénáře',
		lead: 'Zprávy, které hra posílá dětem. Schválené se hrají od další hodiny.',
		new: 'Nový scénář',
		cols: {
			message: 'Zpráva',
			world: 'Svět',
			trick: 'Trik',
			kinds: 'Hraje se jako',
			level: 'Úr.',
			state: 'Stav'
		},
		legit: 'pravá zpráva',
		levelLabel: (n: number) => `Úroveň ${n} ze 3`
	},

	articles: {
		title: 'Články',
		lead: 'Články na webu v sekci Články. Příklad se bere ze scénářů.',
		new: 'Nový článek',
		cols: { title: 'Článek', world: 'Svět', trick: 'Trik', state: 'Stav' },
		hasCase: 'se skutečným případem'
	},

	stats: {
		title: 'Statistiky',
		lead: 'Čísla na stránce Statistiky. Každé musí mít zdroj.',
		newTitle: 'Nové číslo',
		id: 'ID',
		value: 'Číslo',
		label: 'Co znamená',
		source: 'Zdroj (https)',
		idHint: 'např. cybercrime-2026',
		valueHint: 'např. 21 137',
		labelHint: 'např. kybernetických trestných činů v ČR v roce 2025',
		add: 'Přidat jako koncept',
		save: 'Uložit',
		saved: 'Uloženo jako koncept.',
		created: 'Číslo přidáno jako koncept.',
		empty: 'Zatím žádná čísla.',
		approveCheck: 'Číslo a popis odpovídají zdroji.',
		editHint: 'Uložením se schválené číslo vrátí do konceptu.'
	},

	editor: {
		save: 'Uložit koncept',
		saving: 'Ukládám…',
		saved: 'Uloženo jako koncept.',
		created: 'Vytvořeno jako koncept.',
		dirty: 'Neuložené změny',
		clean: 'Vše uloženo',
		leaveConfirm: 'Máte neuložené změny. Opravdu odejít?',
		approvedEditWarn:
			'Schválený záznam. Po uložení se vrátí do konceptu a zmizí ze hry i z webu, dokud ho znovu neschválíte.',
		errorsTitle: (n: number) => `Neuloženo, ${n} ${plural(n, 'chyba', 'chyby', 'chyb')}:`,
		back: 'Scénáře',
		backArticles: 'Články',
		previewTab: 'Náhled',
		editTab: 'Úpravy',
		preview: 'Náhled',
		previewModes: { read: 'Čtení', tap: 'Označit háčky', reveal: 'Odhalení' },
		previewTapHint: 'Klepnutím na text přepnete háček.',
		previewEmpty: 'Zatím bez textu.',
		up: 'Posunout nahoru',
		down: 'Posunout dolů',
		remove: 'Odebrat',
		optional: 'nepovinné',
		updated: (when: string) => `Naposledy uloženo ${when}`
	},

	scenarioForm: {
		s1: 'Základ',
		s2: 'Kanál a odesílatel',
		s3: 'Zprávy',
		s4: 'Háčky',
		s5: 'Odpovědi',
		s6: 'Vysvětlení po kole',
		id: 'ID scénáře',
		idHint: 'malá písmena, číslice, pomlčky; např. sc-gam-friend-03',
		idLocked: 'ID už nejde změnit.',
		world: 'Svět',
		isScam: 'Co to je',
		scam: 'Podvod',
		legit: 'Pravá zpráva',
		legitHint: 'Pravá zpráva nemá trik ani háčky.',
		trigger: 'Trik',
		level: 'Obtížnost',
		levels: { 1: 'lehká', 2: 'střední', 3: 'těžká' } as Record<1 | 2 | 3, string>,
		kinds: 'Hraje se jako',
		channel: 'Kanál',
		channels: { chat: 'Chat', sms: 'SMS', email: 'E-mail', web: 'Web', notification: 'Notifikace' },
		brand: 'Značka',
		noBrand: 'bez značky',
		brandRule:
			'Jen fiktivní značky z content/brands.json. Skutečné (Instagram, Discord, Vinted…) neprojdou validací.',
		brandReal: 'pravá adresa',
		brandFake: 'podvodné',
		senderName: 'Odesílatel',
		senderNameHint: 'bez skutečných jmen dětí',
		senderHandle: 'Účet nebo adresa',
		verified: 'Ověřený účet',
		classmate: 'Vypadá jako spolužák',
		item: (n: number) => `Zpráva ${n}`,
		from: 'Od',
		fromOpts: { them: 'odesílatel', me: 'hráč', system: 'systém' },
		delay: 'Po',
		delayUnit: 'ms',
		part: (n: number) => `Kus ${n}`,
		partKind: 'Druh',
		partKinds: { text: 'text', link: 'odkaz', button: 'tlačítko', image: 'obrázek' },
		partFlag: 'háček',
		addPart: 'Kus textu',
		addItem: 'Přidat zprávu',
		partsHint: 'Každý kus textu jde ve hře označit zvlášť.',
		flagsLead:
			'Místa, která mají děti najít. Zaškrtněte „háček“ u kusu textu, nebo klepněte na text v náhledu.',
		flagsNone: 'Zatím žádný háček.',
		flagsLegit: 'Pravá zpráva háčky nemá.',
		optionsLead: 'Aspoň dvě možnosti, jedna správná.',
		optionsOff: 'Odpovědi potřebují jen kola Živý chat, Sázka a Týmovka.',
		option: (n: number) => `Možnost ${n}`,
		correct: 'správná',
		addOption: 'Přidat možnost',
		breakdownLead: 'Děti je uvidí po kole. Nejvýš tři věty.',
		line: (n: number) => `Věta ${n}`,
		addLine: 'Přidat větu'
	},

	articleForm: {
		s1: 'Hlavička',
		s2: 'Příklad',
		s3: 'Proč to funguje',
		s4: 'Co dělat',
		s5: 'Skutečný případ',
		slug: 'Adresa článku',
		slugPrefix: '/clanky/',
		slugHint: 'malá písmena, číslice, pomlčky',
		slugLocked: 'Adresa už nejde změnit.',
		world: 'Svět',
		trick: 'Trik',
		articleTitle: 'Titulek',
		lead: 'Perex',
		example: 'Scénář ze sbírky',
		exampleNone: 'vyberte scénář',
		exampleCurrent: (id: string) => `současný příklad (${id})`,
		exampleHint: 'Scénář se do článku zkopíruje. Háčky označte v náhledu.',
		flagsLead: 'Háčky, které čtenář v článku odkrývá.',
		reason: (n: number) => `Důvod ${n}`,
		step: (n: number) => `Krok ${n}`,
		addReason: 'Přidat důvod',
		addStep: 'Přidat krok',
		hasCase: 'Článek má skutečný případ',
		caseText: 'Co se stalo',
		caseTextHint: 'Jen to, co uvádí zdroj, bez údajů, podle kterých jde člověka poznat.',
		caseSource: 'Zdroj (https)',
		caseRule: 'Skutečný případ musí mít zdroj, například Policii ČR nebo ČTK.',
		proof: 'Náhled článku',
		proofWhy: 'Proč to funguje',
		proofWhat: 'Co dělat'
	},

	approve: {
		open: 'Schválit…',
		title: 'Kontrola před schválením',
		checks: {
			scenario: ['Značky a adresy jsou fiktivní.', 'Háčky a vysvětlení odpovídají textu zprávy.'],
			article: ['Značky a adresy v příkladu jsou fiktivní.', 'Rady a skutečný případ odpovídají zdroji.']
		},
		submit: 'Schválit a zveřejnit',
		cancel: 'Zpět',
		dirty: 'Nejdřív uložte změny. Schvaluje se uložená verze.',
		done: 'Schváleno.',
		unapprove: 'Stáhnout…',
		unapproveTitle: 'Stáhnout ze hry a z webu',
		unapproveLead: 'Záznam se vrátí do konceptu.',
		unapproveSubmit: 'Ano, stáhnout',
		unapproved: 'Staženo, záznam je koncept.',
		confirmMissing: 'Zaškrtněte všechny body kontroly.'
	},

	errors: {
		required: 'Vyplňte.',
		idPattern: 'Jen malá písmena, číslice a pomlčky (3–64 znaků).',
		slugPattern: 'Jen malá písmena, číslice a pomlčky.',
		idMismatch: 'ID nejde změnit.',
		duplicateId: 'Tohle ID už existuje.',
		duplicateSlug: 'Článek s touhle adresou už existuje.',
		https: 'Odkaz musí začínat https:// a vést na skutečnou stránku.',
		pickOne: 'Vyberte aspoň jednu možnost.',
		pickTrigger: 'Vyberte trik.',
		badValue: 'Neplatná hodnota.',
		fakeBrandOnly: 'Značka musí být ze seznamu fiktivních značek.',
		realBrand: (name: string) => `„${name}“ je skutečná značka. Použijte fiktivní.`,
		unknownZone: 'Háček odkazuje na kus textu, který už neexistuje.',
		needFlag: 'Podvod potřebuje aspoň jeden háček.',
		legitNoFlags: 'Pravá zpráva nemá háčky ani trik.',
		needItems: 'Přidejte aspoň jednu zprávu.',
		needParts: 'Zpráva potřebuje aspoň jeden kus textu.',
		duplicateZone: 'Dva kusy textu mají stejné ID.',
		delay: 'Zpoždění je celé číslo od 0.',
		needOptions: 'Tohle kolo potřebuje aspoň dvě možnosti.',
		needCorrect: 'Označte správnou možnost.',
		breakdown: 'Napište jednu až tři věty.',
		maxLines: 'Nejvýš tři věty.',
		needList: 'Napište aspoň jeden bod.',
		notFound: 'Záznam neexistuje (možná ho mezitím někdo smazal).',
		unauthorized: 'API odmítlo přístupový token redakce. Zkontrolujte PRIVATE_ADMIN_TOKEN na serveru.',
		network: 'API neodpovídá. Změny se neuložily.',
		unknown: 'Něco se pokazilo. Změny se neuložily.'
	},

	errorPage: {
		title: 'Chyba',
		notFound: 'Stránka neexistuje.',
		back: 'Zpět na přehled'
	},

	kinds: {
		tapFlag: 'Najdi háček',
		liveChat: 'Živý chat',
		var: 'VAR',
		blitz: 'Blesk',
		bet: 'Sázka',
		team: 'Týmovka'
	} satisfies Record<Kind, string>,

	worldShort: {
		gaming: 'Hry',
		marketplace: 'Bazar',
		social: 'Sítě',
		family: 'Rodina',
		easyMoney: 'Výdělek',
		sms: 'SMS'
	} satisfies Record<World, string>,

	triggerHints: {
		urgency: 'tlak na rychlost',
		reward: 'něco zdarma',
		authority: 'tváří se jako úřad nebo podpora',
		lossFear: 'strach, že o něco přijdeš',
		friend: 'píše „kamarád“',
		crowd: '„všichni to dělají“'
	} satisfies Record<Trigger, string>
};
