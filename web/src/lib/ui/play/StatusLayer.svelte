<!-- Connection banner, pause overlay and toasts. Sits above the game, below probes. -->
<script lang="ts">
	import { fly, fade } from 'svelte/transition';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { common } from '$lib/i18n/cs/common';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';

	let { game }: { game: PlayerGame } = $props();
	const reconnecting = $derived(
		game.joined && (game.status === 'reconnecting' || game.status === 'connecting')
	);
</script>

{#if reconnecting}
	<div
		class="fixed inset-x-0 top-0 z-[70] flex items-center justify-center gap-2 bg-blaze px-4 pt-[max(0.5rem,env(safe-area-inset-top))] pb-2 text-sm font-bold text-ink"
		role="status"
		transition:fly={{ y: -40, duration: 220 }}
	>
		<Icon name="wifi-off" size={18} />
		{common.connection.reconnecting}
	</div>
{/if}

{#if game.paused && game.joined && !game.fatal}
	<div
		class="fixed inset-0 z-[65] grid place-items-center bg-ink/85 px-8 backdrop-blur-sm"
		role="alertdialog"
		aria-modal="true"
		aria-labelledby="paused-title"
		transition:fade={{ duration: 180 }}
	>
		<div class="text-center">
			<span class="pause-mark mx-auto" aria-hidden="true"><i></i><i></i></span>
			<h2 id="paused-title" class="mt-6 text-5xl font-black wide">{t.paused.title}</h2>
			<p class="mt-2 text-lg text-mute">{t.paused.body}</p>
		</div>
	</div>
{/if}

<div
	class="pointer-events-none fixed inset-x-0 bottom-[calc(6.5rem+env(safe-area-inset-bottom))] z-[75] flex flex-col items-center gap-2 px-4"
	aria-live="polite"
>
	{#each game.toasts as toast (toast.id)}
		<div class="toast toast-{toast.kind}" in:fly={{ y: 16, duration: 220 }} out:fade={{ duration: 160 }}>
			{toast.text}
		</div>
	{/each}
</div>

<style>
	.pause-mark {
		display: flex;
		gap: 0.7rem;
		justify-content: center;
	}
	.pause-mark i {
		width: 1.1rem;
		height: 4rem;
		border-radius: 0.4rem;
		background: var(--color-sky);
		animation: breathe 1.6s ease-in-out infinite;
	}
	.pause-mark i:last-child {
		animation-delay: 0.2s;
	}
	@keyframes breathe {
		50% {
			opacity: 0.4;
		}
	}
	.toast {
		max-width: 22rem;
		padding: 0.7rem 1.1rem;
		border-radius: 1rem;
		background: var(--color-ink-3);
		box-shadow:
			0 0 0 1px var(--color-line),
			0 12px 30px -12px color-mix(in oklab, black 70%, transparent);
		font-weight: 700;
		font-size: 0.95rem;
		text-align: center;
	}
	.toast-good {
		background: var(--color-ok);
		color: var(--color-ink);
		box-shadow: 0 5px 0 0 var(--color-ok-deep);
	}
	.toast-bad {
		background: var(--color-alarm);
		color: var(--color-ink);
		box-shadow: 0 5px 0 0 var(--color-alarm-deep);
	}
</style>
