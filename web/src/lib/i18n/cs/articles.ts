/**
 * Portal content pages: /clanky, /clanky/[slug], /statistiky, /novinky (see web/COPY.md).
 * Register per page: the article pages use "ty", because the article bodies from the API address the
 * pupil; /statistiky and /novinky are for teachers and parents and use formal "vy".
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

/** Outage text for the "ty" pages (/clanky, /clanky/[slug] and their error page). */
const downTy = 'Server teď neodpovídá. Zkus to za chvíli znovu.';
/** Outage text for the "vy" pages (/statistiky, /novinky). */
const downVy = 'Server teď neodpovídá. Zkuste to za chvíli znovu.';

export const articles = {
	newTab: '(otevře se v nové záložce)',

	/** /clanky ("ty") */
	index: {
		title: 'Články o podvodech · Hodina s háčkem',
		description:
			'Ukázky podvodných zpráv z her, bazarů, sociálních sítí a SMS. U každé je vysvětlení triku a postup, co dělat.',
		h1: 'Články',
		lead: 'U každého článku je ukázková zpráva. Než si zobrazíš řešení, zkus v ní najít, co nesedí.',
		note: 'Značky a jména ve zprávách jsou vymyšlené. Postupy podvodníků jsou ze skutečných případů, které popsala Policie ČR a média.',
		filterLabel: 'Oblasti',
		all: 'Vše',
		read: 'Číst článek',
		trick: 'Trik',
		empty: {
			title: 'V této oblasti zatím žádný článek není.',
			back: 'Všechny články'
		},
		error: {
			title: 'Články se nepodařilo načíst.',
			text: downTy,
			retry: 'Načíst znovu'
		},
		tricks: {
			title: 'Triky podvodníků',
			lead: 'Každý článek ukazuje jeden z těchto šesti triků.',
			items: {
				urgency: 'Zpráva ti dává na odpověď málo času, například „odkaz platí jen 15 minut“.',
				reward:
					'Slibuje výhru nebo herní měnu zdarma. Prý ji dostaneš, až se přihlásíš přes odkaz nebo zaplatíš poplatek.',
				authority: 'Zpráva se tváří, že ji posílá banka, policie, kurýr nebo správce hry.',
				lossFear: 'Zpráva vyhrožuje, že ti zablokují účet nebo vrátí zásilku, když hned nezareaguješ.',
				friend:
					'Píše „kamarád“ nebo „táta“ z nového čísla, nebo z účtu, který se od pravého liší jedním písmenem.',
				crowd: 'Zpráva tvrdí, že to už udělali ostatní, například „1 284 hráčů už bonus vybralo“.'
			} satisfies Record<Trigger, string>
		}
	},

	/** /clanky/[slug] ("ty") */
	detail: {
		titleSuffix: ' · Články · Hodina s háčkem',
		breadcrumbLabel: 'Drobečková navigace',
		breadcrumb: 'Články',
		updated: 'Aktualizováno',
		game: {
			title: 'Najdi háčky',
			intro: 'Označ v ukázce místa, která ti nesedí. Odkazy nikam nevedou.',
			picked: (n: number) => (n === 0 ? 'Nic neoznačeno' : `Označeno: ${n}`),
			reveal: 'Ukázat háčky',
			retry: 'Zkusit znovu',
			result: (found: number, total: number) => `Nalezeno ${found} ${zOrZe(total)} ${total}.`,
			extra: (n: number) =>
				`Na ${n} ${plural(n, 'označeném místě', 'označených místech', 'označených místech')} háček není.`,
			legendFound: 'nalezeno',
			legendMissed: 'přehlédnuto',
			legendExtra: 'bez háčku',
			flagsTitle: 'Háčky v této zprávě',
			flagFound: 'nalezeno',
			flagMissed: 'přehlédnuto',
			next: 'Proč to funguje'
		},
		why: 'Proč to funguje',
		what: 'Co dělat',
		realCase: 'Skutečný případ',
		source: 'Zdroj',
		related: 'Další články',
		allArticles: 'Všechny články',
		cta: {
			checkTitle: 'Kontrola zprávy',
			checkText:
				'Vlož text nebo snímek obrazovky. Kontrola označí podezřelá místa a napíše, jak zprávu ověřit.',
			checkBtn: 'Zkontrolovat zprávu',
			helpTitle: 'Pomoc při podvodu',
			helpText: 'Kam volat a co udělat hned po podvodu.',
			helpBtn: 'Celý postup'
		},
		notFound: {
			title: 'Článek tu není',
			text: 'V adrese je možná překlep, nebo článek už neexistuje.',
			back: 'Všechny články',
			check: 'Zkontrolovat zprávu',
			metaTitle: 'Článek nebyl nalezen · Hodina s háčkem'
		},
		failed: {
			title: 'Článek se nepodařilo načíst',
			text: downTy,
			retry: 'Načíst znovu',
			back: 'Všechny články',
			metaTitle: 'Článek se nepodařilo načíst · Hodina s háčkem'
		}
	},

	/** /statistiky ("vy") */
	stats: {
		title: 'Čísla a zdroje · Hodina s háčkem',
		description:
			'Počet kybernetických trestných činů v Česku, škody klientů bank a výsledky průzkumů. Každé číslo s odkazem na zdroj.',
		h1: 'Čísla a zdroje',
		source: 'Zdroj',
		explain: {
			title: 'Jak čísla číst',
			text: 'Policie počítá registrované trestné činy, banky útoky na své klienty a průzkumy odpovědi dotázaných. Čísla proto nejde sčítat ani mezi sebou porovnávat.',
			kids: 'Kolik dětí ve věku 13–15 let v Česku podvodníkům naletí, zatím nikdo neměří. Údaje o tom neuvádí E-Bezpečí, Linka bezpečí ani výzkum EU Kids Online.'
		},
		cta: {
			title: 'Hodina ve vaší třídě',
			text: 'Hodina trvá 45 minut. Žáci hrají na svých telefonech.',
			btn: 'Začít hodinu',
			news: 'Novinky z médií a od policie'
		},
		empty: 'Čísla zatím nejsou k dispozici.',
		error: {
			title: 'Čísla se nepodařilo načíst.',
			text: downVy,
			retry: 'Načíst znovu'
		}
	},

	/** /novinky ("vy") */
	news: {
		title: 'Novinky o podvodech · Hodina s háčkem',
		description: 'Zprávy o podvodech z českých médií a od Policie ČR. Krátké shrnutí a odkaz na celý článek.',
		h1: 'Novinky',
		lead: 'Zprávy o podvodech z českých médií a od Policie ČR. Shrnutí obsahují jen údaje z uvedeného článku.',
		readAt: 'Celý článek:',
		worldLink: (world: string) => `Články v oblasti ${world}`,
		empty: 'Zatím tu nejsou žádné novinky.',
		error: {
			title: 'Novinky se nepodařilo načíst.',
			text: downVy,
			retry: 'Načíst znovu'
		}
	}
};
