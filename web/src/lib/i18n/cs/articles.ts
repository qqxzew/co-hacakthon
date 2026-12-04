/**
 * Portal content pages: /clanky, /clanky/[slug], /statistiky, /novinky.
 * Formal "vy", factual and short (see web/COPY.md). Article bodies come from the API.
 */
import type { Trigger } from '$lib/api/types';

/** Czech plural: 1 → one, 2–4 → few, 0 and 5+ → many. */
export function plural(n: number, one: string, few: string, many: string): string {
	if (n === 1) return one;
	if (n >= 2 && n <= 4) return few;
	return many;
}

/** "z" or "ze" before a number written in digits ("1 ze 2", "1 z 5"). */
function zOrZe(n: number): string {
	return [2, 3, 4, 6, 7, 12, 13, 14, 16, 17].includes(n) ? 'ze' : 'z';
}

export const articles = {
	newTab: '(otevře se v nové záložce)',

	index: {
		title: 'Články o podvodech · Hodina s háčkem',
		description:
			'Ukázky podvodných zpráv z her, bazarů, sociálních sítí a SMS. U každé je vysvětlení triku a postup, co dělat.',
		h1: 'Články',
		lead: 'Ke každému článku patří ukázková zpráva. Podezřelá místa v ní můžete nejdřív hledat sami.',
		note: 'Značky a jména ve zprávách jsou vymyšlené. Postupy podvodníků vycházejí z případů, které popsala Policie ČR a média.',
		filterLabel: 'Filtrovat podle oblasti',
		all: 'Vše',
		count: (n: number) => `${n} ${plural(n, 'článek', 'články', 'článků')}`,
		read: 'Číst článek',
		trick: 'Trik',
		empty: {
			title: 'V této oblasti zatím žádný článek není.',
			back: 'Zobrazit všechny články'
		},
		error: {
			title: 'Články se nepodařilo načíst.',
			text: 'Server teď neodpovídá. Zkuste to za chvíli znovu.',
			retry: 'Načíst znovu'
		},
		tricks: {
			title: 'Triky podvodníků',
			lead: 'Hra Hodina s háčkem pracuje se stejnými šesti triky a zaznamenává, na který z nich žák reaguje.',
			items: {
				urgency: 'Zpráva chce reakci hned, například „odkaz platí jen 15 minut“.',
				reward: 'Výhra, herní měna nebo peníze zdarma. Nejdřív se ale máte přihlásit nebo zaplatit.',
				authority: 'Píše banka, policie, kurýr nebo správce hry a vyžaduje okamžitý krok.',
				lossFear: 'Hrozí zablokování účtu, vrácení zásilky nebo smazání profilu.',
				friend: 'Píše známý člověk z nového čísla nebo z účtu, který má ve jméně jiné písmeno.',
				crowd: 'Zpráva tvrdí, že to už udělali ostatní, například „1 284 hráčů už bonus vybralo“.'
			} satisfies Record<Trigger, string>
		}
	},

	detail: {
		titleSuffix: ' · Články · Hodina s háčkem',
		breadcrumbLabel: 'Drobečková navigace',
		breadcrumb: 'Články',
		trick: 'Trik',
		updated: 'Aktualizováno',
		game: {
			title: 'Najděte háčky',
			intro: 'Označte v ukázce místa, která vám nesedí.',
			picked: (n: number) => (n === 0 ? 'Nic neoznačeno' : `Označeno: ${n}`),
			reveal: 'Ukázat háčky',
			retry: 'Zkusit znovu',
			linksNote: 'Odkazy v ukázce nikam nevedou.',
			result: (found: number, total: number) => `Našli jste ${found} ${zOrZe(total)} ${total}.`,
			missedHint: 'Přehlédnutá místa mají červený rámeček.',
			extra: (n: number) =>
				`${n} ${plural(n, 'označené místo je', 'označená místa jsou', 'označených míst je')} v pořádku.`,
			legendFound: 'nalezeno',
			legendMissed: 'přehlédnuto',
			legendExtra: 'v pořádku',
			flagsTitle: 'Háčky v této zprávě',
			flagFound: 'nalezeno',
			flagMissed: 'přehlédnuto',
			next: 'Proč to funguje'
		},
		why: 'Proč to funguje',
		what: 'Co dělat',
		ruleLabel: 'Obecné pravidlo',
		realCase: 'Skutečný případ',
		source: 'Zdroj',
		related: 'Další články',
		relatedSameWorld: 'stejná oblast',
		relatedSameTrick: 'stejný trik',
		allArticles: 'Všechny články',
		cta: {
			checkTitle: 'Kontrola zprávy',
			checkText:
				'Vložte text nebo snímek obrazovky. Kontrola označí podezřelá místa a poradí, jak zprávu ověřit.',
			checkBtn: 'Zkontrolovat zprávu',
			checkNote: 'Odpovídá AI, může se mýlit.',
			helpTitle: 'Po podvodu',
			helpText: 'Nic dalšího neplaťte a nic nemažte. Hned volejte banku. Dítě to má říct dospělému.',
			helpBtn: 'Celý postup'
		},
		notFound: {
			eyebrow: 'Chyba 404',
			title: 'Článek nebyl nalezen',
			text: 'Adresa může být chybná, nebo byl článek přejmenován či odstraněn.',
			back: 'Všechny články',
			check: 'Zkontrolovat zprávu',
			metaTitle: 'Článek nebyl nalezen · Hodina s háčkem'
		},
		failed: {
			eyebrow: 'Chyba serveru',
			title: 'Článek se nepodařilo načíst',
			text: 'Server teď neodpovídá. Zkuste to za chvíli znovu.',
			retry: 'Načíst znovu',
			back: 'Všechny články',
			metaTitle: 'Článek se nepodařilo načíst · Hodina s háčkem'
		}
	},

	stats: {
		title: 'Čísla a zdroje · Hodina s háčkem',
		description:
			'Počet kybernetických trestných činů v Česku, škody klientů bank a výsledky průzkumů. Každé číslo s odkazem na zdroj.',
		h1: 'Čísla a zdroje',
		lead: 'Údaje z policejní statistiky, od bank a z průzkumů. U každého čísla je odkaz na zdroj.',
		source: 'Zdroj',
		explain: {
			title: 'Jak čísla číst',
			text: 'Každý zdroj počítá něco jiného: policie registrované trestné činy, banky útoky na své klienty, průzkumy odpovědi dotázaných. Čísla proto nelze sčítat ani přímo porovnávat.'
		},
		unknown: {
			title: 'Údaje o dětech 13–15 let',
			value: 'neměří se',
			label: 'kolik dětí ve věku 13–15 let v Česku naletí podvodníkům',
			paras: [
				'Taková data nemá projekt E-Bezpečí, Linka bezpečí ani výzkum EU Kids Online.',
				'Učitel po Hodině s háčkem vidí souhrn za třídu: na které triky žáci reagovali a co nejčastěji udělali, například poslali kód z SMS. Souhrny z více tříd by mohly být prvním údajem tohoto druhu.'
			]
		},
		cta: {
			title: 'Hodina ve vaší třídě',
			text: 'Hodina trvá 45 minut. Žáci se připojí z vlastních telefonů bez registrace.',
			btn: 'Začít hodinu',
			news: 'Novinky z médií a od policie'
		},
		empty: 'Čísla zatím nejsou k dispozici.',
		error: {
			title: 'Čísla se nepodařilo načíst.',
			text: 'Server teď neodpovídá. Zkuste to za chvíli znovu.',
			retry: 'Načíst znovu'
		}
	},

	news: {
		title: 'Novinky o podvodech · Hodina s háčkem',
		description: 'Zprávy o podvodech z českých médií a od Policie ČR. Krátké shrnutí a odkaz na celý článek.',
		h1: 'Novinky',
		lead: 'Zprávy o podvodech z českých médií a od Policie ČR. Shrnutí obsahuje jen údaje uvedené ve zdroji.',
		readAt: 'Celý článek:',
		worldLink: (world: string) => `Články: ${world}`,
		empty: 'Zatím zde nejsou žádné novinky.',
		error: {
			title: 'Novinky se nepodařilo načíst.',
			text: 'Server teď neodpovídá. Zkuste to za chvíli znovu.',
			retry: 'Načíst znovu'
		}
	}
};
