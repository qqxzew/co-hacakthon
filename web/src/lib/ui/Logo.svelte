<!--
  Wordmark. The caron over the "c" is drawn separately (you can't colour half a glyph) and tilted a
  little, like a hook hanging on the word.
-->
<script lang="ts">
	interface Props {
		tone?: 'lake' | 'paper';
		short?: boolean;
		class?: string;
	}
	let { tone = 'lake', short = false, class: klass = '' }: Props = $props();
</script>

<span
	class="wordmark inline-block font-black wide leading-[1.04] tracking-tight select-none {klass}"
	class:text-bone={tone === 'lake'}
	class:text-print={tone === 'paper'}
	aria-label={short ? 'Háček' : 'Hodina s háčkem'}
	role="img"
>
	{#if !short}<span class="whitespace-nowrap" aria-hidden="true">hodina s</span>{' '}{/if}<span
		class="whitespace-nowrap"
		aria-hidden="true"
	>
		há<span class="relative inline-block">
			c<svg
				class="caron absolute left-1/2"
				viewBox="0 0 24 14"
				fill="none"
				stroke-linecap="round"
				stroke-linejoin="round"
				aria-hidden="true"
			>
				<path d="M3 3 L12 11 L21 3" stroke-width="4.2" />
				<path d="M21 3 L21 7.5" stroke-width="3" />
			</svg>
		</span>{short ? 'ek' : 'kem'}
	</span>
</span>

<style>
	.caron {
		width: 0.62em;
		top: -0.07em;
		transform: translateX(-50%) rotate(-8deg);
		transform-origin: 50% 80%;
	}
	.text-bone .caron path {
		stroke: var(--color-lure);
	}
	.text-print .caron path {
		stroke: var(--color-signal);
	}
	.wordmark:hover .caron {
		animation: dangle 0.9s var(--ease-spring);
	}
	@keyframes dangle {
		0% {
			transform: translateX(-50%) rotate(-8deg);
		}
		35% {
			transform: translateX(-50%) rotate(10deg);
		}
		70% {
			transform: translateX(-50%) rotate(-4deg);
		}
		100% {
			transform: translateX(-50%) rotate(-8deg);
		}
	}
</style>
