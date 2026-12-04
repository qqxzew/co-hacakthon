<!--
  A clipped preview of an article's example message, like a screenshot pinned in the margin.
  Shows the scenario up to the first incoming message, fades out at the bottom. Decorative: the
  article title and lead next to it carry the meaning, so it is hidden from screen readers.
-->
<script lang="ts">
	import type { Scenario } from '$lib/api/types';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';

	interface Props {
		scenario: Scenario;
		/** Max height of the clipping, in rem. */
		height?: number;
		/** How many items to keep (default: up to and including the first incoming one). */
		items?: number;
		size?: 'compact' | 'phone';
		tilt?: number;
		/** Fade the bottom out (a clipping). Off when the whole conversation fits. */
		fade?: boolean;
		class?: string;
	}
	let {
		scenario,
		height = 11,
		items,
		size = 'compact',
		tilt = 0,
		fade = true,
		class: klass = ''
	}: Props = $props();

	const clipped = $derived.by(() => {
		const firstThem = scenario.items.findIndex((i) => i.from !== 'me');
		const n = items ?? Math.max(1, firstThem + 1);
		return { ...scenario, items: scenario.items.slice(0, n) };
	});
</script>

<div
	class="clip pointer-events-none select-none {klass}"
	class:fade
	style="--h: {height}rem; --tilt: {tilt}deg"
	aria-hidden="true"
>
	<ScenarioView scenario={clipped} {size} mode="read" />
</div>

<style>
	.clip {
		max-height: var(--h);
		overflow: hidden;
		border-radius: 1.2em;
		transform: rotate(var(--tilt));
	}
	.clip.fade {
		-webkit-mask-image: linear-gradient(to bottom, #000 68%, transparent);
		mask-image: linear-gradient(to bottom, #000 68%, transparent);
	}
	/* A clipping skips the phone chrome so the message itself is visible: no lock-screen clock,
	   a smaller SMS avatar. */
	.clip :global(.lock-time),
	.clip :global(.lock-date) {
		display: none;
	}
	.clip :global(.lock) {
		padding-top: 0.8em;
	}
	.clip :global(.sms-head .sv-ava.big) {
		width: 2.2em;
		height: 2.2em;
		font-size: 0.8em;
	}
</style>
