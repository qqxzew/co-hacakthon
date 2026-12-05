/**
 * /kontrola: the AI message check. Kids are sent here from the reveal, so it speaks "ty" (like the AI's
 * own findings). Never use "bezpečné/bezpečná" in anything that describes a result. See web/COPY.md.
 */
import type { CheckFinding } from '$lib/api/types';

export const check = {
	meta: {
		title: 'Kontrola zprávy · Hodina s háčkem',
		description:
			'Vlož text nebo snímek podezřelé zprávy. AI označí věty, které na tebe tlačí, a napíše, jak je ověřit.'
	},
	hero: {
		title: 'Kontrola zprávy',
		lead: 'Vlož text nebo snímek obrazovky. AI označí věty, které na tebe tlačí, a napíše, jak si je ověřit.'
	},
	privacy: 'Snímek zpracujeme jen v paměti a hned ho zahodíme.',
	input: {
		textLabel: 'Text zprávy',
		textPlaceholder: 'Vlož text zprávy',
		counter: (n: number, max: number) => `${n} / ${max}`,
		imageLabel: 'Snímek obrazovky',
		drop: 'Můžeš ho sem i přetáhnout nebo vložit přes Ctrl+V.',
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
				text: 'Ahoj, zítřejší trénink začíná až v 17:00, hala je do půl páté zavřená. Vezměte si láhev s vodou. Díky, trenér'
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
			note: 'do 26 let, nonstop, anonymně, i chat'
		},
		police: { number: '158', tel: '158', label: 'Policie ČR', note: '' },
		more: 'Další postup'
	},
	result: {
		messageTitle: 'Zpráva',
		messageFromImage: 'Text ze snímku',
		findingsTitle: 'Nalezené triky',
		quote: 'Věta',
		trick: 'Trik',
		verify: 'Jak ověřit',
		article: 'Článek o tomto triku',
		noneTitle: 'Žádný známý trik jsme nenašli',
		noneText:
			'Zpráva přesto může být podvod. Pokud po tobě něco chce, třeba kód, peníze nebo kliknutí, ověř si to jinou cestou: zavolej na číslo, které znáš, nebo otevři appku sám.',
		disclaimer: 'Odpovídá AI, může se mýlit.',
		again: 'Zkontrolovat jinou zprávu',
		nextTitle: 'Co dělat',
		next: [
			'Na nic ve zprávě neklikej a nic neposílej. Ověř si to jinou cestou, třeba v appce nebo na čísle, které znáš.',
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
		lead: 'AI odpovídá jen z článků na tomto webu. Nepiš sem osobní údaje.',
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
			generic: 'Odpověď se nepodařila.'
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
			text: 'Projdi zprávu podle seznamu. Pokud sedí aspoň jeden bod, ověř si ji jinou cestou.'
		},
		network: { title: 'Nepodařilo se spojit se serverem', text: 'Zkontroluj připojení a zkus to znovu.' },
		invalid: { title: 'Chybí zpráva', text: 'Vlož text nebo přidej snímek.' },
		generic: { title: 'Kontrola se nepodařila', text: 'Zkus to znovu.' },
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
		'„Banka“, „úřad“ nebo „policie“ chce, abys jednal hned, třeba „Účet může být zmrazen“ nebo „Nikomu nevolejte“.',
		'Chce zaplatit předem.'
	],
	rule3z: 'Zastav – Zavěs – Zkontroluj. Ověř si to jinou cestou, než kterou zpráva přišla.'
};
