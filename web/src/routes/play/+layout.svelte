<!--
  The game shell ("lake"). On a phone the game fills the screen. From lg up it sits in a centred phone
  frame on the lake, with the wordmark and the room code as margin notes. The frame has a transform,
  so fixed overlays (probes, sheets, toasts) stay inside it instead of covering the whole desktop.
-->
<script lang="ts">
	import { page } from '$app/state';
	import { play as t } from '$lib/i18n/cs/play';
	import Logo from '$lib/ui/Logo.svelte';

	let { children } = $props();
	const code = $derived(page.params.code?.toUpperCase() ?? null);
</script>

<svelte:head>
	<meta name="theme-color" content="#0b1238" />
	<meta name="robots" content="noindex" />
</svelte:head>

<div class="lake ripple play-root">
	<aside class="side side-left" aria-hidden="true">
		<Logo class="text-[clamp(2.4rem,3.6vw,3.6rem)]" />
	</aside>

	<div class="frame">
		<div class="scroller">
			{@render children()}
		</div>
	</div>

	<aside class="side side-right" aria-hidden="true">
		{#if code}
			<p class="eyebrow text-mute">{t.entry.title}</p>
			<p class="mt-2 font-black wide num text-5xl tracking-[0.08em] text-bone">{code}</p>
		{/if}
	</aside>
</div>

<style>
	.play-root {
		min-height: 100dvh;
	}
	.frame {
		position: relative;
		min-height: 100dvh;
	}
	.scroller {
		display: flex;
		flex-direction: column;
		min-height: 100dvh;
	}
	.side {
		display: none;
	}

	@media (min-width: 1024px) {
		.play-root {
			display: grid;
			grid-template-columns: 1fr minmax(0, 430px) 1fr;
			align-items: center;
			gap: 4rem;
			padding: 1.5rem 2.5rem;
			height: 100dvh;
			overflow: hidden;
		}
		.frame {
			height: min(calc(100dvh - 3rem), 900px);
			min-height: 0;
			border-radius: 2.6rem;
			background: var(--color-ink);
			box-shadow:
				0 0 0 1px var(--color-line),
				0 0 0 10px color-mix(in oklab, var(--color-ink) 70%, black),
				0 0 0 11px var(--color-line),
				0 40px 80px -30px color-mix(in oklab, black 70%, transparent);
			overflow: hidden;
			/* containing block for position:fixed overlays */
			transform: translateZ(0);
		}
		.scroller {
			height: 100%;
			min-height: 0;
			overflow-y: auto;
			overscroll-behavior: contain;
			scrollbar-width: none;
		}
		.scroller::-webkit-scrollbar {
			display: none;
		}
		.side {
			display: block;
		}
		.side-left {
			justify-self: end;
			text-align: left;
			transform: rotate(-2deg);
		}
		.side-right {
			justify-self: start;
		}
	}
</style>
