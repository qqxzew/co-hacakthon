/**
 * Verified real-world facts for the help/info pages.
 * Every item cites the official page it was taken from (retrieved 2026-12-05).
 * Czech text is paraphrased close to the source; direct quotes are short and marked „…“.
 * Never promise that money comes back — the only allowed wording is "Rychlá reakce může pomoct."
 */

export interface Source {
	name: string;
	url: string;
	retrievedAt: string;
}
export interface Helpline {
	number: string;
	name: string;
	who: string;
	when: string;
	how: string[];
	note?: string;
	source: Source;
	/** Further pages that back individual details of this entry. */
	extraSources?: Source[];
}
export interface Step {
	title: string;
	body: string;
	source: Source;
	extraSources?: Source[];
}
export interface Stat {
	value: string;
	label: string;
	source: Source;
}
export interface RealCase {
	title: string;
	text: string;
	world: 'gaming' | 'marketplace' | 'social' | 'family' | 'easyMoney' | 'sms';
	source: Source;
	date?: string;
}
export interface Tip {
	text: string;
	/** Short label, used when the tip is shown in a definition list. */
	term?: string;
	source: Source;
	extraSources?: Source[];
}
export interface ReportChannel {
	/** What to report. */
	what: string;
	/** Where to report it. */
	where: string;
	source: Source;
	extraSources?: Source[];
}

const RETRIEVED = '2026-12-05';
const src = (name: string, url: string): Source => ({ name, url, retrievedAt: RETRIEVED });

// ---------------------------------------------------------------- sources

// Policie ČR – Kyberkriminalita portal (policie.gov.cz)
const PCR_TELEFONATY = src(
	'Policie ČR – Podvodné telefonáty',
	'https://policie.gov.cz/kyberkriminalita/podvodne-telefonaty'
);
const PCR_SMS = src(
	'Policie ČR – Podvodné SMS zprávy',
	'https://policie.gov.cz/kyberkriminalita/podvodne-sms-zpravy'
);
const PCR_SOCIAL = src(
	'Policie ČR – Phishing přes sociální sítě',
	'https://policie.gov.cz/kyberkriminalita/phishing-pres-socialni-site'
);
const PCR_INZERCE = src(
	'Policie ČR – Inzertní podvody',
	'https://policie.gov.cz/kyberkriminalita/inzertni-podvody'
);
const PCR_JAK_NENALETET = src(
	'Policie ČR – Jak nenaletět',
	'https://policie.gov.cz/kyberkriminalita/jak-nenaletet-2'
);
const PCR_POMOC = src(
	'Policie ČR – Pomoc v nouzi',
	'https://policie.gov.cz/kyberkriminalita/pomoc-v-nouzi-4'
);
const PCR_PODEZRELA = src(
	'Policie ČR – Co dělat, když se setkáte s podezřelou aktivitou v online prostoru',
	'https://policie.gov.cz/kyberkriminalita/co-delat-vpripade-ze-se-setkate-spodezrelou-aktivitou-vonline-prostoru'
);
const PCR_DESATERA = src(
	'Policie ČR – Doporučení a desatera',
	'https://policie.gov.cz/kyberkriminalita/doporuceni-a-desatera'
);
const PCR_PODVODY_DIG = src(
	'Policie ČR – Podvody v digitálním světě',
	'https://policie.gov.cz/kyberkriminalita/podvody-v-digitalnim-svete'
);
const PCR_DETI = src(
	'Policie ČR – Děti a online rizika',
	'https://policie.gov.cz/kyberkriminalita/deti-a-online-rizika'
);
const PCR_RODICE = src(
	'Policie ČR – Rodiče, školy a pedagogové',
	'https://policie.gov.cz/kyberkriminalita/rodice-skoly-a-pedagogove'
);
const PCR_HRY = src('Policie ČR – Hraní počítačových her', 'https://policie.gov.cz/hrani-pocitacovych-her');
const PCR_BILY_KUN = src('Policie ČR – Nebuď bílým koněm', 'https://policie.gov.cz/nebud-bilym-konem');
const PCR_SNADNY_VYDELEK = src(
	'Policie ČR, KŘP Středočeského kraje – Pozor na snadný výdělek (6. 11. 2026)',
	'https://policie.gov.cz/stredocesky-kraj/pozor-na-snadny-vydelek'
);

