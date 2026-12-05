<!-- Opens right after "Stalo se mi to / chci si promluvit" (the anonymous HelpRequest is already sent). -->
<script lang="ts">
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import HelpNumbers from './HelpNumbers.svelte';

	let { game }: { game: PlayerGame } = $props();
</script>

<section
	class="flex flex-1 flex-col px-5 pt-[max(1.2rem,env(safe-area-inset-top))] pb-[max(1rem,env(safe-area-inset-bottom))]"
>
	<button type="button" class="back" onclick={() => (game.showHelp = false)}>
		<Icon name="arrow-left" size={18} stroke={2.6} />{t.help.back}
	</button>
	<h1 class="mt-5 text-[2.6rem] leading-none font-black wide">{t.help.title}</h1>
	<div class="mt-5">
		<HelpNumbers kidsFirst />
	</div>
	<p class="mt-6 flex items-center gap-3 text-lg leading-snug font-bold">
		<span class="step"><Icon name="users" size={18} /></span>{t.help.first}
	</p>
	<p class="mt-2 pl-[2.65rem] text-mute">{t.help.quick}</p>
	<p class="mt-auto pt-8 text-sm text-mute">{t.help.body}</p>
</section>

<style>
	.back {
		display: inline-flex;
		align-items: center;
		gap: 0.4rem;
		align-self: flex-start;
		min-height: 2.75rem;
		padding: 0 0.9rem 0 0.7rem;
		border-radius: 999px;
		background: var(--color-ink-2);
		font-weight: 800;
	}
	.step {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 1.9rem;
		height: 1.9rem;
		border-radius: 0.6rem;
		background: var(--color-lure);
		color: var(--color-ink);
		font-weight: 900;
	}
</style>
