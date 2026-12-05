<!--
  An explanatory figure: a real scam message with a small numbered marker after each signal and a
  numbered list of short labels underneath. The markers are a CSS counter, so they follow the
  message's own reading order.
-->
<script lang="ts">
	import type { Id, Scenario } from '$lib/api/types';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { nbsp } from './nbsp';

	interface Note {
		zone: Id;
		note: string;
	}
	interface Props {
		scenario: Scenario;
		notes: Note[];
		caption?: string;
		class?: string;
	}
	let { scenario, notes, caption, class: klass = '' }: Props = $props();

	let phone = $state<HTMLDivElement>();
	/** Zone ids in DOM order, so the list numbers match the counter markers. */
	let order = $state<string[]>([]);
	$effect(() => {
		if (!phone) return;
		order = [...phone.querySelectorAll<HTMLElement>('[data-zone]')].map((el) => el.dataset.zone ?? '');
	});
	const ordered = $derived(
		order.length
			? notes
					.filter((n) => order.includes(n.zone))
					.sort((a, b) => order.indexOf(a.zone) - order.indexOf(b.zone))
			: notes
	);
</script>

<figure class="fig @container {klass}">
	{#if caption}
		<figcaption class="mx-auto mb-4 max-w-[46ch] text-center text-[15.5px] leading-snug font-medium text-print">
			{nbsp(caption)}
		</figcaption>
	{/if}

	<div
		class="grid justify-items-center gap-5 @lg:grid-cols-[300px_1fr] @lg:items-center @lg:justify-items-start @lg:gap-6"
	>
		<div
			bind:this={phone}
			class="screen w-full max-w-[300px] overflow-hidden rounded-xl border border-rule bg-paper shadow-sm"
		>
			<ScenarioView {scenario} size="compact" mode="reveal" flagZoneIds={notes.map((n) => n.zone)} />
		</div>

		<ol class="w-full max-w-[300px] space-y-3 @lg:max-w-none">
			{#each ordered as n, i (n.zone)}
				<li class="flex items-start gap-2.5 text-[14.5px] leading-snug font-medium text-print">
					<span class="pin num mt-px shrink-0">{i + 1}</span>{nbsp(n.note)}
				</li>
			{/each}
		</ol>
	</div>
</figure>

<style>
	.screen {
		counter-reset: flag;
	}
	/* No game highlight: the text stays as the scammer wrote it, a numbered marker follows it. */
	.fig :global(.zone.is-flag) {
		background: none;
		box-shadow: none;
		counter-increment: flag;
	}
	.fig :global(.zone.is-flag:not(.kind-link)) {
		color: inherit;
	}
	.fig :global(.zone.is-flag::after) {
		content: counter(flag);
		display: inline-grid;
		place-items: center;
		width: 18px;
		height: 18px;
		margin-left: 0.3em;
		border-radius: 999px;
		background: var(--color-signal);
		color: #fff;
		font-family: var(--font-sans);
		font-size: 11px;
		font-weight: 600;
		line-height: 1;
		vertical-align: 0.1em;
		font-variant-numeric: tabular-nums;
	}
	.pin {
		display: inline-grid;
		place-items: center;
		width: 22px;
		height: 22px;
		border-radius: 999px;
		background: var(--color-signal);
		color: #fff;
		font-size: 12px;
		font-weight: 600;
		line-height: 1;
	}
</style>