// Policie ČR – press releases (archiv.policie.gov.cz)
const PCR_3Z = src(
	'Policie ČR, KŘP Středočeského kraje – Pravidlo 3Z. Zastav. Zavěs. Zkontroluj. (19. 5. 2026)',
	'https://archiv.policie.gov.cz/clanek/pravidlo-3z-zastav-zaves-zkontroluj.aspx'
);
const PCR_STAT_2025 = src(
	'Policie ČR – Vývoj registrované kriminality v roce 2025 (21. 1. 2026)',
	'https://archiv.policie.gov.cz/clanek/vyvoj-registrovane-kriminality-v-roce-2025.aspx'
);
const PCR_HRAJU = src(
	'Policie ČR, KŘP Ústeckého kraje – Hraju jen s kamarádem… (7. 8. 2026)',
	'https://archiv.policie.gov.cz/clanek/hraju-jen-s-kamaradem.aspx'
);
const PCR_AHOJ_MAMI = src(
	'Policie ČR, KŘP Středočeského kraje – „Ahoj mami, mám nové číslo“ (17. 9. 2025)',
	'https://archiv.policie.gov.cz/clanek/ahoj-mami-mam-nove-cislo-napis-mi-na-whatsapp-tohle-neni-vase-dite-ale-podvodnik.aspx'
);
const PCR_CASE_KOLA = src(
	'Policie ČR, KŘP Zlínského kraje – Chtěl prodat, jenže draze zaplatil (15. 10. 2025)',
	'https://archiv.policie.gov.cz/clanek/chtel-prodat-jenze-draze-zaplatil.aspx'
);
const PCR_CASE_DZINY = src(
	'Policie ČR, KŘP Středočeského kraje – Další podvodník na bazarovém portále okradl mladou ženu (12. 7. 2022)',
	'https://archiv.policie.gov.cz/clanek/dalsi-podvodnik-na-bazarovem-portale-okradl-mladou-zenu.aspx'
);
const PCR_CASE_ZASILKA = src(
	'Policie ČR, KŘP Zlínského kraje – Pro doručení zásilky měla doplnit číslo domu (27. 8. 2026)',
	'https://policie.gov.cz/zlinsky-kraj/pro-doruceni-zasilky-mela-doplnit-cislo-domu'
);
const PCR_CASE_BILY_KUN = src(
	'Policie ČR, KŘP Ústeckého kraje – Nestaňte se bílým koněm (8. 7. 2024)',
	'https://archiv.policie.gov.cz/clanek/nestante-se-bilym-konem.aspx'
);
const PCR_CASE_LAJKY = src(
	'Policie ČR, KŘP Ústeckého kraje – Falešné brigády slibující tisíce za lajky (15. 10. 2024)',
	'https://archiv.policie.gov.cz/clanek/falesne-brigady-slibujici-tisice-za-lajky.aspx'
);
const PCR_CASE_HRACI = src(
	'Policie ČR, KŘP Zlínského kraje – Hráči (10. 5. 2023)',
	'https://archiv.policie.gov.cz/clanek/hraci.aspx'
);
const PCR_CASE_MLADISTVY = src(
	'Policie ČR, KŘP Ústeckého kraje – Mladistvý podvodník (6. 11. 2024)',
	'https://archiv.policie.gov.cz/clanek/mladistvy-podvodnik.aspx'
);

