<!--
  The reveal on the projector, advanced by the teacher (Space / →):
  3 s dark (a lure drops in on its line, so the frame never reads as a dead screen) → messages count → class counters → stats → teacher caught → points returned →
  podium → heroes → closing mark. Steps without data are skipped (see revealSteps()).
-->
<script lang="ts">
	import { fade } from 'svelte/transition';
	import type { HostGame } from '$lib/game/host.svelte';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { cosmeticLabel } from '$lib/content/catalog';
	import { host as t } from '$lib/i18n/cs/host';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import CountUp from './CountUp.svelte';
	import Lure from './Lure.svelte';
	import PoliceMark from './PoliceMark.svelte';
	import { vp } from './viewport.svelte';

	let { game, onAutoNext }: { game: HostGame; onAutoNext: () => void } = $props();

	const r = $derived(game.reveal);
	const step = $derived(game.revealStep);

	// Step 1: three seconds of black, then the first line (once the data is here).
	let blackDone = $state(false);
	$effect(() => {
		if (step !== 'black') return;
		blackDone = false;
		const timer = setTimeout(() => (blackDone = true), 3000);
		return () => clearTimeout(timer);
	});
	$effect(() => {
		if (step === 'black' && blackDone && r) onAutoNext();
	});

	const msg = $derived(r ? t.reveal.messages(r.messagesCount) : null);
	const shown = $derived(r ? r.counters.some((c) => c.share !== null) : false);
	const podium = $derived(
		r
			? [
					r.podium.find((p) => p.rank === 2),
					r.podium.find((p) => p.rank === 1),
					r.podium.find((p) => p.rank === 3)
				]
			: []
	);
	// Name the publisher, not the domain; unknown hosts fall back to the hostname.
	const publisher = (url: string) => {
		let h: string;
		try {
			h = new URL(url).hostname.replace(/^www\./, '');
		} catch {
			return url;
		}
		const pubs: Record<string, string> = t.reveal.publishers;
		const key = Object.keys(pubs).find((d) => h === d || h.endsWith(`.${d}`));
		return key ? pubs[key] : h;
	};
	const avatarOf = (nick: string) => game.players.find((p) => p.nick === nick) ?? null;
	const pct = (share: number) => `${Math.round(share * 10) * 10} %`;
</script>

