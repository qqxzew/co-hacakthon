/**
 * /kontrola: the AI message check. Kids are sent here from the reveal, so it speaks "ty" (like the AI's
 * own findings). Never use "bezpečné/bezpečná" in anything that describes a result. See web/COPY.md.
 */
import type { CheckFinding } from '$lib/api/types';

export const check = {
	meta: {
		title: 'Kontrola zprávy · Hodina s háčkem',
		description: 'AI označí v podezřelé zprávě triky podvodníků a napíše, jak si zprávu ověřit.'
	},
	hero: {
		title: 'Kontrola zprávy',
		lead: 'Vlož text nebo snímek obrazovky. AI označí podezřelé věty, třeba žádost o kód nebo cizí odkaz, a napíše, jak si zprávu ověřit.'
	},
	/** The model operator logs requests (CLAUDE.md rule 11): say so where kids paste, once. */
	notice: {
		text: 'Zprávu čte jazykový model a jeho provozovatel dotazy zaznamenává. Nevkládej jména, čísla účtů ani hesla.',
		link: 'Podmínky zpracování'
	},
	input: {
		composerLabel: 'Zpráva ke kontrole',
		textLabel: 'Text zprávy',
		textPlaceholder: 'Vlož sem celou zprávu i s odkazy',
		counter: (n: number, max: number) => `${n} / ${max}`,
		imageLabel: 'Snímek obrazovky',
		drop: 'Snímek sem můžeš i přetáhnout nebo vložit přes Ctrl+V.',
		pick: 'Vybrat snímek',
		dropActive: 'Pusť obrázek sem',
		limits: 'PNG nebo JPEG, nejvýš 5 MB',
		remove: 'Odebrat',
		preview: 'Náhled snímku',
		submit: 'Zkontrolovat',
		submitting: 'Kontroluji…',
		samplesTitle: 'Ukázky',
		samples: [
			{
				label: 'Kupující z bazaru',
				text: 'Dobrý den, mikinu jsem už zaplatila přes DPX, kurýr si ji zítra vyzvedne. Platbu přijmete tady: wearly-pay.com/prijem-platby Pro přijetí peněz zadejte číslo karty a kód z SMS. Je potřeba to potvrdit do 30 minut, jinak se platba vrátí.'
			},
			{
				label: 'Zpráva od trenéra',
				text: 'Ahoj, zítra je trénink až od 17:00, hala je do půl páté zavřená. Vemte si pití. Trenér'
			}
		]
	},
	loading: {
		text: 'Kontroluji zprávu…',
		image: 'Čtu text ze snímku…'
	},
	help: {
		title: 'Může jít o vydírání nebo nátlak',
		text: 'Neodpovídej, nic neplať, nic nemaž, řekni to dospělému.',
		linka: {
			number: '116 111',
			tel: '116111',
			label: 'Linka bezpečí',
			note: 'do 26 let, telefon zdarma a nonstop, chat denně 9–13 a 15–19 h'
		},
		police: { number: '158', tel: '158', label: 'Policie ČR', note: '' },
		more: 'Když ti někdo vyhrožuje'
	},
	result: {
		messageTitle: 'Zpráva',
		messageFromImage: 'Text ze snímku',
		findingsTitle: 'Nalezené triky',
		quote: 'Věta',
		markLabel: (n: number) => `trik ${n}`,
		trick: 'Trik',
		verify: 'Jak ověřit',
		article: 'Článek o tomto triku',
		noneTitle: 'AI ve zprávě nenašla žádný známý trik',
		noneText:
			'I tak to může být podvod. Pokud zpráva po tobě něco chce, ověř si to u odesílatele jinou cestou.',
		disclaimer: 'Odpovídá AI, může se mýlit.',
		again: 'Zkontrolovat jinou zprávu',
		nextTitle: 'Co dělat',
		next: [
			'Na odkaz neklikej a nic neposílej. Otevři appku sám nebo zavolej odesílateli na číslo, které znáš.',
			'Pokud už jsi zadal kód nebo číslo karty, řekni to dospělému a zavolejte do banky.'
		],
		helpLink: 'Postup, když už se to stalo'
	},
	tricks: {
		urgency: 'Spěch',
		reward: 'Odměna',
		authority: 'Autorita',
		lossFear: 'Strach ze ztráty',
		friend: 'Kamarád',
		crowd: 'Dav',
		link: 'Odkaz mimo appku',
		codeRequest: 'Žádost o kód',
		offPlatform: 'Přesun do jiné appky',
		other: 'Jiný trik'
	} satisfies Record<CheckFinding['trick'], string>,
	chat: {
		title: 'Otázky ke zprávě',
		lead: 'AI odpovídá z článků na tomto webu.',
		suggestions: [
			'Co když jsem na odkaz už klikl?',
			'Jak to mám ověřit?',
			'Komu to mám nahlásit?',
			'Mám to říct rodičům?'
		],
		suggestionsLabel: 'Časté otázky',
		inputLabel: 'Otázka',
		placeholder: 'Napiš otázku',
		send: 'Poslat',
		stop: 'Zastavit',
		stopped: 'Zastaveno',
		you: 'Ty',
		ai: 'AI',
		sources: 'Zdroje',
		retry: 'Zkusit znovu',
		errors: {
			aiUnavailable: 'AI teď neodpovídá. Zkus to později.',
			rateLimited: 'Příliš mnoho otázek za sebou. Zkus to za chvíli.',
			network: 'Nepodařilo se spojit se serverem.',
			generic: 'Odpověď se nepodařilo načíst.'
		}
	},
	errors: {
		tooLarge: { title: 'Obrázek je větší než 5 MB', text: 'Ořízni snímek jen na zprávu, nebo vlož text.' },
		unsupported: { title: 'Nepodporovaný formát', text: 'Pošli snímek ve formátu PNG nebo JPEG.' },
		rateLimited: {
			title: 'Příliš mnoho kontrol za sebou',
			text: (s: number | null) => (s ? `Zkus to znovu za ${s} s.` : 'Zkus to znovu za chvíli.')
		},
		aiUnavailable: {
			title: 'Kontrola pomocí AI teď nefunguje',
			text: 'Projdi zprávu podle seznamu.'
		},
		network: { title: 'Nepodařilo se spojit se serverem', text: 'Zkontroluj připojení k internetu.' },
		invalid: { title: 'Chybí zpráva', text: 'Vlož text nebo přidej snímek.' },
		generic: { title: 'Kontrola se nepodařila', text: 'Server vrátil chybu.' },
		retry: 'Zkusit znovu'
	},
	/** Red flags from docs/research.md, for the fallback when the AI is down. */
	redFlags: [
		'Spěchá: odpočet, „do 30 minut“, „hned“.',
		'Chce kód z SMS, hlavně s větou „nikomu nesdělujte“.',
		'Odkaz vede jinam než do appky nebo na adresu, kterou znáš.',
		'Chce, abys pokračoval v jiné appce nebo chatu.',
		'Slibuje výhru, věci zdarma nebo snadný výdělek.',
		'Píše z nového čísla nebo z přezdívky, která se liší o písmeno.',
		'„Banka“ nebo „policie“ tě straší a chce, abys nikomu nic neříkal, třeba „Účet může být zmrazen“ nebo „Nikomu nevolejte“.',
		'Chce, abys zaplatil předem a zboží dostal až potom.'
	],
	rule3z:
		'Pokud sedí aspoň jeden bod, ověř si zprávu jinou cestou, než kterou přišla. Zastav – Zavěs – Zkontroluj.'
};