// Helplines and other official sources
const PORTAL_GOV = src(
	'Portál veřejné správy – Tísňové volání',
	'https://portal.gov.cz/sluzby-vs/zadost-o-pomoc-S2824'
);
const LB_POMOC = src('Linka bezpečí – Pomoc', 'https://www.linkabezpeci.cz/pomoc');
const LB_ONLINE = src('Linka bezpečí – Poradna: Online', 'https://www.linkabezpeci.cz/poradna/online');
const LINKA_116006 = src('Linka pomoci obětem 116 006 (Bílý kruh bezpečí)', 'https://www.116006.cz/');
const BKB_116006 = src(
	'Bílý kruh bezpečí – Linka pomoci obětem NONSTOP',
	'https://www.bkb.cz/pomoc-obetem/domaci-nasili/dona-linka-nonstop-telefonicka-pomoc/'
);
const RODICOVSKA = src('Rodičovská linka', 'https://www.rodicovskalinka.cz/');
const O2_7726 = src(
	'O2 – Linka pro přeposílání podvodných SMS',
	'https://www.o2.cz/podpora/volani-z-mobilu/linka-pro-preposilani-podvodnych-sms'
);
const VODAFONE_7726 = src(
	'Vodafone – Aktuální hrozby a bezpečnostní rizika',
	'https://www.vodafone.cz/pece/muj-ucet-cislo/bezpecnost/aktualni-hrozby/'
);
const CSIRT = src(
	'CSIRT.CZ – Kdy nás kontaktovat',
	'https://csirt.cz/cs/hlaseni-incidentu/kdy-nas-kontaktovat/'
);
const NUKIB_BROZURA = src(
	'NÚKIB – brožura „Kam klikneš dál?“',
	'https://nukib.gov.cz/download/vzdelavani/brozura-tak-kam-NUKIB.pdf'
);
const NUKIB_PLAKAT = src(
	'NÚKIB – plakát „Jak být bezpečně online“',
	'https://nukib.gov.cz/download/vzdelavani/Zasady-kyber-plakatA5.pdf'
);
const KT_HOME = src('Kybertest (Česká bankovní asociace)', 'https://www.kybertest.cz/');
const KT_POMOC = src('Kybertest (ČBA) – Pomoc při podvodu', 'https://www.kybertest.cz/pomoc-pri-podvodu');
const KT_DESATERO = src(
	'Kybertest (ČBA) – Desatero bezpečnosti',
	'https://www.kybertest.cz/desatero-bezpecnosti-na-internetu'
);
const KT_MPLATBY = src(
	'Kybertest (ČBA) – Podvodné m-platby',
	'https://www.kybertest.cz/nejcastejsi-typy-podvodu/podvodne-m-platby'
);
const KT_WHATSAPP = src(
	'Kybertest (ČBA) – WhatsAppové podvody',
	'https://www.kybertest.cz/nejcastejsi-typy-podvodu/podvodne-zpravy-pres-whatsapp'
);
const CTK_KYBERTEST = src(
	'ČTK – výsledky Kybertestu České bankovní asociace (29. 1. 2025)',
	'https://www.ceskenoviny.cz/zpravy/2626810'
);
const EB_SEXTORTION = src(
	'E-Bezpečí (Univerzita Palackého v Olomouci) – Každý týden řešíme případy sextortion (26. 4. 2025)',
	'http://www.e-bezpeci.cz/index.php/rizikove-jevy-spojene-s-online-komunikaci/socialni-site/4516-kazdy-tyden-resime-pripady-sextortion-obeti-vydirani-se-stavaji-deti-i-dospeli'
);
const NAPISNAM = src('Online poradna E-Bezpečí', 'https://www.napisnam.cz');
const PAN_PROKOUKL = src('Pan Prokoukl', 'https://www.panprokoukl.cz');

// ---------------------------------------------------------------- helplines

export const helplines: Helpline[] = [
	{
		number: '158',
		name: 'Policie ČR',
		who: 'Kdokoli. Při ohrožení života, zdraví nebo majetku a k oznámení podvodu.',
		when: 'Nonstop',
		how: ['Telefon 158 (zdarma)', 'Osobně na kterékoli policejní služebně'],
		note: 'Policie přijímá oznámení internetových a bazarových podvodů i falešných bankéřů a policistů.',
		source: PORTAL_GOV,
		extraSources: [PCR_PODVODY_DIG, KT_POMOC]
	},
	{
		number: '112',
		name: 'Jednotné evropské číslo tísňového volání',
		who: 'Kdokoli v akutním ohrožení.',
		when: 'Nonstop',
		how: ['Telefon 112 (zdarma)'],
		note: 'Když ti někdo vyhrožuje napadením, zná tvoji adresu nebo se s tebou chce hned setkat, volej 158 nebo 112.',
		source: PORTAL_GOV,
		extraSources: [LB_ONLINE]
	},
	{
		number: '116 111',
		name: 'Linka bezpečí',
		who: 'Děti a studenti do 26 let.',
		when: 'Telefon nonstop; chat denně 9–13 a 15–19 h; e-mail s odpovědí do 3 pracovních dnů.',
		how: [
			'Telefon 116 111 (zdarma, nonstop)',
			'Chat na linkabezpeci.cz/chat (denně 9–13 a 15–19 h)',
			'E-mail pomoc@linkabezpeci.cz (odpověď do 3 pracovních dnů)'
		],
		note: 'Je to zdarma a nemusíš říkat, kdo jsi.',
		source: LB_POMOC,
		extraSources: [PCR_DETI]
	},
	{
		number: '116 006',
		name: 'Linka pomoci obětem (Bílý kruh bezpečí)',
		who: 'Oběti kriminality a domácího násilí.',
		when: 'Nonstop',
		how: ['Telefon 116 006 (zdarma)'],
		note: 'Hovory se nenahrávají a konzultantům se nezobrazuje číslo volajícího.',
		source: LINKA_116006,
		extraSources: [BKB_116006]
	},
	{
		number: '606 021 021',
		name: 'Rodičovská linka',
		who: 'Dospělí, kteří se starají o děti: rodiče, prarodiče, pedagogové.',
		when: 'Telefon v pracovní dny: po–čt 9–21 h, pá 9–17 h. Chat v neděli 17–21 h.',
		how: [
			'Telefon 606 021 021',
			'Chat (v neděli 17–21 h)',
			'E-mail pomoc@rodicovskalinka.cz (odpověď do 3 pracovních dnů)'
		],
		note: 'Poradenství je zdarma a anonymní, číslo volajícího je skryté.',
		source: RODICOVSKA,
		extraSources: [PCR_RODICE]
	}
];

