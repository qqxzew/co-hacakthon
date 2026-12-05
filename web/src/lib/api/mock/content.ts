/**
 * Mock portal content. The first article and the stats are contract fixtures; the extra articles reuse
 * fixture scenarios so /clanky can be built against a realistic list. Extras have no `realCase`
 * (we don't invent cases or sources). Real content comes from the API once it is seeded.
 */
import type { Article, Scenario, Stat } from '../types';
import { fixture } from './fixtures';

const UPDATED = '2026-12-04T20:30:00.000Z';

function extra(a: Omit<Article, 'updatedAt' | 'realCase' | 'example'> & { example: string }): Article {
	return { ...a, example: fixture<Scenario>(a.example), realCase: null, updatedAt: UPDATED };
}

export function mockArticles(): Article[] {
	return [
		fixture<Article>('article'),
		extra({
			slug: 'giveaway-10000-bloxbucks',
			world: 'gaming',
			title: '„Byl jsi vybrán do giveaway“',
			lead: 'Notifikace slibuje 10 000 herní měny zdarma. Stačí se přihlásit. Jenže přihlašovací stránka patří někomu jinému.',
			trick: 'reward',
			example: 'scenario-bloxy-giveaway',
			flagZoneIds: ['blx-z2', 'blx-z3', 'blx-z4'],
			whyItWorks: [
				'Výhra zdarma vypne opatrnost. Kdo by nechtěl něco zadarmo?',
				'Odpočet „platí jen 10 minut“ tlačí, abys nepřemýšlel.',
				'Adresa free-bloxbucks.net zní skoro oficiálně.'
			],
			whatToDo: [
				'Do hry se přihlašuj jen přes appku nebo adresu, kterou znáš. Nikdy přes odkaz ze zprávy.',
				'Skutečná hra ti měnu nedá za to, že zadáš heslo na cizí stránce.',
				'Když už jsi heslo zadal: hned ho změň, zapni dvoufázové ověření a řekni to dospělému.'
			]
		}),
		extra({
			slug: 'turnaj-od-spoluzaka',
			world: 'gaming',
			title: '„Chybí nám pátej do turnaje“',
			lead: 'Píše ti spolužák, že shání hráče do turnaje o peníze. Registrace jde jen přes odkaz. Podívej se pořádně na jeho jméno.',
			trick: 'friend',
			example: 'scenario-vapor-tournament',
			flagZoneIds: ['z3', 'z4', 'z5'],
			whyItWorks: [
				'Jméno vypadá jako tvůj kamarád. Liší se jen jedním písmenkem.',
				'Kamarádovi věříš víc než cizímu, a to podvodník ví.',
				'„Kapitán to chce do 10 minut“ ti nedá čas se zeptat.'
			],
			whatToDo: [
				'Zeptej se kamaráda jinou cestou: ve škole, telefonem, v jiné appce.',
				'Přihlašovací stránka hry má vždy adresu hry, ne vapor-login.net.',
				'Kód ani heslo nikomu neposílej, ani kamarádovi.'
			]
		}),
		extra({
			slug: 'ahoj-mami-nove-cislo',
			world: 'family',
			title: '„Ahoj, tady máma. Tohle je moje nové číslo“',
			lead: 'Z neznámého čísla píše „máma“, že jí nejde bankovnictví, a chce fotku karty. Zavolat jí prý nemůžeš.',
			trick: 'friend',
			example: 'scenario-family-newnumber',
			flagZoneIds: ['z1', 'z3', 'z4'],
			whyItWorks: [
				'Mámě chceš pomoct, hlavně když spěchá.',
				'„Nové číslo“ vysvětluje, proč to přišlo odjinud.',
				'„Nevolej mi“ ti brání ověřit si to jediným rozumným způsobem.'
			],
			whatToDo: [
				'Zavolej na staré číslo, které znáš. Když to nebere, počkej.',
				'Fotku karty ani kód z SMS neposílej nikomu, ani rodině přes zprávu.',
				'Ukaž zprávu dospělému, kterému věříš.'
			]
		}),
		extra({
			slug: 'penize-za-lajky',
			world: 'easyMoney',
			title: '„Za každý like 25 Kč“',
			lead: 'Brigáda z mobilu zní jako snadný výdělek. Pak po tobě chtějí číslo účtu a přeposílání cizích peněz.',
			trick: 'reward',
			example: 'scenario-easymoney-likes',
			flagZoneIds: ['z1', 'z3', 'z4'],
			whyItWorks: [
				'Peníze za nic jsou lákavé, zvlášť když „to dělají i ostatní“.',
				'Příběh „Adély (15)“ dělá z nabídky něco normálního.',
				'Přeposlání peněz zní jako drobnost, ale je to práce pro podvodníky.'
			],
			whatToDo: [
				'Svůj účet nikomu nepůjčuj a cizí peníze nepřeposílej. Kdo to dělá, je „bílý kůň“.',
				'Za přeposílání cizích peněz můžeš mít problém se zákonem i ty.',
				'Když už ti na účet něco přišlo, nic nepřeposílej a řekni to dospělému.'
			]
		}),
		extra({
			slug: 'zasilka-nejde-dorucit',
			world: 'sms',
			title: '„Vaše zásilka nemohla být doručena“',
			lead: 'SMS od „kurýra“ chce doplnit adresu do 24 hodin. Odkaz vede na stránku, která jen vypadá jako kurýrní služba.',
			trick: 'lossFear',
			example: 'scenario-dpx-parcel',
			flagZoneIds: ['dpx-z2', 'dpx-z3'],
			whyItWorks: [
				'Skoro každý zrovna nějaký balík čeká.',
				'Strach, že se zásilka vrátí, tlačí jednat hned.',
				'Adresa dpx-doruceni.cz zní jako opravdový kurýr.'
			],
			whatToDo: [
				'Stav zásilky kontroluj v appce kurýra nebo na adrese, kterou znáš.',
				'Kurýr po tobě nechce platbu kartou přes odkaz v SMS.',
				'Podezřelou SMS smaž až potom, co ji ukážeš dospělému.'
			]
		}),
		extra({
			slug: 'hlasuj-pro-me',
			world: 'social',
			title: '„Hlasneš pro mě? Trvá to 10 s“',
			lead: 'Kamarádka prosí o hlas v soutěži. Pak ti přijde SMS s kódem a ona ho chce poslat. Tím kódem se ale přihlašuje do tvého účtu.',
			trick: 'friend',
			example: 'scenario-instaglam-vote',
			flagZoneIds: ['z3', 'z5', 'z6'],
			whyItWorks: [
				'Pomoct kamarádce je přece normální.',
				'Hlasování vypadá neškodně. Kód přijde až potom.',
				'„Hlasování končí v 18:00“ přidává spěch.'
			],
			whatToDo: [
				'Kód z SMS nikdy nikomu neposílej. Je to klíč od tvého účtu.',
				'Zeptej se kamarádky jinou cestou, jestli ti to opravdu píše ona.',
				'Když už jsi kód poslal: změň heslo, odhlas ostatní zařízení a řekni to dospělému.'
			]
		})
	];
}

