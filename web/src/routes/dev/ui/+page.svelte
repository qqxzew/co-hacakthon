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
	import { animals, skins } from '$lib/content/catalog';

	const wearly = fixture<Scenario>('scenario-wearly-dpx');
	const family = fixture<Scenario>('scenario-family-newnumber');
	const bloxy = fixture<Scenario>('scenario-bloxy-giveaway');
	const vote = fixture<Scenario>('scenario-instaglam-vote');
	const tournament = fixture<Scenario>('scenario-vapor-tournament');
	let picked = $state<string[]>(['z5']);
	const ends = new Date(Date.now() + 23_000).toISOString();
	const from = new Date(Date.now() - 7_000).toISOString();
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

	<section class="mt-12 grid items-start gap-10 lg:grid-cols-[2fr_1fr]">
		<div>
			<p class="eyebrow mb-4 text-mute">Avatary (content/avatars.json)</p>
			<div class="flex flex-wrap gap-4">
				{#each skins as s (s.id)}
					<figure class="flex w-20 flex-col items-center gap-2">
						<Avatar avatar={{ kind: 'skin', id: s.id }} size={64} title={s.label} />
						<figcaption class="text-center text-xs text-mute">{s.label}</figcaption>
					</figure>
				{/each}
				{#each animals as a (a.id)}
					<figure class="flex w-20 flex-col items-center gap-2">
						<Avatar
							avatar={{ kind: 'animal', id: a.id }}
							size={64}
							title={a.label}
							cosmetics={a.id === 'owl' ? ['goldenLens'] : []}
						/>
						<figcaption class="text-center text-xs text-mute">{a.label}</figcaption>
					</figure>
				{/each}
			</div>
			<div class="mt-10 flex flex-wrap items-center gap-8">
				<Countdown endsAt={ends} {from} size={96} />
				<div class="w-full max-w-64"><Countdown endsAt={ends} {from} variant="bar" /></div>
			</div>
		</div>
		<div class="rounded-[1.6rem] bg-ink-2 p-6">
			<p class="eyebrow mb-4 text-mute">Vlastní klávesnice · nic se neukládá</p>
			<Keypad label="Ověřovací kód" />
		</div>
	</section>

	<section class="paper grain mt-14 rounded-2xl p-10">
		<p class="eyebrow text-print-3">Portál · „paper“</p>
		<Logo tone="paper" class="mt-3 text-5xl" />
		<h2 class="mt-6 max-w-3xl font-serif text-4xl leading-tight">
			Hodina, ve které vaše třída <span class="mark">naletí podvodníkům</span>. Bezpečně, a pak přesně uvidí
			jak.
		</h2>
		<div class="mt-6 flex gap-4">
			<a class="pbtn" href="/start">Začít hodinu</a>
			<a class="pbtn pbtn-outline" href="/kontrola">Zkontrolovat zprávu</a>
		</div>
	</section>
</main>
