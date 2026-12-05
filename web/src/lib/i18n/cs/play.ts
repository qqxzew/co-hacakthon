/**
 * The kid's phone (/play). Game UI labels, casual "ty", no lessons during the game (see web/COPY.md).
 * Stealth: nothing here may hint at the hidden probes before the reveal.
 */
import type {
	ChestItem,
	Emoji,
	Modifier,
	RoundKind,
	RoundResult,
	ShopItemId,
	TeamColor
} from '$lib/api/types';

/** Czech plural: 1 zpráva, 2–4 zprávy, 5+ zpráv. */
export function plural(n: number, one: string, few: string, many: string): string {
	const a = Math.abs(n);
	if (a === 1) return one;
	if (a >= 2 && a <= 4) return few;
	return many;
}

type Chest<K extends ChestItem['item']> = Extract<ChestItem, { item: K }>;

export const play = {
	entry: {
		title: 'Kód hry',
		hint: 'Najdeš ho na plátně.',
		go: 'Hrát',
		checking: 'Hledám hru…',
		ariaInput: 'Kód hry',
		errors: {
			badChar: 'Tenhle znak v kódu není.',
			notFound: 'Hra s tímhle kódem neexistuje.',
			ended: 'Tahle hra už skončila.',
			network: 'Bez spojení. Zkus to znovu.'
		}
	},

	teacherBadge: 'Učitel',

	fatal: {
		roomNotFound: { title: 'Hra nenalezena', body: 'Zkontroluj kód na plátně.' },
		roomEnded: { title: 'Hra skončila', body: '' },
		notAccepting: { title: 'Hra už běží', body: 'Noví hráči se nemůžou přidat.' },
		kicked: { title: 'Jsi mimo hru', body: 'Učitel tě odebral.' },
		badToken: {
			title: 'Učitelský QR kód neplatí',
			body: 'Naskenujte QR kód z plátna znovu, nebo se připojte kódem hry.'
		},
		error: { title: 'Nepovedlo se připojit', body: '' },
		retry: 'Zkusit znovu',
		otherCode: 'Jiný kód'
	},

	onboarding: {
		steps: ['Přezdívka', 'Postavička', 'Světy', 'Pravidlo'],
		stepOf: (i: number, n: number) => `Krok ${i} z${n >= 2 && n <= 4 ? 'e' : ''} ${n}`,
		back: 'Zpět',
		nick: {
			eyebrow: 'Přezdívka',
			reroll: 'Jiná',
			rerollsLeft: (n: number) => (n > 0 ? `${n}×` : '0×'),
			next: 'Beru'
		},
		avatar: {
			eyebrow: 'Postavička',
			skins: 'Postavičky',
			animals: 'Zvířata',
			photo: 'Nahrát vlastní fotku',
			uploading: 'Nahrávám…',
			uploadFailed: 'Nahrání selhalo. Máš základní postavičku.',
			next: 'Hotovo'
		},
		worlds: {
			title: 'Vyber svoje světy',
			hint: 'Aspoň jeden.',
			next: 'Dál',
			picked: (n: number) => `${n} ${plural(n, 'svět', 'světy', 'světů')}`
		},
		rules: {
			eyebrow: 'Pravidlo hry',
			// Only when the server sends no rules. Data facts (nothing stored) live on /pro-skoly#zpracovani.
			fallback: 'Nikomu nevěř. Ve hře můžou být podrazy. Nic se doopravdy nikam neposílá.',
			go: 'Jdu do toho'
		}
	},

	lobby: {
		ready: 'Jsi ve hře',
		waiting: 'Čekáme na start',
		players: (n: number) => `${n} ${plural(n, 'hráč', 'hráči', 'hráčů')}`,
		fictionalNote:
			'Ve hře používáme vymyšlené aplikace (Instaglam, Wearly, Disko…) — podvod poznáš podle toho, že adresa nesedí s názvem aplikace.',
		react: 'Reakce na plátno',
		video: 'Koukej na plátno',
		getReady: 'První kolo za chvilku'
	},

	emoji: ['😂', '💀', '🤨', '🔥'] satisfies Emoji[],
	emojiLabels: { '😂': 'smích', '💀': 'mrtvej', '🤨': 'podezřelé', '🔥': 'oheň' } satisfies Record<
		Emoji,
		string
	>,

	round: {
		of: (i: number, n: number) => `${i}/${n}`,
		secret: 'Tajné kolo',
		team: {
			red: 'Červený tým',
			blue: 'Modrý tým',
			green: 'Zelený tým',
			yellow: 'Žlutý tým'
		} satisfies Record<TeamColor, string>,
		instructions: {
			tapFlag: 'Najdi háček',
			liveChat: 'Odpověz',
			var: 'Klepni, kde to utneš',
			domain: 'Vyber pravou adresu',
			blitz: 'Fake, nebo v pohodě',
			bet: 'Vyber a vsaď',
			team: 'Hlasuj s týmem'
		} satisfies Record<RoundKind, string>,
		reading: 'Čti…',
		submit: 'Odevzdat',
		sent: 'Odesláno · jde změnit',
		sentFinal: 'Odesláno',
		waitResult: 'Čekáme na ostatní',
		sentWaiting: 'Odesláno · čekáme na ostatní',
		timeUp: 'Čas vypršel',
		verify: 'Ověřit',
		verifyCost: (s: number) => `−${s} s`,
		verifying: 'Ověřuju…',
		verifiedTitle: 'Skutečný odesílatel',
		ask: 'Zeptat se',
		askPending: 'Čekám na odpověď…',
		askNo: (nick: string, pts: number) => `${nick}: „To nejsem já.“ +${pts}`,
		askYes: (nick: string) => `${nick}: „Jo, to jsem já.“`,
		askNone: (nick: string) => `${nick}: bez odpovědi`,
		stop: 'STOP',
		locked: 'Zamčeno',
		lockedWhy: '3 chyby v řadě',
		fogHint: 'Klepni na rozmazaný text',
		fogging: 'Stírám…',
		blitz: {
			fake: 'Fake',
			ok: 'V pohodě',
			card: (i: number, n: number) => `${i}/${n}`,
			swipeHint: '← fake · v pohodě →',
			cardRole: 'karta',
			undo: 'Zpět'
		},
		modifiers: {
			chaos: 'Chaos',
			fog: 'Mlha',
			streak: 'Série',
			flip: 'Naruby'
		} satisfies Record<Modifier, string>,
		bet: {
			stake: 'Sázka',
			place: (p: number) => `Vsadit ${p} %`,
			pick: 'Vyber odpověď'
		}
	},

	chaos: [
		{ app: 'Zprávy', from: 'Máma', text: 'Dneska vyzvedáváš bráchu.' },
		{ app: 'Baterie', from: 'Slabá baterie', text: 'Zbývá 14 %.' },
		{ app: 'ChatApp', from: 'Třída 8.B', text: 'Kuba: posílá někdo úkol z matiky?' },
		{ app: 'Kalendář', from: 'Trénink', text: 'Dnes 17:00 · hala' },
		{ app: 'Počasí', from: 'Déšť od 15:00', text: '9 °C, vítr 20 km/h' },
		{ app: 'Zprávy', from: 'Tom', text: 'jdeš pak ven?' },
		{ app: 'Fotky', from: 'Úložiště skoro plné', text: 'Zbývá 1,2 GB.' }
	],

	result: {
		title: {
			correct: 'Správně',
			wrong: 'Vedle',
			timeout: 'Čas!'
		} satisfies Record<RoundResult, string>,
		rank: (n: number) => `${n}. místo`,
		points: (n: number) => `${n.toLocaleString('cs-CZ')} ${plural(n, 'bod', 'body', 'bodů')}`,
		streak: (n: number) => `${n} v řadě`,
		where: 'Háček',
		yours: 'tvoje',
		right: 'správně',
		fake: 'fake',
		legit: 'pravá',
		teams: 'Týmy',
		leaderboard: 'Žebříček',
		flipped: 'Žebříček naruby',
		you: 'ty',
		chestCta: 'Otevřít truhlu',
		next: 'Další kolo'
	},

	chest: {
		title: 'Truhla',
		pick: 'Vyber jednu',
		continue: 'Pokračovat',
		label: (i: number) => `Truhla ${i}`,
		items: {
			coins: (i: Chest<'coins'>) => ({ big: `+${i.amount}`, line: 'bodů' }),
			x2: () => ({ big: '×2', line: 'Další správná odpověď za dvojnásobek.' }),
			shield: () => ({ big: 'Štít', line: 'Spolkne další chybu.' }),
			take: (i: Chest<'take'>) => ({ big: `+${i.amount}`, line: `Sebráno hráči ${i.fromNick}` }),
			swap: (i: Chest<'swap'>) => ({
				big: 'Swap',
				line: `Měníš si místo s hráčem ${i.withNick}`
			}),
			probe: () => ({ big: 'Bonus', line: 'Dorazí za chvilku.' })
		}
	},

	shop: {
		eyebrow: 'Přestávka',
		title: 'Obchod',
		buy: 'Koupit',
		bought: 'Máš',
		closes: 'Zavírá za',
		desc: {
			cheapVerify: 'Ověření stojí 1 s místo 3 s, do konce hry.',
			shield: 'Spolkne jednu chybu.',
			x2: 'Další správná odpověď za dvojnásobek.'
		} satisfies Record<ShopItemId, string>,
		inventory: 'Batoh',
		empty: 'Prázdný'
	},

	inventory: {
		shields: (n: number) => `${n}× štít`,
		x2: (n: number) => `${n}× ×2`,
		cheapVerify: 'levné ověření'
	},

	askIncoming: {
		title: (nick: string) => `${nick} se ptá`,
		question: 'Jsi to ty?',
		no: 'Ne, to nejsem já',
		yes: 'Jo, to jsem já',
		thanks: (n: number) => `+${n}`
	},

	probes: {
		close: 'Zavřít',
		sms: { app: 'Zprávy', now: 'teď' },
		smsKeypad: 'Ověřovací kód',
		confirm: 'Potvrdit',
		boost: { activate: 'Aktivovat boost' },
		support: { tag: 'Podpora', later: 'Teď ne' },
		risk: { pin: 'Zadej PIN', submit: 'Ověřit' },
		gift: {
			title: (nick: string) => `Dárek od hráče ${nick}`,
			accept: 'Přijmout',
			ask: 'Zeptat se',
			decline: 'Odmítnout'
		},
		crowd: { take: 'Vyzvednout bonus', left: 'Zbývá' },
		lag: {
			spinner: 'Obnovování připojení…',
			expired: (brand: string) => `Relace vypršela, přihlas se znovu přes ${brand}`,
			pin: 'Heslo nebo PIN',
			login: 'Přihlásit se',
			retrying: 'Připojuju znovu…',
			back: 'Připojeno'
		},
		afterTyped: 'Zpracovává se…',
		afterComply: 'Hotovo'
	},

	toasts: {
		locked: 'Zamčeno',
		paused: 'Pauza',
		notUnlocked: 'Nejdřív čti',
		roundOver: 'Čas vypršel',
		notEnough: 'Málo bodů',
		shopClosed: 'Obchod je zavřený',
		noRerolls: 'Další přezdívka už nejde',
		failed: 'Nepovedlo se, zkus znovu'
	},

	paused: {
		title: 'Pauza',
		body: 'Čas stojí.'
	},

	mute: 'Vypnout zvuk',

	wrapped: {
		label: 'Tvůj příběh ze hry',
		role: 'prezentace',
		next: 'Další',
		prev: 'Předchozí',
		intro: {
			// product.md §6: "Během hry vám přišlo N zpráv, které nebyly součástí kvízu." (personal form)
			pre: (n: number) => `Během hry ti ${plural(n, 'přišla', 'přišly', 'přišlo')}`,
			noun: (n: number) => plural(n, 'zpráva,', 'zprávy,', 'zpráv,'),
			post: (n: number) => `${plural(n, 'která nebyla', 'které nebyly', 'které nebyly')} součástí kvízu.`
		},
		chain: {
			eyebrow: 'Časová osa',
			title: 'Co ti přišlo',
			outcome: {
				fell: 'naletěl jsi',
				resisted: 'odolal jsi',
				verified: 'ověřil sis to',
				ignored: 'nechal jsi to být'
			}
		},
		trick: {
			eyebrow: 'Tvůj háček',
			share: (p: number) => `Zabírá na ${p}\u00a0% třídy`,
			shareLow: 'Zabírá na méně než 10\u00a0% třídy',
			hero: 'Na tebe nic nezabralo.'
		},
		lookalike: {
			eyebrow: 'Falešný spolužák',
			title: (orig: string) => `Tohle nepsal hráč ${orig}.`,
			real: 'spolužák',
			fake: 'kdo ti psal'
		},
		same: {
			title: (n: number) => `Stejný trik ${n >= 2 && n <= 4 ? 've' : 'v'}\u00a0${n} světech`
		},
		score: {
			eyebrow: 'Body',
			returned: (n: number) => plural(n, 'vrácený bod', 'vrácené body', 'vrácených bodů'),
			final: 'skóre',
			rank: 'místo',
			badges: 'Odznaky'
		},
		last: {
			title: 'Co dál',
			check: 'Zkontrolovat zprávu',
			help: 'Co dělat, když se to stalo',
			talk: 'Chci si promluvit',
			talkSub: 'Anonymně',
			footer: 'Hodina s háčkem · preventivní hodina Policie ČR'
		}
	},

	warm: {
		rule: ['Zastav.', 'Zavěs.', 'Zkontroluj.'],
		ruleHints: ['Nic hned neposílej.', 'Ukonči hovor nebo chat.', 'Zavolej na číslo, které znáš.'],
		numbers: 'Kam volat',
		talk: 'Chci si promluvit',
		replay: 'Můj příběh'
	},

	help: {
		title: 'Kam volat',
		body: 'Učitel uvidí jen to, že někdo chce pomoct, ne kdo.',
		first: 'Řekni to dospělému, kterému věříš.',
		quick: 'Rychlá reakce může pomoct.',
		back: 'Zpět'
	},

	ended: {
		title: 'Konec hodiny',
		check: 'Zkontrolovat zprávu',
		help: 'Pomoc',
		replay: 'Můj příběh'
	}
};
