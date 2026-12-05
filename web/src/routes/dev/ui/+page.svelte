<!-- Living style sheet of the shared components (mock mode only). -->
<script lang="ts">
	import { fixture } from '$lib/api/mock/fixtures';
	import type { Scenario } from '$lib/api/types';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Countdown from '$lib/ui/Countdown.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import Keypad from '$lib/ui/Keypad.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { animals, cosmetics, skins } from '$lib/content/catalog';
	import { common } from '$lib/i18n/cs/common';

	const wearly = fixture<Scenario>('scenario-wearly-dpx');
	const family = fixture<Scenario>('scenario-family-newnumber');
	const bloxy = fixture<Scenario>('scenario-bloxy-giveaway');
	const vote = fixture<Scenario>('scenario-instaglam-vote');
	const tournament = fixture<Scenario>('scenario-vapor-tournament');
	let picked = $state<string[]>(['z5']);
	const ends = new Date(Date.now() + 23_000).toISOString();
	const from = new Date(Date.now() - 7_000).toISOString();
	// Frozen rings (paused) so every digit width can be checked at every size the app uses.
	const inSecs = (s: number) => new Date(Date.now() + s * 1000).toISOString();
	const ringTimes = [5, 45, 62, 599, 754].map((s) => ({ s, endsAt: inSecs(s) }));
	const ringSizes = [44, 56, 60, 96, 180];
	const help = [common.help.police, common.help.emergency, common.help.linka, common.help.bilyKruh];

	// Skins the backend is adding to content/avatars.json; shown here even before the catalogue has them.
	const newSkins = [
		{ id: 'beanie-orange', label: 'Oranžový kulich' },
		{ id: 'scarf-striped', label: 'Pruhovaná šála' },
		{ id: 'shades-black', label: 'Černé brýle' },
		{ id: 'bucket-hat', label: 'Rybářský klobouček' },
		{ id: 'bandana-red', label: 'Červený šátek' },
		{ id: 'beret-blue', label: 'Modrý baret' }
	];
	const allSkins = [...skins, ...newSkins.filter((n) => !skins.some((s) => s.id === n.id))];
	const allCosmetics = cosmetics.map((c) => c.id);
</script>

<svelte:head><title>Háček · komponenty</title></svelte:head>

