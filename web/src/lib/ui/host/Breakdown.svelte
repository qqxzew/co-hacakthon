<!--
  The ≤ 3-line explanation after a common round: which trick, and how to spot it.
  `row` puts the trick beside the lines, for screens where height is short (blitz results).
-->
<script lang="ts">
	import type { Breakdown } from '$lib/api/types';
	import { common } from '$lib/i18n/cs/common';
	import { host as t } from '$lib/i18n/cs/host';

	let {
		breakdown,
		compact = false,
		row = false
	}: { breakdown: Breakdown; compact?: boolean; row?: boolean } = $props();
	const small = $derived(compact || row);
</script>

<div class={row ? 'grid grid-cols-12 items-start gap-x-[calc(var(--u)*3)]' : ''}>
	<!-- Compact (results beside options) keeps the label and the trick on one line to save height. -->
	<div class={row ? 'col-span-4' : compact ? 'flex items-baseline gap-[calc(var(--u)*1.2)]' : ''}>
		<p class="t-eyebrow text-mute">{t.quiz.trick}</p>
		<p
			class="{small ? 't-md' : 't-xl'} font-black wide text-blaze {compact ? '' : 'mt-[calc(var(--u)*0.3)]'}"
		>
			{common.triggers[breakdown.trick]}
		</p>
	</div>
	<ol
		class={row
			? 'col-span-8 space-y-[calc(var(--u)*0.6)] pt-[calc(var(--u)*0.4)]'
			: compact
				? 'mt-[calc(var(--u)*0.9)] space-y-[calc(var(--u)*0.6)]'
				: 'mt-[calc(var(--u)*1.4)] space-y-[calc(var(--u)*0.9)]'}
	>
		{#each breakdown.lines.slice(0, 3) as line, i (i)}
			<li class="flex gap-[calc(var(--u)*1.2)] animate-rise" style="animation-delay:{300 + i * 220}ms">
				<span class="{small ? 't-sm' : 't-md'} num w-[1.1em] shrink-0 font-black text-lure">{i + 1}</span>
				<span class="{small ? 't-sm' : 't-md'} font-semibold text-bone">{line}</span>
			</li>
		{/each}
	</ol>
</div>
