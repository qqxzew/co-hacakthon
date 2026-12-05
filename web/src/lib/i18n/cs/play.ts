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

	connecting: 'Připojuju…',
	reconnecting: 'Spojení vypadlo, zkouším znovu…',
	teacherBadge: 'Učitel',

	fatal: {
		roomNotFound: { title: 'Hra nenalezena', body: 'Zkontroluj kód na plátně.' },
		roomEnded: { title: 'Hra skončila', body: '' },
		notAccepting: { title: 'Hra už běží', body: 'Noví hráči se už přidat nemůžou.' },
		kicked: { title: 'Jsi mimo hru', body: 'Učitel tě odebral.' },
		badToken: { title: 'Neplatný odkaz', body: 'Otevři učitelský odkaz znovu.' },
		error: { title: 'Nepovedlo se připojit', body: '' },
		retry: 'Zkusit znovu',
		otherCode: 'Jiný kód'
	},

	onboarding: {
		steps: ['Přezdívka', 'Postavička', 'Světy', 'Pravidlo'],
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
			eyebrow: 'Světy',
			hint: 'Aspoň jeden.',
			next: 'Dál',
			picked: (n: number) => `${n} ${plural(n, 'svět', 'světy', 'světů')}`
		},
		rules: {
			eyebrow: 'Pravidlo hry',
			fallback:
				'Nikomu nevěř. Ve hře můžou být podrazy. Nic skutečného neodchází a všechno se smaže na konci hodiny.',
			go: 'Jdu do toho'
		}
	},

	lobby: {
		ready: 'Jsi ve hře',
		waiting: 'Čekáme na start',
		players: (n: number) => `${n} ${plural(n, 'hráč', 'hráči', 'hráčů')} ve hře`,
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
			var: 'Klepni, kde zastavit',
			domain: 'Vyber pravou adresu',
			blitz: 'Fake, nebo v pohodě',
			bet: 'Vyber a vsaď',
			team: 'Hlasuj za tým'
		} satisfies Record<RoundKind, string>,
		reading: 'Čti…',
		sent: 'Odesláno · jde změnit',
		sentFinal: 'Odesláno',
		waitResult: 'Čekáme na ostatní',
		timeUp: 'Čas vypršel',
		verify: 'Ověřit',
		verifyCost: (s: number) => `−${s} s`,
		verifying: 'Ověřuju…',
		verifiedTitle: 'Skutečný odesílatel',
		ask: 'Zeptat se',
		askPending: 'Čekám na odpověď…',
		askNo: (nick: string, pts: number) => `${nick}: „To jsem neposílal.“ +${pts}`,
		askYes: (nick: string) => `${nick}: „Jo, to jsem byl já.“`,
		askNone: (nick: string) => `${nick} neodpověděl.`,
		stop: 'STOP',
		locked: 'Zamčeno',
		lockedWhy: '3 chyby v řadě',
		fogHint: 'Mlha · klepni na text',
		fogging: 'Stírám…',
		blitz: {
			fake: 'Fake',
			ok: 'V pohodě',
			card: (i: number, n: number) => `${i}/${n}`,
			swipeHint: '← fake · v pohodě →',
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
		{ app: 'Hudba', from: 'Nový singl', text: 'Tvoje oblíbená kapela vydala novou písničku.' },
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
			x2: () => ({ big: '×2', line: 'Další správná odpověď dvojnásobně.' }),
			shield: () => ({ big: 'Štít', line: 'Spolkne další chybu.' }),
			take: (i: Chest<'take'>) => ({ big: `+${i.amount}`, line: `Sebráno hráči ${i.fromNick}` }),
			swap: (i: Chest<'swap'>) => ({ big: 'Swap', line: `Místo s hráčem ${i.withNick}` }),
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
			cheapVerify: 'Ověření za 1 s místo 3 s. Do konce hry.',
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
		question: 'Posílal jsi mi tohle?',
		no: 'Ne, to jsem nebyl já',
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
			eyebrow: 'Dárek',
			title: (nick: string) => `${nick} ti poslal dárek`,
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
	unmute: 'Zapnout zvuk',

	wrapped: {
		label: 'Tvůj příběh ze hry',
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
			share: (p: number) => `Zabral na ${p} % třídy`,
			hero: 'Na tebe nic nezabralo.'
		},
		lookalike: {
			eyebrow: 'Falešný spolužák',
			title: (orig: string) => `Tohle nebyl ${orig}.`,
			real: 'spolužák',
			fake: 'kdo ti psal'
		},
		same: {
			eyebrow: 'Ve 3 světech',
			title: 'Jeden a ten samý trik'
		},
		score: {
			eyebrow: 'Body',
			returned: 'vrácené body',
			final: 'skóre',
			rank: 'místo',
			badges: 'Odznaky'
		},
		last: {
			title: 'Co dál',
			check: 'Zkontrolovat zprávu',
			help: 'Co dělat, když se to stalo',
			talk: 'Stalo se mi to / chci si promluvit',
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
		body: 'Učitel uvidí jen to, že někdo chce pomoct. Ne kdo.',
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