{#key step}
	<section
		class="absolute inset-0"
		class:dark={step === 'black'}
		in:fade={{ duration: 450 }}
		out:fade={{ duration: 200 }}
	>
		{#if step === 'black' || !r}
			<div class="cue" aria-hidden="true">
				<div class="cue-lure"><Lure badge class="w-full" /></div>
			</div>
			<span class="sr-only">…</span>
		{:else if step === 'messages' && msg}
			<div class="relative grid h-full grid-cols-12 items-center px-[calc(var(--u)*5)]">
				<div class="col-span-11 col-start-2">
					<p class="t-lg font-extrabold semiwide text-mute animate-rise">{msg.pre}</p>
					<p
						class="num my-[calc(var(--u)*1)] text-[calc(var(--u)*19)] leading-[0.85] font-black wide text-lure host-pop"
						style="animation-delay:500ms"
					>
						<CountUp value={r.messagesCount} delay={700} duration={1800} />
					</p>
					<p class="t-lg max-w-[30ch] font-extrabold semiwide animate-rise" style="animation-delay:1600ms">
						{msg.post}
					</p>
				</div>
			</div>
		{:else if step === 'counters'}
			<div class="flex h-full flex-col justify-center px-[calc(var(--u)*6)]">
				<h2 class="t-xl font-black wide">{t.reveal.countersTitle}</h2>
				<ul class="mt-[calc(var(--u)*3)] space-y-[calc(var(--u)*1.8)]">
					{#each r.counters as c, i (c.label)}
						<li
							class="grid grid-cols-12 items-center gap-[calc(var(--u)*2)] animate-rise"
							style="animation-delay:{i * 450}ms"
						>
							<span class="t-md col-span-5 font-bold">{c.label}</span>
							{#if c.share !== null}
								<span class="col-span-5 h-[calc(var(--u)*2.6)] overflow-hidden rounded-full bg-ink-3">
									<span
										class="host-grow block h-full rounded-full bg-blaze"
										style="width:{Math.max(4, Math.round(c.share * 10) * 10)}%; animation-delay:{i * 450 +
											200}ms"
									></span>
								</span>
								<span class="t-lg num col-span-2 font-black wide">{pct(c.share)}</span>
							{:else}
								<span class="hatch col-span-7 h-[calc(var(--u)*2.6)] rounded-full" aria-hidden="true"></span>
							{/if}
						</li>
					{/each}
				</ul>
				{#if !shown}
					<p class="t-sm mt-[calc(var(--u)*3)] text-mute">{t.reveal.countersHidden}</p>
				{/if}
			</div>
		{:else if step === 'stats'}
			<div class="flex h-full flex-col justify-center px-[calc(var(--u)*6)]">
				<p class="t-eyebrow text-mute">{t.reveal.statsTitle}</p>
				{#each r.stats.slice(0, 3) as s, i (s.value + s.label)}
					<figure
						class="grid grid-cols-12 items-center gap-x-[calc(var(--u)*3)] animate-rise {i === 0
							? 'mt-[calc(var(--u)*1.6)] pb-[calc(var(--u)*2.4)]'
							: 'border-t border-line py-[calc(var(--u)*2)]'}"
						style="animation-delay:{i * 700}ms"
					>
						<p
							class="col-span-6 num font-black whitespace-nowrap semiwide {i === 0
								? 't-huge text-blaze'
								: 't-lg text-sky'}"
						>
							{s.value}
						</p>
						<figcaption class="col-span-6">
							<span class="{i === 0 ? 't-md' : 't-sm'} block max-w-[30ch] font-bold">{nbsp(s.label)}</span>
							<span class="t-xs mt-[calc(var(--u)*0.6)] block text-mute">
								{t.reveal.source}: {publisher(s.sourceUrl)}
							</span>
						</figcaption>
					</figure>
				{/each}
			</div>
		{:else if step === 'teacher' && r.teacherCaught}
			{@const who = avatarOf(r.teacherCaught.nick)}
			<div class="grid h-full grid-cols-12 items-center gap-[calc(var(--u)*3)] px-[calc(var(--u)*6)]">
				<div class="col-span-4 flex justify-center">
					{#if who}
						<span class="host-pop">
							<Avatar avatar={who.avatar} cosmetics={who.cosmetics} size={vp.px(24)} title={who.nick} />
						</span>
					{/if}
				</div>
				<div class="col-span-8">
					<p class="t-eyebrow text-lure">{t.reveal.teacherKicker}</p>
					<p class="t-huge mt-[calc(var(--u)*1)] font-black wide animate-rise">{r.teacherCaught.nick}</p>
					<p
						class="t-lg mt-[calc(var(--u)*2)] font-extrabold semiwide text-blaze animate-rise"
						style="animation-delay:900ms"
					>
						{t.reveal.teacherFell(r.teacherCaught.fell)}
					</p>
				</div>
			</div>
		{:else if step === 'points'}
			<div class="flex h-full flex-col justify-center px-[calc(var(--u)*6)]">
				<h2 class="t-lg max-w-[28ch] font-extrabold semiwide">{t.reveal.pointsTitle}</h2>
				{#if r.pointsReturned !== null}
					<p class="t-mega mt-[calc(var(--u)*2)] font-black wide text-lure">
						<CountUp value={r.pointsReturned} prefix="+" delay={400} duration={2000} />
					</p>
					<p class="t-md mt-[calc(var(--u)*0.8)] font-bold text-mute">{t.reveal.pointsClass}</p>
				{/if}
				<p
					class="t-md mt-[calc(var(--u)*3)] font-extrabold semiwide text-blaze animate-rise"
					style="animation-delay:1800ms"
				>
					{t.reveal.pointsBonus(r.bonusPerProbe)}
				</p>
			</div>
		{:else if step === 'podium'}
			<div
				class="flex h-full flex-col px-[calc(var(--u)*6)] pt-[calc(var(--u)*3)] pb-[max(calc(var(--u)*3),5.5rem)]"
			>
				<h2 class="t-xl font-black wide">{t.reveal.podiumTitle}</h2>
				<div class="mt-auto grid grid-cols-3 items-end gap-[calc(var(--u)*2.4)]">
					{#each podium as p, i (i)}
						{#if p}
							{@const h = p.rank === 1 ? 19 : p.rank === 2 ? 14 : 10}
							{@const delay = p.rank === 1 ? 1600 : p.rank === 2 ? 800 : 0}
							<div class="flex flex-col items-center">
								<span class="host-pop" style="animation-delay:{delay + 500}ms">
									<Avatar
										avatar={p.avatar}
										cosmetics={p.cosmetics}
										size={vp.px(p.rank === 1 ? 10 : 7.6)}
										title={p.nick}
									/>
								</span>
								<p
									class="t-md mt-[calc(var(--u)*1)] max-w-full truncate text-center font-black semiwide animate-rise"
									style="animation-delay:{delay + 600}ms"
								>
									{p.nick}
								</p>
								<p class="t-sm num font-bold text-mute"><CountUp value={p.score} delay={delay + 700} /></p>
								<div
									class="host-up mt-[calc(var(--u)*1)] grid w-full place-items-start justify-center rounded-t-[calc(var(--u)*1.4)] pt-[calc(var(--u)*1)] {p.rank ===
									1
										? 'bg-lure text-ink'
										: p.rank === 2
											? 'bg-sky text-ink'
											: 'bg-blaze text-ink'}"
									style="height:calc(var(--u) * {h}); animation-delay:{delay}ms"
								>
									<span class="t-huge num font-black wide">{p.rank}</span>
								</div>
							</div>
						{:else}
							<div></div>
						{/if}
					{/each}
				</div>
			</div>
		{:else if step === 'heroes'}
			<div class="flex h-full flex-col justify-center px-[calc(var(--u)*6)]">
				<h2 class="t-xl font-black wide">{t.reveal.heroesTitle}</h2>
				<ul class="mt-[calc(var(--u)*3)] flex flex-wrap gap-[calc(var(--u)*3)]">
					{#each r.heroes as h, i (h.nick)}
						{@const who = avatarOf(h.nick)}
						<li
							class="flex items-center gap-[calc(var(--u)*1.6)] animate-rise"
							style="animation-delay:{i * 400}ms"
						>
							{#if who}
								<Avatar avatar={who.avatar} cosmetics={[h.badge]} size={vp.px(9)} title={h.nick} />
							{/if}
							<div>
								<p class="t-lg font-black semiwide">{h.nick}</p>
								<p class="t-sm mt-[calc(var(--u)*0.3)] font-bold text-lure">{cosmeticLabel(h.badge)}</p>
							</div>
						</li>
					{/each}
				</ul>
			</div>
		{:else if step === 'brand'}
			<div class="relative grid h-full place-items-center">
				<div class="flex flex-col items-center">
					<Logo class="t-huge" />
					<div class="mt-[calc(var(--u)*4)] animate-rise" style="animation-delay:900ms"><PoliceMark /></div>
				</div>
				<p
					class="t-md absolute bottom-[calc(var(--u)*5)] left-1/2 -translate-x-1/2 font-extrabold semiwide whitespace-nowrap text-lure animate-rise"
					style="animation-delay:2200ms"
				>
					{t.reveal.brandPhones}
				</p>
			</div>
		{/if}
	</section>
{/key}

<style>
	.dark {
		background: radial-gradient(ellipse at 50% 115%, var(--color-ink) 0%, #02040f 62%);
	}
	/* The line hangs from the top edge; the lure's nose (20 % / 47 % of its box) sits on its end. */
	.cue {
		position: absolute;
		top: 0;
		left: 50%;
		width: 2px;
		height: 40%;
		background: linear-gradient(
			to bottom,
			transparent,
			color-mix(in oklab, var(--color-bone) 50%, transparent)
		);
		transform-origin: top center;
		animation:
			cue-drop 1.6s var(--ease-out-quint) 0.3s both,
			cue-sway 5s ease-in-out 1.9s infinite;
	}
	.cue-lure {
		position: absolute;
		top: calc(100% - var(--u) * 3.56);
		left: calc(var(--u) * -2.8);
		width: calc(var(--u) * 14);
	}
	@keyframes cue-drop {
		from {
			opacity: 0;
			translate: 0 -60%;
		}
		to {
			opacity: 0.8;
			translate: 0 0;
		}
	}
	@keyframes cue-sway {
		0%,
		100% {
			rotate: 1.2deg;
		}
		50% {
			rotate: -1.2deg;
		}
	}
	.hatch {
		background: repeating-linear-gradient(
			-45deg,
			var(--color-ink-3) 0 10px,
			color-mix(in oklab, var(--color-ink-3) 40%, transparent) 10px 20px
		);
	}
</style>
