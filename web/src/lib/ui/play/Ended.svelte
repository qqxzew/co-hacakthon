<!-- After the lesson. The hub is done; links to the portal stay useful. -->
<script lang="ts">
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';

	let { game, onReplay }: { game: PlayerGame; onReplay?: () => void } = $props();
</script>

<section
	class="flex flex-1 flex-col items-center px-6 pt-[max(3rem,env(safe-area-inset-top))] pb-[max(1rem,env(safe-area-inset-bottom))] text-center"
>
	<Avatar avatar={game.me?.avatar} cosmetics={game.me?.cosmetics ?? []} size={120} />
	{#if game.me}<p class="mt-3 text-lg font-bold text-mute">{game.me.nick}</p>{/if}
	<h1 class="mt-6 text-[2.8rem] leading-none font-black wide">{t.ended.title}</h1>

	<div class="mt-auto flex w-full flex-col gap-2 pt-10">
		{#if onReplay}
			<button type="button" class="btn btn-lg w-full" onclick={onReplay}>{t.ended.replay}</button>
		{/if}
		<a class="btn btn-bone w-full" href="/kontrola"><Icon name="search" size={20} />{t.ended.check}</a>
		<a class="btn btn-ghost w-full" href="/pomoc">{t.ended.help}</a>
	</div>
</section>
