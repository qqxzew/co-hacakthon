<!-- Emoji from the class float up over everything. Purely decorative for screen readers. -->
<script lang="ts">
	import type { Burst } from '$lib/game/host.svelte';

	let { bursts }: { bursts: Burst[] } = $props();
</script>

<div class="pointer-events-none fixed inset-0 z-40 overflow-hidden" aria-hidden="true">
	{#each bursts as b (b.id)}
		<span class="burst" style="left:{b.x}%; --drift:{b.drift}">{b.emoji}</span>
	{/each}
</div>

<style>
	.burst {
		position: absolute;
		bottom: -12vh;
		font-size: calc(var(--u, 1vw) * 5.5);
		line-height: 1;
		animation: float-up 3.1s cubic-bezier(0.25, 0.6, 0.35, 1) forwards;
		filter: drop-shadow(0 0.15em 0.2em rgb(0 0 0 / 0.35));
	}
	@keyframes float-up {
		0% {
			transform: translate(0, 0) scale(0.6) rotate(0deg);
			opacity: 0;
		}
		12% {
			opacity: 1;
			transform: translate(calc(var(--drift) * 1vw), -14vh) scale(1.15) rotate(calc(var(--drift) * -10deg));
		}
		55% {
			transform: translate(calc(var(--drift) * -2vw), -60vh) scale(1) rotate(calc(var(--drift) * 8deg));
		}
		100% {
			transform: translate(calc(var(--drift) * 3vw), -112vh) scale(0.9) rotate(calc(var(--drift) * -6deg));
			opacity: 0;
		}
	}
	@media (prefers-reduced-motion: reduce) {
		.burst {
			animation: fade-only 2.4s forwards;
			bottom: 12vh;
		}
		@keyframes fade-only {
			0%,
			100% {
				opacity: 0;
			}
			20%,
			80% {
				opacity: 1;
			}
		}
	}
</style>