// ---------------------------------------------------------------- "už se to stalo"

export const alreadyHappened: Step[] = [
	{
		title: 'Řekni to dospělému',
		body: 'Rodiči, učiteli nebo jinému dospělému, kterému věříš. Když to doma říct nemůžeš, volej Linku bezpečí 116 111.',
		source: LB_ONLINE,
		extraSources: [PCR_POMOC]
	},
	{
		title: 'Zastav se a už nic neposílej',
		body: 'Neposílej další peníze, kódy ani hesla a přeruš komunikaci s podvodníkem. Nenech se tlačit k další „rychlé“ akci.',
		source: PCR_POMOC
	},
	{
		title: 'Hned do banky (s dospělým)',
		body: 'Když odešly peníze nebo někdo zná údaje z tvé karty či bankovnictví, zavolej s dospělým hned do banky na číslo z karty, aplikace nebo webu banky, nikdy na číslo ze zprávy. Rychlá reakce může pomoct.',
		source: KT_POMOC,
		extraSources: [PCR_POMOC]
	},
	{
		title: 'Nic nemaž, udělej screenshoty',
		body: 'Ulož zprávy, odkazy, telefonní čísla, čísla účtů a potvrzení o platbách a udělej snímky obrazovky. Poznamenej si datum, čas a co se stalo.',
		source: PCR_POMOC,
		extraSources: [KT_POMOC]
	},
	{
		title: 'Změň hesla, nejdřív e-mail',
		body: 'Hesla měň z jiného, bezpečného zařízení a začni e-mailem, pak ostatní účty. Pokud máš stejné heslo i jinde, změň ho všude.',
		source: KT_POMOC
	},
	{
		title: 'Odhlas cizí zařízení, zapni dvoufázové ověření',
		body: 'V nastavení zabezpečení zkontroluj přihlášená zařízení a cizí odpoj. Pak zapni dvoufázové (vícefaktorové) ověření.',
		source: PCR_SOCIAL,
		extraSources: [LB_ONLINE, PCR_POMOC, NUKIB_PLAKAT]
	},
	{
		title: 'Varuj kamarády',
		body: 'Pokud někdo ovládl tvůj účet, dej vědět rodině a kamarádům jinou cestou. Ať nereagují na zprávy pod tvým jménem a neposílají peníze.',
		source: KT_POMOC,
		extraSources: [PCR_PODEZRELA]
	},
	{
		title: 'Oznam to policii',
		body: 'Podvod oznam Policii ČR na lince 158 nebo na kterékoli služebně.',
		source: PCR_PODEZRELA,
		extraSources: [KT_POMOC]
	},
	{
		title: 'Když ti někdo vyhrožuje nebo tě vydírá',
		body: 'Nic neplať a nic dalšího neposílej, vydírání tím většinou nepřestane. Nejdřív si ulož důkazy, pak kontakt zablokuj a řekni to dospělému; při přímém ohrožení volej 158 nebo 112.',
		source: LB_ONLINE,
		extraSources: [EB_SEXTORTION, PCR_HRAJU]
	}
];

// ---------------------------------------------------------------- 3Z

export const rule3z: { steps: [string, string, string]; explain: string[]; source: Source } | null = {
	steps: ['ZASTAV', 'ZAVĚS', 'ZKONTROLUJ'],
	explain: [
		'ZASTAV: když po tobě někdo chce peníze, poplatky nebo tajnosti, zpomal a nenech se vtáhnout do paniky.',
		'ZAVĚS: ukonči hovor nebo chat, jakmile cítíš tlak, manipulaci nebo naléhání.',
		'ZKONTROLUJ: ověř si situaci u blízkých, odborníků, v bance nebo na Policii ČR.',
		'„Policie nikdy neřeší finanční operace po telefonu.“',
		'Banka tě nikdy nevyzve, abys kvůli „zabezpečení“ převedl peníze na jiný účet.',
		'Nikdo po tobě nesmí chtít přihlašovací údaje nebo kódy.'
	],
	source: PCR_3Z
};

