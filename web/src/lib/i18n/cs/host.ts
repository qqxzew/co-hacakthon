/**
 * Projector (/host) and teacher report copy. See web/COPY.md.
 * Projector: few words, plain labels, readable at 8 m. Teacher controls: terse, "vy".
 */
import type { Modifier, RoundKind, TeamColor } from '$lib/api/types';

export function plural(n: number, one: string, few: string, many: string) {
	if (n === 1) return one;
	if (n >= 2 && n <= 4) return few;
	return many;
}

export const host = {
	pageTitle: 'Projektor',
	loading: 'Připojuji…',

	fatal: {
		noToken: {
			title: 'Hodinu lze řídit jen z okna, ve kterém jste ji založili.',
			body: 'Klíč k hodině zůstává jen v tom okně. Když se zavře, hodinu je potřeba založit znovu.',
			cta: 'Založit hodinu'
		},
		badToken: {
			title: 'V tomto okně je klíč k jiné hodině.',
			body: 'Otevřete projektor v okně, ve kterém jste hodinu založili, nebo založte novou.',
			cta: 'Založit hodinu'
		},
		roomNotFound: {
			title: 'Hodina s tímto kódem neexistuje.',
			body: 'Zkontrolujte kód v adrese. Ukončené hodiny server maže.',
			cta: 'Založit hodinu'
		},
		roomEnded: {
			title: 'Hodina skončila.',
			body: 'Report je dostupný jen krátce po konci hodiny.',
			cta: 'Otevřít report',
			secondary: 'Založit hodinu'
		},
		error: {
			title: 'Projektor se nepřipojil.',
			body: 'Zkontrolujte připojení k internetu. Hodina na serveru běží dál.',
			cta: 'Zkusit znovu'
		}
	},

	lobby: {
		join: 'Připojte se',
		openOn: 'Na mobilu otevřete',
		orScan: 'nebo naskenujte',
		code: 'Kód hry',
		players: (n: number) => plural(n, 'hráč', 'hráči', 'hráčů'),
		inLobby: 've hře',
		empty: 'Zatím nikdo',
		qrLabel: (url: string) => `QR kód s adresou ${url}`,
		kick: 'Odebrat',
		kickTitle: (nick: string) => `Odebrat hráče ${nick}?`,
		kickBody: 'Do této hodiny se už nepřipojí.',
		kickConfirm: 'Odebrat',
		cancel: 'Zpět',
		teacherJoin: 'Připojit se jako hráč',
		teacherTitle: 'Váš QR kód do hry',
		teacherBody: 'Naskenujte mobilem. Pak kód skryjte.',
		teacherMissing: 'Učitelský klíč tu chybí. Připojte se kódem jako žáci.',
		teacherHide: 'Skrýt',
		settings: (s: { grade: number; quizMinutes: number; trapsEnabled: boolean; sound: boolean }) =>
			[
				`${s.grade}. třída`,
				`kvíz ${s.quizMinutes} min`,
				s.trapsEnabled ? 'podrazy zapnuté' : 'bez podrazů',
				s.sound ? 'se zvukem' : 'bez zvuku'
			].join(' · ')
	},

	video: {
		start: 'Hra začíná',
		now: 'teď',
		// Lock-screen notifications in the intro. Fake brands only (content/brands.json).
		notifications: [
			{
				app: 'Vapor',
				title: 'Nové přihlášení',
				text: 'Někdo se přihlásil k tvému účtu. Ověř se do 15 minut.'
			},
			{ app: 'ChatApp', title: '+420 7XX XXX 214', text: 'Ahoj, tady máma 🙂 rozbil se mi mobil' },
			{ app: 'DPX', title: 'Zásilka', text: 'Zásilku nelze doručit. Doplňte adresu.' },
			{ app: 'Instaglam', title: 'instaglam.help', text: 'Tvůj účet bude do 24 h smazán.' },
			{ app: 'Bloxy', title: 'Bloxy Rewards', text: '10 000 Bloxbucks zdarma, jen dnes!' },
			{ app: 'Wearly', title: 'Objednávka', text: 'Kupující zaplatil. Potvrď platbu kartou.' },
			{ app: 'Disko', title: 'kuba_07', text: 'hej mrkni, jsi to ty na tý fotce? 😂' },
			{ app: 'KPB banka', title: 'Upozornění', text: 'Podezřelá platba 4 990 Kč. Zavolejte nám.' }
		]
	},

	quiz: {
		round: 'Kolo',
		of: 'z',
		answered: 'odpovědělo',
		reading: 'Čtení',
		secret: 'Tajné kolo',
		starting: 'Kvíz začíná',
		between: 'Další kolo',
		modifiers: {
			chaos: 'Chaos',
			fog: 'Mlha',
			streak: 'Série',
			flip: 'Převrat'
		} satisfies Record<Modifier, string>,
		/** What the class does in this round. */
		ask: {
			tapFlag: 'Klepni na podezřelé místo.',
			liveChat: 'Vyber odpověď.',
			var: 'Zastav ve správnou chvíli.',
			domain: 'Jen jedna je pravá.',
			blitz: 'Falešná, nebo pravá?',
			bet: 'Vsaď body na odpověď.',
			team: 'Odpovídá celý tým.'
		} satisfies Record<RoundKind, string>,
		personalTitle: 'Každý má jinou zprávu.',
		taps: 'klepnutí',
		correct: 'správně',
		fake: 'Falešná',
		real: 'Pravá',
		trick: 'Trik',
		personalDoneHint: 'Výsledek má každý na mobilu.',
		teams: {
			red: 'Červení',
			blue: 'Modří',
			green: 'Zelení',
			yellow: 'Žlutí'
		} satisfies Record<TeamColor, string>,
		teamMembers: (n: number) => `${n} ${plural(n, 'hráč', 'hráči', 'hráčů')}`,
		leads: 'vede'
	},

	leaderboard: {
		title: 'Pořadí',
		teamsTitle: 'Týmy',
		flipTitle: 'Převrat',
		flipHint: 'Pořadí odspodu',
		empty: 'Zatím bez bodů',
		up: (n: number) => `o ${n} výš`,
		down: (n: number) => `o ${n} níž`
	},

	shop: {
		title: 'Obchod',
		hint: 'Nakupuje se na mobilu.',
		top: 'Pořadí'
	},

	paused: {
		title: 'Pauza',
		hint: 'Čas kola stojí.'
	},

	reveal: {
		messages: (n: number) => ({
			pre:
				n === 1 ? 'Během hry vám přišla' : n >= 2 && n <= 4 ? 'Během hry vám přišly' : 'Během hry vám přišlo',
			n: n.toLocaleString('cs-CZ'),
			post: `${plural(n, 'zpráva', 'zprávy', 'zpráv')}, ${n === 1 ? 'která nebyla' : 'které nebyly'} součástí kvízu.`
		}),
		countersTitle: 'Kolik z vás to udělalo',
		countersHidden: 'Při méně než 10 hráčích čísla neukazujeme.',
		statsTitle: 'Mimo hru',
		source: 'Zdroj',
		/** Source domain → publisher name shown under a stat. */
		publishers: {
			'policie.gov.cz': 'Policie ČR',
			'ceskenoviny.cz': 'ČTK',
			'ct24.ceskatelevize.cz': 'ČT24',
			'seznamzpravy.cz': 'Seznam Zprávy',
			'e15.cz': 'E15',
			'linkabezpeci.cz': 'Linka bezpečí',
			'nukib.gov.cz': 'NÚKIB'
		},
		teacherKicker: 'Učitelský účet',
		teacherFell: (n: number) => (n === 1 ? 'Podraz zabral 1×.' : `Podrazy zabraly ${n}×.`),
		pointsTitle: 'Body ztracené kvůli podrazům vracíme.',
		pointsClass: 'bodů pro třídu',
		pointsBonus: (n: number) => `+${n} za každý prokouknutý podraz`,
		podiumTitle: 'Konečné pořadí',
		heroesTitle: 'Bez jediného naletění',
		// nbsp keeps "Policii ČR" on one line
		brandLine: 'Preventivní program pro Policii\u00a0ČR',
		brandPhones: 'Podívejte se do mobilu.'
	},

	warm: {
		title: 'Pravidlo 3Z',
		numbersTitle: 'Kam volat',
		helpQr: 'Postup a kontakty',
		after: 'Když naletíte, řekněte to hned dospělému. Rychlá reakce může pomoct.'
	},

	ended: {
		title: 'Hodina skončila.',
		report: 'Report',
		newLesson: 'Nová hodina'
	},

	dock: {
		label: 'Ovládání hodiny',
		start: 'Spustit',
		toQuiz: 'Spustit kvíz',
		pause: 'Pauza',
		resume: 'Pokračovat',
		skip: 'Přeskočit kolo',
		revealNow: 'Ukončit kvíz',
		next: 'Další',
		toWarm: 'Závěr',
		end: 'Ukončit hodinu',
		fullscreen: 'Celá obrazovka',
		mute: 'Vypnout zvuk',
		unmute: 'Zapnout zvuk',
		help: 'Zkratky',
		quizLeft: 'do konce kvízu',
		status: {
			idle: 'Připojuji…',
			connecting: 'Připojuji…',
			connected: 'Připojeno',
			reconnecting: 'Obnovuji spojení…',
			disconnected: 'Bez spojení'
		}
	},

	confirm: {
		revealTitle: 'Ukončit kvíz teď?',
		revealBody: 'Zbylá kola se nehrají.',
		reveal: 'Ukončit kvíz',
		endTitle: 'Ukončit hodinu?',
		endBody: 'Hra se hráčům zavře. Report zůstane.',
		end: 'Ukončit',
		skipTitle: 'Přeskočit kolo?',
		skip: 'Přeskočit',
		cancel: 'Zpět'
	},

	errors: {
		paused: 'Hra je pozastavená.',
		wrongPhase: 'Teď to nejde.',
		rateLimited: 'Zkuste to za chvíli.',
		kick: 'Hráče se nepodařilo odebrat.',
		generic: 'Nepovedlo se. Zkuste to znovu.',
		quizIdle: 'Kvíz běží sám. Pozastavíte ho klávesou P.'
	},

	shortcuts: {
		title: 'Klávesové zkratky',
		items: [
			{ keys: ['Mezerník', '→'], label: 'Další krok' },
			{ keys: ['←'], label: 'Krok zpět (odhalení)' },
			{ keys: ['P'], label: 'Pauza' },
			{ keys: ['S'], label: 'Přeskočit kolo' },
			{ keys: ['R'], label: 'Ukončit kvíz' },
			{ keys: ['F'], label: 'Celá obrazovka' },
			{ keys: ['M'], label: 'Zvuk' },
			{ keys: ['Esc'], label: 'Zavřít' }
		],
		close: 'Zavřít'
	},

	report: {
		pageTitle: 'Report z hodiny',
		title: 'Report z hodiny',
		lessonCode: 'Kód hry',
		playersLabel: 'Počet hráčů',
		date: 'Datum',
		triggersTitle: 'Triky, které zabraly',
		triggersHint: 'Podíl žáků, na které trik aspoň jednou zabral. Zaokrouhleno na 10 %.',
		actionsTitle: 'Co nejčastěji udělali',
		noData: 'nedostatek dat',
		smallClass: 'Ve třídě bylo méně než 10 hráčů. Report proto ukazuje jen pořadí, bez čísel.',
		recommendation: 'Doporučení',
		helpTitle: 'Žádost o pomoc',
		helpYes: 'Ano. Někdo ze třídy během hodiny anonymně stiskl tlačítko pomoci.',
		helpYesHint: 'Řekněte žákům, že se mohou ozvat vám nebo Lince bezpečí na 116 111.',
		helpNo: 'Ne. Tlačítko pomoci nikdo nestiskl.',
		numbersTitle: 'Kam volat',
		keep: 'Server report po konci hodiny smaže. Pokud ho chcete mít, vytiskněte si ho.',
		print: 'Vytisknout',
		back: 'Zpět na projektor',
		loading: 'Načítám report…',
		notFinished: {
			title: 'Hodina ještě běží.',
			body: 'Report bude k dispozici po ukončení hodiny.',
			retry: 'Zkusit znovu'
		},
		notFound: {
			title: 'Report už není k dispozici.',
			body: 'Server reporty po konci hodiny maže.'
		},
		badToken: {
			title: 'Report otevřete v okně, ve kterém jste hodinu založili.',
			body: 'Klíč k hodině je uložený jen tam.'
		},
		error: {
			title: 'Report se nepodařilo načíst.',
			body: 'Zkontrolujte připojení a zkuste to znovu.',
			retry: 'Zkusit znovu'
		}
	}
};