export function mockStats(): Stat[] {
	const bank = fixture<Stat & { approved?: boolean; updatedAt?: string }>('admin-stat');
	// The other three mirror the backend seed (content/stats.json), all from docs/research.md.
	return [
		fixture<Stat>('stat'),
		{ id: bank.id, value: bank.value, label: bank.label, sourceUrl: bank.sourceUrl },
		{
			id: 'attacks-2026-q1-q3',
			value: 'přes 75 000',
			label: 'kybernetických útoků za první tři čtvrtletí 2026, škody přes 2,2 mld. Kč',
			sourceUrl:
				'https://seznamzpravy.cz/clanek/ekonomika-finance-skody-rostou-kybersmejdi-uz-letos-lidem-z-uctu-ukradli-pres-dve-miliardy-320072'
		},
		{
			id: 'fake-prizes-students',
			value: 'cca 40 %',
			label: 'středoškoláků se už setkalo s falešnou výhrou nebo soutěží',
			sourceUrl:
				'https://www.e15.cz/finexpert/banky-a-ucty/deti-utraceji-na-internetu-bez-dohledu-rodice-podcenuji-rizika-podvodu-ukazal-pruzkum-1437601'
		},
		{
			id: 'parents-talked-scams',
			value: '26 %',
			label: 'rodičů mluvilo se svým dítětem o podvodech',
			sourceUrl:
				'https://www.e15.cz/finexpert/banky-a-ucty/deti-utraceji-na-internetu-bez-dohledu-rodice-podcenuji-rizika-podvodu-ukazal-pruzkum-1437601'
		}
	];
}