// ---------------------------------------------------------------- red flags

export const redFlags: Tip[] = [
	{
		term: 'Spěch a strach',
		text: 'Zpráva spěchá nebo straší, třeba „Váš účet bude zablokován.“ nebo „Zásilka nebyla doručena.“',
		source: PCR_SMS
	},
	{
		term: 'Odkaz ve zprávě',
		text: 'Nečekaná zpráva s odkazem. Zkracovače adres skryjí, kam odkaz doopravdy vede.',
		source: PCR_SMS
	},
	{
		text: 'Jméno i číslo odesílatele se dá napodobit (spoofing). Falešná SMS se může objevit i ve vlákně se skutečnými zprávami.',
		source: PCR_SMS
	},
	{
		term: 'Kód z SMS',
		text: 'Někdo chce kód z SMS, i „kamarád“, prý kvůli hlasování nebo soutěži. Kód slouží jen k potvrzení kroku, který děláš ty.',
		source: KT_MPLATBY,
		extraSources: [PCR_SOCIAL]
	},
	{
		term: 'Kupující z bazaru',
		text: '„Kupující“ z bazaru pošle odkaz kvůli dopravě nebo platbě a chce údaje z karty či přihlášení do banky. K přijetí peněz stačí číslo účtu.',
		source: PCR_INZERCE,
		extraSources: [PAN_PROKOUKL]
	},
	{
		term: 'Tajnost',
		text: 'Chce, aby to zůstalo mezi vámi, třeba „Nikomu nic neříkejte.“ nebo „Máte povinnost mlčenlivosti.“ Podvodník nechce, aby ses s někým poradil.',
		source: PCR_TELEFONATY
	},
	{
		text: 'Volající chce převést peníze na „bezpečný účet“, umožnit vzdálený přístup nebo předat peníze kurýrovi. Opravdová banka tohle nikdy nechce.',
		source: PCR_JAK_NENALETET,
		extraSources: [PCR_TELEFONATY]
	},
	{
		text: 'Zpráva od „dítěte“ z nového čísla: bez oslovení jménem, často s cizí předvolbou (např. +33) a s prosbou o rychlé peníze.',
		source: PCR_AHOJ_MAMI
	},
	{
		term: 'Něco zadarmo',
		text: 'Herní měna, vzácné předměty, levné účty, dárky nebo soutěže. Cílem bývají přihlašovací údaje nebo peníze.',
		source: PCR_HRY
	},
	{
		term: 'Snadný výdělek',
		text: 'Vysoká odměna za minimum práce, spěch, mlčenlivost a cizí peníze na tvém účtu. Takhle vypadá nábor „bílých koní“.',
		source: PCR_SNADNY_VYDELEK,
		extraSources: [PCR_BILY_KUN]
	},
	{
		text: 'Zámek u adresy neznamená bezpečnou stránku. Hledej drobné rozdíly: jiná doména, přeházená nebo zdvojená písmena, pomlčka.',
		source: PCR_JAK_NENALETET,
		extraSources: [NUKIB_PLAKAT]
	},
	{
		text: 'Známý píše nezvykle: chce hlas v soutěži, tvoje číslo, přeposlat kód nebo půjčit peníze. Ověř si to jinou cestou.',
		source: PCR_JAK_NENALETET
	},
	{
		text: 'Nechce zavolat nebo má výmluvy, proč nemůže mluvit.',
		source: KT_WHATSAPP
	},
	{
		text: 'Zpráva „spěchá“ nebo chce osobní údaje. Když si nejsi jistý, kontaktuj odesílatele jiným způsobem.',
		source: NUKIB_BROZURA
	},
	{
		text: 'Podvod nemusí mít chyby: útoky bývají v kvalitní češtině a útočníci o tobě můžou leccos vědět.',
		source: PCR_JAK_NENALETET
	},
	{
		term: 'Deepfake',
		text: 'Ani videohovor nebo známý hlas nestačí jako důkaz, útočníci používají deepfake.',
		source: PCR_TELEFONATY,
		extraSources: [PCR_JAK_NENALETET]
	},
	{
		text: 'Nabídka „výhodné investice“ nebo „rychlého zisku bez rizika“.',
		source: PCR_DESATERA
	}
];