<main class="lake ripple min-h-screen px-6 py-10 md:px-12">
	<header class="flex flex-wrap items-end justify-between gap-6 border-b border-line pb-8">
		<div>
			<p class="eyebrow text-mute">Herní vrstva · „lake“</p>
			<Logo class="mt-3 text-5xl md:text-7xl" />
		</div>
		<div class="flex flex-wrap gap-3">
			<button class="btn">Spustit kvíz <Icon name="arrow-right" /></button>
			<button class="btn btn-blaze">Ověřit <Icon name="eye" /></button>
			<button class="btn btn-ghost">Zeptat se</button>
			<button class="btn btn-alarm">STOP</button>
			<button class="btn btn-blaze" disabled>Ověřit −3 s</button>
		</div>
	</header>

	<section class="mt-10 grid gap-10 lg:grid-cols-[1fr_1fr_1fr]">
		<div>
			<p class="eyebrow mb-3 text-mute">Najdi háček · klepání</p>
			<ScenarioView
				scenario={wearly}
				mode="tap"
				selected={picked}
				onTapZone={(z: string) => (picked = [z])}
			/>
		</div>
		<div>
			<p class="eyebrow mb-3 text-mute">Po kole · heatmapa třídy</p>
			<ScenarioView
				scenario={wearly}
				mode="reveal"
				flagZoneIds={['z5', 'z6']}
				heatmap={{ z1: 1, z3: 4, z4: 3, z5: 14, z6: 9 }}
			/>
		</div>
		<div>
			<p class="eyebrow mb-3 text-mute">SMS · VAR (kde zastavit)</p>
			<ScenarioView
				scenario={family}
				mode="reveal"
				correctItemId="i1"
				stopCounts={{ i1: 6, i2: 11, i3: 4 }}
				flagZoneIds={['z1', 'z3', 'z4']}
			/>
		</div>
	</section>

	<section class="mt-12 grid gap-10 lg:grid-cols-3">
		<div>
			<p class="eyebrow mb-3 text-mute">Zamykací obrazovka</p>
			<ScenarioView scenario={bloxy} />
		</div>
		<div>
			<p class="eyebrow mb-3 text-mute">Instaglam DM + SMS kód</p>
			<ScenarioView scenario={vote} size="compact" />
		</div>
		<div>
			<p class="eyebrow mb-3 text-mute">„Spolužák“ (o jedno písmeno vedle)</p>
			<ScenarioView scenario={tournament} fog unfogged={['z1', 'z2']} />
		</div>
	</section>

	<section id="avatary" class="mt-12 space-y-10">
		<div>
			<p class="eyebrow mb-4 text-mute">Skiny · 64 px</p>
			<div class="flex flex-wrap gap-4">
				{#each allSkins as s (s.id)}
					<figure class="flex w-20 flex-col items-center gap-2">
						<Avatar avatar={{ kind: 'skin', id: s.id }} size={64} title={s.label} />
						<figcaption class="text-center text-xs text-mute">{s.label}</figcaption>
					</figure>
				{/each}
			</div>
		</div>
		<div>
			<p class="eyebrow mb-4 text-mute">Zvířata · 64 px</p>
			<div class="flex flex-wrap gap-4">
				{#each animals as a (a.id)}
					<figure class="flex w-20 flex-col items-center gap-2">
						<Avatar avatar={{ kind: 'animal', id: a.id }} size={64} title={a.label} />
						<figcaption class="text-center text-xs text-mute">{a.label}</figcaption>
					</figure>
				{/each}
			</div>
		</div>
		<div>
			<p class="eyebrow mb-4 text-mute">32 px · lobby a horní lišta</p>
			<div class="flex flex-wrap gap-2">
				{#each allSkins as s (s.id)}
					<Avatar avatar={{ kind: 'skin', id: s.id }} size={32} title={s.label} />
				{/each}
				{#each animals as a (a.id)}
					<Avatar avatar={{ kind: 'animal', id: a.id }} size={32} title={a.label} />
				{/each}
			</div>
		</div>
		<div>
			<p class="eyebrow mb-4 text-mute">128 px · výběr avatara</p>
			<div class="flex flex-wrap gap-5">
				{#each ['hoodie-black', 'beanie-orange', 'scarf-striped', 'bucket-hat'] as id (id)}
					<Avatar avatar={{ kind: 'skin', id }} size={128} />
				{/each}
				<Avatar avatar={{ kind: 'animal', id: 'lynx' }} size={128} />
				<Avatar avatar={{ kind: 'animal', id: 'owl' }} size={128} cosmetics={allCosmetics} />
			</div>
		</div>
		<div>
			<p class="eyebrow mb-4 text-mute">Kosmetika z odhalení</p>
			<div class="flex flex-wrap items-end gap-4">
				{#each cosmetics as c (c.id)}
					<figure class="flex w-24 flex-col items-center gap-2">
						<Avatar avatar={{ kind: 'skin', id: 'default-1' }} size={64} cosmetics={[c.id]} />
						<figcaption class="text-center text-xs text-mute">{c.label}</figcaption>
					</figure>
				{/each}
				<figure class="flex w-24 flex-col items-center gap-2">
					<Avatar avatar={{ kind: 'skin', id: 'default-1' }} size={64} cosmetics={allCosmetics} />
					<figcaption class="text-center text-xs text-mute">Všechno</figcaption>
				</figure>
			</div>
			<div class="mt-6 flex flex-wrap gap-3">
				{#each allSkins as s (s.id)}
					<Avatar avatar={{ kind: 'skin', id: s.id }} size={56} cosmetics={allCosmetics} title={s.label} />
				{/each}
			</div>
			<div class="mt-4 flex flex-wrap gap-3">
				{#each animals as a (a.id)}
					<Avatar avatar={{ kind: 'animal', id: a.id }} size={56} cosmetics={allCosmetics} title={a.label} />
				{/each}
				<Avatar avatar={{ kind: 'skin', id: 'neznamy-skin' }} size={56} title="Neznámé id" />
			</div>
		</div>
		<div class="paper flex flex-wrap items-center gap-3 rounded-2xl p-5">
			{#each allSkins.slice(0, 8) as s (s.id)}
				<Avatar avatar={{ kind: 'skin', id: s.id }} size={40} title={s.label} />
			{/each}
			{#each animals.slice(0, 4) as a (a.id)}
				<Avatar
					avatar={{ kind: 'animal', id: a.id }}
					size={40}
					cosmetics={['detectiveHat']}
					title={a.label}
				/>
			{/each}
		</div>
	</section>

	<section class="mt-12 grid items-start gap-10 lg:grid-cols-[2fr_1fr]">
		<div>
			<div class="flex flex-wrap items-center gap-8">
				<Countdown endsAt={ends} {from} size={96} />
				<div class="w-full max-w-64"><Countdown endsAt={ends} {from} variant="bar" /></div>
			</div>
			<p class="eyebrow mt-8 mb-4 text-mute">Odpočet · velikosti 44–180 px</p>
			<div id="countdowns" class="space-y-4">
				{#each ringSizes as size (size)}
					<div class="flex flex-wrap items-center gap-4">
						{#each ringTimes as t (t.s)}
							<Countdown endsAt={t.endsAt} {size} paused />
						{/each}
					</div>
				{/each}
			</div>
		</div>
		<div class="rounded-[1.6rem] bg-ink-2 p-6">
			<p class="eyebrow mb-4 text-mute">Vlastní klávesnice</p>
			<Keypad label="Ověřovací kód" />
		</div>
	</section>

	<section class="paper mt-14 grid gap-8 rounded-lg p-6 md:p-10 lg:grid-cols-12">
		<div class="lg:col-span-4">
			<Logo tone="paper" class="text-4xl" />
			<h2 class="mt-6 text-2xl font-semibold md:text-[1.75rem]">Kam volat</h2>
			<p class="mt-3 max-w-[60ch] text-[16px]/[1.6] text-print-2">
				Hovor na Linku bezpečí je zdarma a může být <span class="mark">anonymní</span>.
			</p>
			<p class="mt-3 text-[15.5px]">
				<a class="plink" href="/pro-skoly#zpracovani">Zpracování údajů</a>
			</p>
		</div>
		<div class="lg:col-span-8">
			<ul class="card divide-y divide-rule">
				{#each help as h (h.number)}
					<li class="flex flex-wrap items-baseline gap-x-4 px-5 py-4">
						<span class="num w-24 text-xl font-semibold">{h.number}</span>
						<span class="font-semibold">{h.label}</span>
						{#if 'note' in h}<span class="text-print-3">{h.note}</span>{/if}
					</li>
				{/each}
			</ul>
			<div class="card mt-4 border-l-4 border-l-signal px-5 py-4 text-print-2">
				Podezřelou zprávu nemažte, udělejte si snímek obrazovky.
			</div>
			<div class="mt-6 flex flex-wrap gap-3">
				<a class="pbtn" href="/start">Začít hodinu</a>
				<a class="pbtn pbtn-outline" href="/kontrola">Zkontrolovat zprávu</a>
			</div>
		</div>
	</section>
</main>
