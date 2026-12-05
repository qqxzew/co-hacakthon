/**
 * Admin ("redakce") copy. Adults only: police and school staff. Calm, concrete, "vy".
 */
import type { Trigger, World } from '$lib/api/types';
import { nbsp } from '$lib/ui/portal/nbsp';

type Kind = 'tapFlag' | 'liveChat' | 'var' | 'blitz' | 'bet' | 'team';

const plural = (n: number, one: string, few: string, many: string) =>
	n === 1 ? one : n >= 2 && n <= 4 ? few : many;

/** No-break space, for digit groups such as "116 111" that nbsp() leaves alone. */
const NB = '\u00a0';

export const admin = {
	title: 'Redakce',
	titleSuffix: 'Redakce · Hodina s háčkem',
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
		password: 'Heslo',
		submit: 'Přihlásit',
		wrong: 'Nesprávné heslo.',
		attemptsLeft: (n: number) =>
			n === 1 ? 'Zbývá poslední pokus.' : n <= 4 ? `Zbývají ${n} pokusy.` : `Zbývá ${n} pokusů.`,
		rateLimited: (min: number) =>
			`Příliš mnoho neúspěšných pokusů. Zkuste to za ${min} ${plural(min, 'minutu', 'minuty', 'minut')}.`,
		notConfigured: 'Přihlášení není nastavené (na serveru chybí PRIVATE_ADMIN_PASSWORD).',
		loggedOut: 'Odhlášeno.'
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
		recent: 'Poslední změny',
		recentEmpty: 'Zatím žádné změny.',
		entity: { scenario: 'Scénář', article: 'Článek', stat: 'Číslo' },
		entityPl: { scenario: 'Scénáře', article: 'Články', stat: 'Statistiky' },
		newEntity: { scenario: 'Nový scénář', article: 'Nový článek', stat: 'Nové číslo' },
		rulesTitle: 'Pravidla redakce',
		rules: [
			'Značky jen ze seznamu fiktivních (Wearly, Vapor, Disko…). Skutečné neprojdou.',
			'Každé číslo a každý skutečný případ má zdroj s odkazem https://.',
			'Žádná skutečná jména dětí, přezdívky ani fotky.',
			`Kontakty jen 158, 112, 116${NB}111 a 116${NB}006. Neslibujeme, že se peníze vrátí.`,
			'Žádná témata sexu, sebepoškozování ani „příbuzného v nemocnici“.'
		].map(nbsp)
	},

	list: {
		filterState: 'Stav',
		filterWorld: 'Svět',
		allWorlds: 'Všechny',
		empty: 'Filtru nic neodpovídá.',
		reset: 'Zrušit filtr',
		updated: 'Upraveno',
		count: (n: number) => `${n} ${plural(n, 'záznam', 'záznamy', 'záznamů')}`
	},

	scenarios: {
		title: 'Scénáře',
		lead: nbsp('Zprávy, které hra posílá dětem. Schválené se hrají od další hodiny.'),
		new: 'Nový scénář',
		empty: 'Zatím žádné scénáře.',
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
		lead: nbsp('Schválené články vycházejí na /clanky. Příklad se kopíruje ze scénáře.'),
		new: 'Nový článek',
		empty: 'Zatím žádné články.',
		cols: { title: 'Článek', world: 'Svět', trick: 'Trik', state: 'Stav' },
		hasCase: 'se skutečným případem'
	},

	stats: {
		title: 'Statistiky',
		lead: 'Schválená čísla vycházejí na /statistiky.',
		newTitle: 'Nové číslo',
		id: 'ID',
		value: 'Číslo',
		label: 'Popis',
		source: 'Zdroj (https)',
		idHint: 'např. cybercrime-2026',
		valueHint: 'např. 21 137',
		labelHint: nbsp('např. kybernetických trestných činů v ČR v roce 2025'),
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
		leaveConfirm: 'Máte neuložené změny. Opravdu odejít?',
		approvedEditWarn: {
			scenario: nbsp(
				'Schválený scénář. Po uložení se vrátí do konceptu a hra ho nepoužije, dokud ho znovu neschválíte.'
			),
			article: nbsp(
				'Schválený článek. Po uložení se vrátí do konceptu a zmizí z /clanky, dokud ho znovu neschválíte.'
			)
		},
		errorsTitle: (n: number) => `Neuloženo, ${n} ${plural(n, 'chyba', 'chyby', 'chyb')}:`,
		back: 'Scénáře',
		backArticles: 'Články',
		previewTab: 'Náhled',
		editTab: 'Úpravy',
		preview: 'Náhled',
		previewModes: { read: 'Čtení', tap: 'Označit háčky', reveal: 'Odhalení' },
		previewTapHint: 'Kliknutím na úsek háček přidáte nebo odeberete.',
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
		idHint: 'malá písmena, číslice a pomlčky',
		idLocked: 'ID už nelze změnit.',
		world: 'Svět',
		isScam: 'Typ zprávy',
		scam: 'Podvod',
		legit: 'Pravá zpráva',
		trigger: 'Trik',
		level: 'Obtížnost',
		levels: { 1: 'lehká', 2: 'střední', 3: 'těžká' } as Record<1 | 2 | 3, string>,
		kinds: 'Hraje se jako',
		channel: 'Kanál',
		channels: { chat: 'Chat', sms: 'SMS', email: 'E-mail', web: 'Web', notification: 'Notifikace' },
		brand: 'Značka',
		noBrand: 'bez značky',
		brandReal: 'pravá adresa',
		brandFake: 'podvodné adresy',
		senderName: 'Odesílatel',
		senderHandle: 'Účet nebo adresa',
		verified: 'Ověřený účet',
		classmate: 'Vypadá jako spolužák',
		item: (n: number) => `Zpráva ${n}`,
		from: 'Od',
		fromOpts: { them: 'odesílatel', me: 'hráč', system: 'systém' },
		delay: 'Zpoždění',
		delayUnit: 'ms',
		part: (n: number) => `Úsek ${n}`,
		partKind: 'Druh',
		partKinds: { text: 'text', link: 'odkaz', button: 'tlačítko', image: 'obrázek' },
		partFlag: 'háček',
		addPart: 'Přidat úsek',
		addItem: 'Přidat zprávu',
		partsHint: 'Každý úsek lze ve hře označit zvlášť.',
		flagsLead: 'Místa, která mají děti najít.',
		flagsNone: 'Zatím žádný háček.',
		flagsLegit: 'Pravá zpráva háčky nemá.',
		optionsLead: 'Aspoň dvě možnosti, jedna správná.',
		option: (n: number) => `Možnost ${n}`,
		correct: 'správná',
		addOption: 'Přidat možnost',
		breakdownLead: `Nejvýš tři věty, každá do 140${NB}znaků.`,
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
		slugHint: 'malá písmena, číslice a pomlčky',
		slugLocked: 'Adresu už nelze změnit.',
		world: 'Svět',
		trick: 'Trik',
		articleTitle: 'Titulek',
		lead: 'Perex',
		example: 'Scénář',
		exampleNone: 'vyberte scénář',
		exampleCurrent: (id: string) => `současný příklad (${id})`,
		exampleHint: nbsp('Scénář se do článku zkopíruje. Pozdější úpravy scénáře článek nezmění.'),
		flagsLead: nbsp('Háčky, které čtenář v článku odkrývá.'),
		reason: (n: number) => `Důvod ${n}`,
		step: (n: number) => `Krok ${n}`,
		addReason: 'Přidat důvod',
		addStep: 'Přidat krok',
		hasCase: 'Článek má skutečný případ',
		caseText: 'Co se stalo',
		caseTextHint: nbsp('Jen to, co uvádí zdroj. Bez jmen a údajů, podle kterých lze člověka poznat.'),
		caseSource: 'Zdroj (https)',
		proof: 'Náhled článku',
		proofWhy: 'Proč to funguje',
		proofWhat: 'Co dělat'
	},

	approve: {
		open: 'Schválit…',
		title: 'Kontrola před schválením',
		checks: {
			scenario: [
				'Značky a adresy jsou fiktivní.',
				'Háčky a vysvětlení odpovídají textu zprávy.',
				'Zpráva nepracuje se sexem, sebepoškozováním ani „příbuzným v nemocnici“.'
			].map(nbsp),
			article: ['Značky a adresy v příkladu jsou fiktivní.', 'Rady a skutečný případ odpovídají zdroji.'].map(
				nbsp
			)
		},
		submit: { scenario: 'Schválit pro hru', article: 'Schválit a zveřejnit', stat: 'Schválit a zveřejnit' },
		cancel: 'Zrušit',
		dirty: 'Nejdřív uložte změny. Schvaluje se uložená verze.',
		done: 'Schváleno.',
		unapprove: 'Stáhnout…',
		unapproveTitle: { scenario: 'Stáhnout ze hry', article: 'Stáhnout z webu', stat: 'Stáhnout z webu' },
		unapproveLead: 'Záznam se vrátí do konceptu.',
		unapproveSubmit: 'Ano, stáhnout',
		unapproved: 'Staženo, záznam je koncept.',
		confirmMissing: 'Zaškrtněte všechny body kontroly.'
	},

	errors: {
		required: 'Vyplňte.',
		idPattern: 'Jen malá písmena, číslice a pomlčky (3–64 znaků).',
		slugPattern: 'Jen malá písmena, číslice a pomlčky.',
		idMismatch: 'ID nelze změnit.',
		duplicateId: 'Toto ID už existuje.',
		duplicateSlug: nbsp('Článek s touto adresou už existuje.'),
		https: 'Odkaz musí začínat https://.',
		pickOne: 'Vyberte aspoň jednu možnost.',
		pickTrigger: 'Vyberte trik.',
		badValue: 'Neplatná hodnota.',
		fakeBrandOnly: 'Značka musí být ze seznamu fiktivních značek.',
		realBrand: (name: string) => `„${name}“ je skutečná značka. Použijte fiktivní.`,
		unknownZone: 'Háček odkazuje na úsek, který už neexistuje.',
		needFlag: 'Podvod potřebuje aspoň jeden háček.',
		legitNoFlags: 'Pravá zpráva nemá háčky ani trik.',
		needItems: 'Přidejte aspoň jednu zprávu.',
		needParts: 'Zpráva potřebuje aspoň jeden úsek.',
		duplicateZone: 'Dva úseky mají stejné ID.',
		delay: 'Zpoždění je celé číslo od 0.',
		needOptions: 'Tohle kolo potřebuje aspoň dvě možnosti.',
		needCorrect: 'Označte správnou možnost.',
		breakdown: 'Napište jednu až tři věty.',
		maxLines: 'Nejvýš tři věty.',
		needList: 'Napište aspoň jeden bod.',
		notFound: 'Záznam neexistuje.',
		unauthorized: 'API odmítlo přístupový token redakce. Zkontrolujte PRIVATE_ADMIN_TOKEN na serveru.',
		network: 'API neodpovídá. Změny se neuložily.',
		networkLoad: 'API neodpovídá. Stránku zkuste načíst znovu.',
		unknown: 'Chyba serveru. Změny se neuložily.'
	},

	errorPage: {
		title: (status: number) => (status === 404 ? 'Nenalezeno' : `Chyba ${status}`),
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
		lossFear: 'účet nebo peníze',
		friend: 'vydává se za známého',
		crowd: '„všichni to dělají“'
	} satisfies Record<Trigger, string>,

	/** Czech gloss for each fake brand in the brand select (content/brands.json has English `parodyOf`). */
	brandKinds: {
		vapor: 'obchod s hrami',
		counterShot: 'střílečka',
		bloxy: 'kostičková hra',
		fortbite: 'battle royale',
		disko: 'chat pro hráče',
		wearly: 'bazar s oblečením',
		instaglam: 'fotosíť',
		chatapp: 'chatovací aplikace',
		dpx: 'kurýr',
		zasilkarna: 'výdejní místa',
		narodniPosta: 'pošta',
		revoluto: 'platební aplikace',
		kpb: 'banka',
		hacek: 'falešná podpora této hry'
	} as Record<string, string>
};