// ---------------------------------------------------------------- parents

export const parentTips: Tip[] = [
	{
		text: 'Nemusíte rozumět každé hře. Měli byste ale vědět, jaké hry dítě hraje, s kým při nich komunikuje, zda mají hlasový chat a mikrotransakce a kolik času hraním tráví.',
		source: PCR_HRY
	},
	{
		text: 'Dítě, které se nebojí trestu ani výčitek, se vám svěří včas. Podle Policie ČR je to lepší prevence než zákaz internetu nebo her.',
		source: PCR_HRAJU
	},
	{
		text: 'Připomínejte dítěti, že člověk na druhé straně obrazovky nemusí být tím, za koho se vydává, a že se může kdykoli obrátit na dospělého.',
		source: PCR_HRY
	},
	{
		text: 'Když je dítě vydíráno nebo pod tlakem, nečekejte. Zachovejte důkazy, přerušte kontakt s pachatelem a obraťte se na Policii ČR.',
		source: PCR_HRAJU
	},
	{
		text: 'Intimní materiály dál nešiřte, ani jako důkaz. Uchovejte komunikaci, požádejte platformu o odstranění obsahu a obraťte se na policii.',
		source: PCR_POMOC,
		extraSources: [LB_ONLINE]
	},
	{
		text: 'Zpráva „z nového čísla“? Zavolejte na původní číslo nebo se zeptejte na něco, co ví jen skutečný člen rodiny.',
		source: PCR_AHOJ_MAMI
	},
	{
		text: 'Policie ČR se u dětí setkává i s tím, že bez vědomí rodičů použijí jejich platební kartu. Drobné nákupy ve hrách se můžou nasčítat do velkých částek.',
		source: PCR_HRY
	},
	{
		text: 'U operátora si můžete nechat omezit nebo úplně zablokovat platby účtované přes mobilní číslo.',
		source: KT_MPLATBY
	},
	{
		text: 'Hlavní e-mail chraňte jedinečným silným heslem a vícefaktorovým ověřením. Kdo ovládne e-mail, dostane se přes obnovu hesla i k dalším účtům.',
		source: PCR_JAK_NENALETET
	},
	{
		text: 'Kdo si není jistý, může si s rodinou nastavit pravidlo, že podezřelé SMS spolu zkontrolujete.',
		source: PCR_SMS
	},
	{
		text: 'Poradit se můžete na Rodičovské lince (606 021 021) nebo v poradně E-Bezpečí, která pomáhá i rodičům.',
		source: PCR_RODICE,
		extraSources: [RODICOVSKA]
	}
];

// ---------------------------------------------------------------- teachers

export const teacherTips: Tip[] = [
	{
		text: '„Podlehnout podvodu není otázkou inteligence, ale nepřipravenosti a zbrklosti.“ Mluvte o podvodech bez zesměšňování obětí.',
		source: PCR_JAK_NENALETET
	},
	{
		text: 'Postoj „mně se to stát nemůže“ je nebezpečný. Většina obětí je v produktivním věku, podvody nejsou jen problém seniorů.',
		source: PCR_JAK_NENALETET
	},
	{
		text: 'Pokud je obětí dítě, neprodleně informujte rodiče, případně OSPOD. Každý případ sexuálního nátlaku nebo vydírání oznamte Policii ČR.',
		source: PCR_DESATERA
	},
	{
		text: 'Intimní fotky žáků nepřeposílejte ani neukazujte dalším lidem. Jak důkazy uchovat, aniž by se obsah šířil, proberte s policií.',
		source: LB_ONLINE,
		extraSources: [PCR_POMOC]
	},
	{
		text: 'Kybertest České bankovní asociace je interaktivní test na skutečných ukázkách podvodů: 5 minut, zdarma a anonymně.',
		source: KT_DESATERO,
		extraSources: [PCR_PODVODY_DIG]
	},
	{
		text: 'E-Bezpečí nabízí školám metodickou podporu a vzdělávací materiály. Materiály a metodiky má i Safer Internet Centrum.',
		source: PCR_RODICE
	},
	{
		text: 'Online poradna E-Bezpečí (napisnam.cz) radí anonymně a zdarma přes formulář. Telefonicky neradí, pro telefon odkazuje na Linku bezpečí 116 111.',
		source: NAPISNAM
	},
	{
		text: 'Na webu Pan Prokoukl lze objednat besedu s policisty zdarma (kontakty jsou uvedené pro Olomoucký kraj).',
		source: PAN_PROKOUKL
	},
	{
		text: 'Triky podvodníků se rychle mění. Policie doporučuje sledovat její sociální sítě a číst varování bank.',
		source: PCR_JAK_NENALETET
	}
];

