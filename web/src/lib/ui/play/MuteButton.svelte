<script lang="ts">
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';

	let { game }: { game: PlayerGame } = $props();
</script>

{#if game.soundOn}
	<button
		type="button"
		class="mute"
		aria-pressed={game.muted}
		aria-label={game.muted ? t.unmute : t.mute}
		onclick={() => game.toggleMute()}
	>
		<Icon name="volume" size={20} />
		{#if game.muted}<span class="slash" aria-hidden="true"></span>{/if}
	</button>
{/if}

<style>
	.mute {
		position: relative;
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 0.9rem;
		color: var(--color-mute);
		-webkit-tap-highlight-color: transparent;
	}
	.mute:active {
		background: var(--color-ink-2);
	}
	.slash {
		position: absolute;
		width: 1.6rem;
		height: 2px;
		background: var(--color-alarm);
		transform: rotate(-45deg);
		border-radius: 2px;
	}
</style>
