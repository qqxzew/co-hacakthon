<!-- Round strip: index, kind, modifiers on the left; answered count and countdown on the right. -->
<script lang="ts">
	import type { RoundStartedHost } from '$lib/api/types';
	import Countdown from '$lib/ui/Countdown.svelte';
	import { clock } from '$lib/game/clock.svelte';
	import { common } from '$lib/i18n/cs/common';
	import { host as t } from '$lib/i18n/cs/host';
	import { vp } from './viewport.svelte';

	interface Props {
		round: RoundStartedHost;
		answered: number;
		players: number;
		live: boolean;
		paused: boolean;
	}
	let { round, answered, players, live, paused }: Props = $props();

	const from = $derived(new Date(Date.parse(round.unlockAt) - 1500).toISOString());
	const reading = $derived(live && clock.until(round.unlockAt) > 0);
	const ticks = $derived(Math.min(players, 40));
	const lit = $derived(players ? Math.round((answered / players) * ticks) : 0);
</script>

<header
	class="flex items-start justify-between gap-[calc(var(--u)*3)] px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.4)]"
>
	<div class="min-w-0">
		<p class="t-eyebrow text-mute">
			{t.quiz.round} <span class="num text-bone">{round.index}</span>
			{t.quiz.of} <span class="num">{round.total}</span>
		</p>
		<div class="mt-[calc(var(--u)*0.5)] flex flex-wrap items-center gap-[calc(var(--u)*1.2)]">
			<h2 class="t-xl font-black wide">{common.roundKinds[round.kind]}</h2>
			{#if round.secretLabel}
				<span class="chip border-pop text-pop">{t.quiz.secret}</span>
			{/if}
			{#each round.modifiers as m (m)}
				<span class="chip border-sky text-sky">{t.quiz.modifiers[m]}</span>
			{/each}
		</div>
	</div>

	<div class="flex shrink-0 items-center gap-[calc(var(--u)*2.4)]">
		<div class="text-right" aria-live="polite">
			<p class="leading-none">
				<span class="t-xl num font-black wide text-lure">{answered}</span><span
					class="t-md num font-bold text-mute"
				>
					/{players}
				</span>
			</p>
			<div class="mt-[calc(var(--u)*0.6)] flex justify-end gap-[3px]" aria-hidden="true">
				{#each Array.from({ length: ticks }, (_, i) => i) as i (i)}
					<span
						class="h-[calc(var(--u)*0.7)] w-[calc(var(--u)*0.42)] rounded-full transition-colors duration-300"
						class:bg-lure={i < lit}
						class:bg-ink-4={i >= lit}
					></span>
				{/each}
			</div>
			<p class="t-xs mt-[calc(var(--u)*0.3)] font-semibold text-mute">{t.quiz.answered}</p>
		</div>
		{#if live}
			<div class="relative">
				<Countdown endsAt={round.endsAt} {from} size={vp.px(9.5)} tick {paused} />
				{#if reading}
					<span
						class="t-xs absolute -bottom-[calc(var(--u)*2.2)] left-1/2 -translate-x-1/2 font-bold whitespace-nowrap text-blaze"
					>
						{t.quiz.reading}
					</span>
				{/if}
			</div>
		{/if}
	</div>
</header>

<style>
	.chip {
		font-size: calc(var(--u) * 1.15);
		font-weight: 800;
		letter-spacing: 0.12em;
		text-transform: uppercase;
		font-stretch: 112%;
		padding: 0.35em 0.8em;
		border-width: 2px;
		border-radius: 999px;
	}
</style>