// ---------------------------------------------------------------- stats

export const stats: Stat[] = [
	{
		value: '21 137',
		label: 'trestných činů v kyberprostoru v roce 2025 (12,4 % veškeré kriminality, meziročně +14,3 %)',
		source: PCR_STAT_2025
	},
	{
		value: '+36,6 %',
		label: 'nárůst podvodů na fyzických osobách v roce 2025, na 18 722 případů',
		source: PCR_STAT_2025
	},
	{
		value: '62 705',
		label: 'podvodných útoků zaznamenaly banky za prvních 7 měsíců 2026',
		source: KT_HOME
	},
	{
		value: '1,9 mld. Kč',
		label: 'škody způsobené podvodníky za prvních 7 měsíců 2026',
		source: KT_HOME
	},
	{
		value: '68 %',
		label:
			'průměrné skóre mladých (12–17 let) v Kybertestu ČBA za září–prosinec 2024; ČBA je označila za nejohroženější skupinu (26–55 let: 80 %)',
		source: CTK_KYBERTEST
	},
	{
		value: 'přes 700 000 Kč',
		label: 'průměrná škoda na jednu oběť falešného bankéře nebo policisty',
		source: PCR_TELEFONATY
	}
];

// ---------------------------------------------------------------- real cases

export const realCases: RealCase[] = [
	{
		title: 'Džíny za 250 Kč',
		text: 'Dvacetiletá žena z Mladoboleslavska prodávala na internetovém bazaru džíny za 250 Kč. Na stránku z odkazu od „kupujícího“ zadala údaje z karty a z účtu jí ve dvou platbách zmizelo 85 tisíc korun.',
		world: 'marketplace',
		source: PCR_CASE_DZINY,
		date: '2022-07-12'
	},
	{
		title: 'Kola a falešný kurýr',
		text: 'Muž (50) z Uherskohradišťska inzeroval kola za necelých deset tisíc. „Kupující“ poslal odkaz, který vypadal jako od kurýrní společnosti; muž zadal údaje z karty a přihlášení do bankovnictví a přišel o téměř třicet tisíc korun.',
		world: 'marketplace',
		source: PCR_CASE_KOLA,
		date: '2025-10-15'
	},
	{
		title: 'Chybí číslo domu',
		text: 'Žena ze Zlínského kraje dostala SMS jménem přepravní společnosti, že balíčku chybí číslo domu, a na odkazu měla doplatit poštovné v řádu desítek korun. Po zadání údajů z karty jí čtyřmi platbami odešlo na zahraniční účty téměř patnáct tisíc korun.',
		world: 'sms',
		source: PCR_CASE_ZASILKA,
		date: '2026-08-27'
	},
	{
		title: '„Ahoj mami, mám nové číslo“',
		text: 'Jen na Kladensku policie od začátku letních prázdnin 2025 zaznamenala 18 případů zpráv od falešného „dítěte“ s prosbou o rychlé peníze. Někteří lidé přišli i o statisíce korun, protože si neověřili, s kým píšou.',
		world: 'family',
		source: PCR_AHOJ_MAMI,
		date: '2025-09-17'
	},
	{
		title: 'Brigáda z domova',
		text: 'Studentka střední školy (21) z Chomutovska vzala „práci z domova“; přes její účet prošlo asi 30 plateb za více než 220 tisíc korun, které podle pokynů měnila na kryptoměny. Je trestně stíhána pro legalizaci výnosů z trestné činnosti z nedbalosti.',
		world: 'easyMoney',
		source: PCR_CASE_BILY_KUN,
		date: '2024-07-08'
	},
	{
		title: 'Peníze za lajky',
		text: 'Mladá žena z Děčínska reagovala na nabídku výdělku asi 200 Kč za zhlédnutí 15 videí. V jiné aplikaci ji pak neznámý muž přemluvil k investici do kryptoměn a vylákal z ní přes 201 tisíc korun.',
		world: 'easyMoney',
		source: PCR_CASE_LAJKY,
		date: '2024-10-15'
	},
	{
		title: 'Záchrana hráčského účtu',
		text: 'Muži (34) z Kroměřížska napsal v chatu herního webu cizí člověk, že ho omylem nahlásil a hrozí mu ztráta účtu. Falešný „operátor“ pak opakovaně chtěl poplatky a vylákal z něj přes osm set tisíc korun.',
		world: 'gaming',
		source: PCR_CASE_HRACI,
		date: '2023-05-10'
	},
	{
		title: 'Mladistvý podvodník',
		text: 'Mladík z Chomutovska, kterému ještě nebylo 18 let, přes falešné profily nabízel elektroniku a vstupenky za platbu předem. Nejméně pět desítek lidí z celé republiky připravil o více než 200 tisíc korun.',
		world: 'marketplace',
		source: PCR_CASE_MLADISTVY,
		date: '2024-11-06'
	}
];

