import type { ChainOutcome, ProbeKind, RoundKind, Trigger, World } from '$lib/api/types';

export const common = {
	brand: 'Hodina s háčkem',
	brandShort: 'Háček',
	police: 'Policie ČR',
	worlds: {
		gaming: 'Hry',
		marketplace: 'Bazar',
		social: 'Sociální sítě',
		family: 'Rodina',
		easyMoney: 'Rychlý výdělek',
		// Non-breaking hyphen: "e-" must not end a line.
		sms: 'SMS a e\u2011maily'
	} satisfies Record<World, string>,
	worldHints: {
		gaming: 'skiny zdarma a výměny',
		marketplace: 'kupující „už zaplatil“',
		social: 'hlasování za třídu',
		family: '„Ahoj mami, nové číslo“',
		easyMoney: 'brigáda z mobilu',
		sms: 'balík, clo, banka, policie'
	} satisfies Record<World, string>,
	triggers: {
		urgency: 'Spěch',
		reward: 'Odměna',
		authority: 'Autorita',
		lossFear: 'Strach ze ztráty',
		friend: 'Kamarád',
		crowd: 'Dav'
	} satisfies Record<Trigger, string>,
	roundKinds: {
		tapFlag: 'Najdi háček',
		liveChat: 'Živý chat',
		var: 'VAR',
		domain: 'Pravá adresa',
		blitz: 'Blesk',
		bet: 'Sázka',
		team: 'Týmovka'
	} satisfies Record<RoundKind, string>,
	probeKinds: {
		photoUpload: 'Nahrání fotky',
		smsCode: 'Kód z SMS',
		boost: 'Boost',
		supportRestore: 'Falešná podpora',
		accountRisk: 'Ohrožený účet',
		gift: 'Dárek od „spolužáka“',
		crowdBonus: 'Bonus pro všechny',
		lag: 'Výpadek'
	} satisfies Record<ProbeKind, string>,
	outcomes: {
		fell: 'Naletěl jsi',
		resisted: 'Odolal jsi',
		verified: 'Ověřil sis to',
		ignored: 'Nechal jsi to být'
	} satisfies Record<ChainOutcome, string>,
	help: {
		police: { number: '158', label: 'Policie ČR' },
		emergency: { number: '112', label: 'Tísňová linka' },
		linka: {
			number: '116 111',
			label: 'Linka bezpečí',
			note: 'pro děti a studenty do 26 let, telefon nonstop'
		},
		bilyKruh: { number: '116 006', label: 'Bílý kruh bezpečí', note: 'pomoc obětem trestných činů' }
	},
	rule3z: ['Zastav', 'Zavěs', 'Zkontroluj'],
	connection: {
		connecting: 'Připojuju…',
		reconnecting: 'Spojení vypadlo, připojuju znovu…',
		disconnected: 'Bez spojení'
	},
	paused: 'Pauza',
	pausedHint: 'Učitel hru pozastavil.'
};
