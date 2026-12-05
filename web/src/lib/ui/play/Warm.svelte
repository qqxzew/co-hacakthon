<!-- Warm phase: 3Z, help lines, the anonymous "chci si promluvit", and a way back to the story. -->
<script lang="ts">
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import HelpNumbers from './HelpNumbers.svelte';
	import TopBar from './TopBar.svelte';

	let { game, onReplay }: { game: PlayerGame; onReplay?: () => void } = $props();
	const colors = ['var(--color-alarm)', 'var(--color-blaze)', 'var(--color-lure)'];
</script>

<section class="flex flex-1 flex-col">
	<TopBar {game} score={false} />

	<ol class="mt-1 flex flex-col gap-1.5 px-5">
		{#each t.warm.rule as word, i (word)}
			<li class="z" style="--c:{colors[i]}; --i:{i}">
				<span class="word">{word}</span>
				<span class="hint">{t.warm.ruleHints[i]}</span>
			</li>
		{/each}
	</ol>

	<div class="mt-5 px-5">
		<h2 class="eyebrow mb-3 text-mute">{t.warm.numbers}</h2>
		<HelpNumbers />
	</div>

	<div class="mt-auto flex flex-col gap-2 px-5 pt-5 pb-[max(1rem,env(safe-area-inset-bottom))]">
		<button type="button" class="btn btn-lg w-full talk" onclick={() => game.requestHelp()}>
			<Icon name="hand" size={22} />{t.warm.talk}
		</button>
		{#if onReplay}
			<button type="button" class="btn btn-ghost w-full" onclick={onReplay}>{t.warm.replay}</button>
		{/if}
	</div>
</section>

<style>
	.z {
		display: flex;
		flex-direction: column;
		padding: 0.6rem 0.95rem 0.65rem;
		border-radius: 1.1rem;
		background: var(--color-ink-2);
		box-shadow: inset 5px 0 0 var(--c);
		animation: rise 0.45s var(--ease-out-quint) both;
		animation-delay: calc(var(--i) * 0.12s);
	}
	.word {
		font-size: 1.9rem;
		line-height: 1;
		font-weight: 900;
		font-stretch: 125%;
		color: var(--c);
	}
	.hint {
		margin-top: 0.15rem;
		font-size: 0.92rem;
		font-weight: 600;
		color: var(--color-mute);
	}
	.talk {
		--btn-bg: var(--color-sky);
		--btn-edge: color-mix(in oklab, var(--color-sky) 55%, black);
	}
	@media (prefers-reduced-motion: reduce) {
		.z {
			animation: none;
		}
	}
</style>