// ---------------------------------------------------------------- where to report

export const reportChannels: ReportChannel[] = [
	{
		what: 'Podvod',
		where:
			'Policie ČR: linka 158 nebo kterákoli služebna. Přijímá oznámení internetových, bazarových i investičních podvodů a podvodných telefonátů.',
		source: PCR_PODVODY_DIG,
		extraSources: [KT_POMOC]
	},
	{
		what: 'Odešly peníze nebo někdo zná údaje z karty',
		where: 'Banka, hned. Volej na číslo z karty, aplikace nebo webu banky.',
		source: KT_POMOC
	},
	{
		what: 'Podezřelý český bankovní účet',
		where: 'Banka, která účet vede. Poznáš ji podle koncovky čísla účtu.',
		source: PCR_PODEZRELA
	},
	{
		what: 'Podvodná SMS',
		where:
			'Přepošli ji na 7726. Číslo je společné pro všechny operátory a nahlášení je zdarma; některé telefony mají tlačítko pro nahlášení přímo u zprávy.',
		source: O2_7726,
		extraSources: [VODAFONE_7726, PCR_SMS]
	},
	{
		what: 'Podvodný hovor',
		where: 'U některých operátorů SMS na 7726 ve tvaru: Podvod (číslo volajícího, čas volání).',
		source: PCR_PODEZRELA
	},
	{
		what: 'Podvodný profil, reklama nebo kopie tvého účtu',
		where: 'Přímo platforma. Když profil napodobuje skutečného člověka, pomůže, když ho nahlásí víc lidí.',
		source: PCR_PODEZRELA,
		extraSources: [PCR_SOCIAL]
	},
	{
		what: 'Podezřelý e-mail',
		where: 'Ve schránce ho označ jako spam.',
		source: PCR_PODEZRELA
	},
	{
		what: 'Phishing a jiné kybernetické útoky',
		where: 'Národní tým CSIRT.CZ, formulář na csirt.cz.',
		source: CSIRT
	},
	{
		what: 'Intimní nebo jiný nezákonný obsah',
		where: 'Stop online, stoponline.cz.',
		source: LB_ONLINE
	},
	{
		what: 'Obětí je dítě',
		where: 'Také orgán sociálně-právní ochrany dětí (OSPOD).',
		source: PCR_POMOC
	}
];

// ---------------------------------------------------------------- all sources

export const sources: Source[] = [
	PCR_TELEFONATY,
	PCR_SMS,
	PCR_SOCIAL,
	PCR_INZERCE,
	PCR_JAK_NENALETET,
	PCR_POMOC,
	PCR_PODEZRELA,
	PCR_DESATERA,
	PCR_PODVODY_DIG,
	PCR_DETI,
	PCR_RODICE,
	PCR_HRY,
	PCR_BILY_KUN,
	PCR_SNADNY_VYDELEK,
	PCR_3Z,
	PCR_STAT_2025,
	PCR_HRAJU,
	PCR_AHOJ_MAMI,
	PCR_CASE_KOLA,
	PCR_CASE_DZINY,
	PCR_CASE_ZASILKA,
	PCR_CASE_BILY_KUN,
	PCR_CASE_LAJKY,
	PCR_CASE_HRACI,
	PCR_CASE_MLADISTVY,
	PORTAL_GOV,
	LB_POMOC,
	LB_ONLINE,
	LINKA_116006,
	BKB_116006,
	RODICOVSKA,
	O2_7726,
	VODAFONE_7726,
	CSIRT,
	NUKIB_BROZURA,
	NUKIB_PLAKAT,
	KT_HOME,
	KT_POMOC,
	KT_DESATERO,
	KT_MPLATBY,
	KT_WHATSAPP,
	CTK_KYBERTEST,
	EB_SEXTORTION,
	NAPISNAM,
	PAN_PROKOUKL
];
