<!--
  Live preview of a scenario with the same ScenarioView the game uses. Modes: read, tap (toggles
  flags; only when the content can have flags) and reveal (flags highlighted).
-->
<script lang="ts">
	import type { Scenario } from '$lib/api/types';
	import { admin as t } from '$lib/i18n/cs/admin';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';

	interface Props {
		scenario: Scenario | null;
		flagZoneIds: string[];
		canFlag?: boolean;
		/** Called with the new flag list when a zone is tapped in "tap" mode. */
		onFlags?: (ids: string[]) => void;
		title?: string;
	}
	let { scenario, flagZoneIds, canFlag = true, onFlags, title = t.editor.preview }: Props = $props();

	type Mode = 'read' | 'tap' | 'reveal';
	let mode = $state<Mode>('reveal');
	const modes = $derived<Mode[]>(canFlag ? ['read', 'tap', 'reveal'] : ['read']);
	const shown = $derived<Mode>(modes.includes(mode) ? mode : 'read');

	/** Empty text shows as "…", duplicate zone ids get a suffix, so a half-typed draft still renders. */
	const safe = $derived.by(() => {
		if (!scenario) return null;
		const seen: Record<string, true> = Object.create(null);
		const items = scenario.items
			.filter((it) => it.parts.length)
			.map((it, i) => ({
				...it,
				itemId: it.itemId || `i${i}`,
				parts: it.parts.map((p, j) => {
					let id = p.zoneId || `z${i}-${j}`;
					while (seen[id]) id += '_';
					seen[id] = true;
					return { ...p, zoneId: id, text: p.text.trim() ? p.text : '…' };
				})
			}));
		return { ...scenario, sender: { ...scenario.sender, name: scenario.sender.name || '…' }, items };
	});
	const hasText = $derived(!!safe?.items.some((i) => i.parts.some((p) => p.text !== '…')));

	function toggle(zoneId: string) {
		const next = flagZoneIds.includes(zoneId)
			? flagZoneIds.filter((z) => z !== zoneId)
			: [...flagZoneIds, zoneId];
		onFlags?.(next);
	}
</script>

<section class="card overflow-hidden" aria-label={title}>
	<header class="flex flex-wrap items-center justify-between gap-2 border-b border-rule px-4 py-2.5">
		<h2 class="text-[14px] font-semibold">{title}</h2>
		{#if modes.length > 1}
			<div class="flex rounded-md border border-rule p-0.5 text-[13px]" role="group" aria-label={title}>
				{#each modes as m (m)}
					<button
						type="button"
						class="min-h-9 pointer-coarse:min-h-11 rounded px-2.5 font-medium text-print-2"
						class:is-on={shown === m}
						aria-pressed={shown === m}
						onclick={() => (mode = m)}
					>
						{t.editor.previewModes[m]}
					</button>
				{/each}
			</div>
		{/if}
	</header>
	<div class="bg-paper-3/60 p-4 md:p-5">
		{#if safe && hasText}
			<div class="mx-auto max-w-[380px]">
				<ScenarioView
					scenario={safe}
					mode={shown}
					size="compact"
					flagZoneIds={canFlag ? flagZoneIds : []}
					selected={shown === 'tap' ? flagZoneIds : []}
					onTapZone={toggle}
				/>
			</div>
			{#if shown === 'tap'}<p class="ahint mt-3 text-center">{t.editor.previewTapHint}</p>{/if}
		{:else}
			<p class="py-16 text-center text-[14px] text-print-3">{t.editor.previewEmpty}</p>
		{/if}
	</div>
</section>

<style>
	.is-on {
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 0 0 0 1px var(--color-signal);
	}
</style>
