<!--
  "Najdi háčky": the reader marks the zones that feel off, then reveals the hooks.
  One button toggles reveal ↔ retry, so keyboard focus never gets lost; the result is announced
  through a live region. Nothing is sent anywhere: this is a local exercise.
-->
<script lang="ts">
	import type { Id, Scenario, Zone } from '$lib/api/types';
	import { articles } from '$lib/i18n/cs/articles';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { typo } from './util';

	interface Props {
		scenario: Scenario;
		flagZoneIds: Id[];
		/** id of the section the "Proč to funguje" link jumps to */
		whyId?: string;
		class?: string;
	}
	let { scenario, flagZoneIds, whyId = 'proc', class: klass = '' }: Props = $props();
	const t = articles.detail.game;

	let picked = $state<Id[]>([]);
	let revealed = $state(false);

	const zones = $derived(new Map(scenario.items.flatMap((i) => i.parts).map((z) => [z.zoneId, z])));
	const flags = $derived(flagZoneIds.filter((id) => zones.has(id)));
	const total = $derived(flags.length);
	const found = $derived(picked.filter((z) => flags.includes(z)).length);
	const extra = $derived(picked.length - found);
	const flagZones = $derived(flags.map((id) => zones.get(id)).filter((z): z is Zone => !!z));

	function toggle(id: Id) {
		if (revealed) return;
		picked = picked.includes(id) ? picked.filter((x) => x !== id) : [...picked, id];
	}
	function onButton() {
		if (revealed) {
			picked = [];
			revealed = false;
		} else {
			revealed = true;
		}
	}
</script>

<section class="trap {klass}" class:is-revealed={revealed} aria-labelledby="trap-h">
	<h2 id="trap-h" class="text-lg font-semibold">{t.title}</h2>
	{#if total > 0 && !revealed}
		<p class="mt-1 text-[15px] leading-snug text-print-2">{typo(t.intro)}</p>
	{/if}

	<div class="device mt-4">
		{#if total > 0}
			<ScenarioView
				{scenario}
				mode={revealed ? 'reveal' : 'tap'}
				selected={picked}
				flagZoneIds={revealed ? flags : []}
				onTapZone={toggle}
			/>
		{:else}
			<ScenarioView {scenario} mode="read" />
		{/if}
	</div>

	{#if total > 0}
		{#if revealed}
			<ul class="mt-3 flex flex-wrap gap-x-4 gap-y-1.5 text-[13px] text-print-2" aria-hidden="true">
				{#if found > 0}
					<li class="flex items-center gap-1.5"><span class="sw sw-found"></span>{t.legendFound}</li>
				{/if}
				{#if found < total}
					<li class="flex items-center gap-1.5"><span class="sw sw-missed"></span>{t.legendMissed}</li>
				{/if}
				{#if extra > 0}
					<li class="flex items-center gap-1.5"><span class="sw sw-extra"></span>{t.legendExtra}</li>
				{/if}
			</ul>
		{/if}

		<div class="mt-4 border-t border-rule pt-4">
			<div aria-live="polite" aria-atomic="true">
				{#if revealed}
					<p class="text-xl font-semibold">{t.result(found, total)}</p>
					{#if extra > 0}<p class="mt-1 text-[15px] text-print-2">{t.extra(extra)}</p>{/if}
				{:else}
					<p class="num text-[15px] text-print-2">{t.picked(picked.length)}</p>
				{/if}
			</div>

			<div class="mt-4 flex flex-wrap items-center gap-x-5 gap-y-3">
				<button type="button" class="pbtn {revealed ? 'pbtn-outline' : ''}" onclick={onButton}>
					{#if revealed}
						<Icon name="refresh" size={18} />{t.retry}
					{:else}
						<Icon name="eye" size={18} />{t.reveal}
					{/if}
				</button>
				{#if revealed}
					<a href="#{whyId}" class="plink inline-flex min-h-11 items-center text-[15px] font-semibold">
						{t.next}
					</a>
				{/if}
			</div>
		</div>

		{#if revealed}
			<div class="mt-5">
				<h3 class="text-[14px] font-semibold text-print-2">{t.flagsTitle}</h3>
				<ol class="mt-2.5 space-y-2">
					{#each flagZones as z (z.zoneId)}
						{@const hit = picked.includes(z.zoneId)}
						<li class="flex items-start gap-2.5 text-[15px] leading-snug">
							<span
								class="mt-0.5 grid size-5 shrink-0 place-items-center rounded {hit
									? 'bg-signal text-white'
									: 'border border-dashed border-warn text-warn'}"
								aria-hidden="true"
							>
								{#if hit}<Icon name="check" size={13} stroke={3} />{/if}
							</span>
							<span class="min-w-0">
								<span class="line-clamp-2 font-phone">„{z.text}“</span>
								<span class="sr-only">: {hit ? t.flagFound : t.flagMissed}</span>
							</span>
						</li>
					{/each}
				</ol>
			</div>
		{/if}
	{/if}
</section>

<style>
	.device {
		border-radius: 24px;
		box-shadow:
			0 0 0 1px var(--color-rule),
			0 2px 8px rgb(15 29 54 / 0.08);
	}

	/* Tap mode: a quiet underline in the bubble's text colour marks what can be tapped (so it shows on
	   dark bubbles too); a selection is solid blue. */
	.trap :global(.zone-btn:not(:disabled):not(.is-selected)) {
		box-shadow: inset 0 -0.12em 0 color-mix(in oklab, currentColor 45%, transparent);
	}
	.trap :global(.zone-btn:hover:not(:disabled)) {
		background: color-mix(in oklab, var(--color-signal) 14%, transparent);
	}
	.trap :global(.zone.is-selected) {
		background: var(--color-signal) !important;
		color: #fff !important;
		box-shadow: 0 0 0 0.15em var(--color-signal);
		text-decoration-color: #fff;
	}

	/* Reveal: found = solid blue, missed = red dashed frame, wrongly marked = dotted underline. */
	.trap.is-revealed :global(.zone.is-flag.is-selected) {
		background: var(--color-signal) !important;
		color: #fff !important;
		box-shadow: 0 0 0 0.15em var(--color-signal);
	}
	.trap.is-revealed :global(.zone.is-flag:not(.is-selected)) {
		background: color-mix(in oklab, var(--color-warn) 14%, transparent);
		color: inherit;
		box-shadow: none;
		outline: 2px dashed var(--color-warn);
		outline-offset: 1px;
		text-decoration-color: currentColor;
	}
	.trap.is-revealed :global(.zone.is-selected:not(.is-flag)) {
		background: transparent !important;
		color: inherit !important;
		box-shadow: none;
		opacity: 0.75;
		text-decoration: underline dotted;
		text-decoration-thickness: 2px;
		text-underline-offset: 0.2em;
	}

	.sw {
		display: inline-block;
		width: 1.5em;
		height: 0.85em;
		border-radius: 3px;
	}
	.sw-found {
		background: var(--color-signal);
	}
	.sw-missed {
		background: color-mix(in oklab, var(--color-warn) 14%, transparent);
		outline: 2px dashed var(--color-warn);
		outline-offset: -1px;
	}
	.sw-extra {
		border-bottom: 2px dotted var(--color-print-2);
		border-radius: 0;
		height: 0.6em;
	}
</style>
