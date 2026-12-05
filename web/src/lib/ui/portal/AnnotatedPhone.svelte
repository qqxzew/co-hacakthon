<!--
  An explanatory figure: a real scam message with a small numbered marker after each signal and a
  numbered list of short labels. Wide containers put the list beside the phone, narrow ones under it.
  The markers are a CSS counter, so they follow the message's own reading order.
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
	<div class="grid gap-6 @xl:grid-cols-[1fr_320px] @xl:items-start @xl:gap-10">
		<div
			bind:this={phone}
			class="screen mx-auto w-full max-w-[320px] overflow-hidden rounded-xl border border-rule bg-paper shadow-sm @xl:col-start-2 @xl:row-start-1"
		>
			<ScenarioView {scenario} mode="reveal" flagZoneIds={notes.map((n) => n.zone)} />
		</div>
		<ol class="mx-auto w-full max-w-[320px] space-y-3 @xl:col-start-1 @xl:row-start-1 @xl:max-w-none">
			{#each ordered as n, i (n.zone)}
				<li class="flex items-start gap-2.5 text-[15px] leading-snug font-medium text-print">
					<span class="pin num mt-px shrink-0">{i + 1}</span>{nbsp(n.note)}
				</li>
			{/each}
		</ol>
	</div>

	{#if caption}
		<figcaption class="mx-auto mt-4 max-w-[320px] text-[13px] leading-snug text-print-3 @xl:mr-0">
			{nbsp(caption)}
		</figcaption>
	{/if}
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
