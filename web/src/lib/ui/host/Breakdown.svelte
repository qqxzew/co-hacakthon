<!-- The ≤ 3-line explanation after a common round: which trick, and how to spot it. -->
<script lang="ts">
	import type { Breakdown } from '$lib/api/types';
	import { common } from '$lib/i18n/cs/common';
	import { host as t } from '$lib/i18n/cs/host';

	let { breakdown, compact = false }: { breakdown: Breakdown; compact?: boolean } = $props();
</script>

<div>
	<p class="t-eyebrow text-mute">{t.quiz.trick}</p>
	<p class="{compact ? 't-md' : 't-xl'} mt-[calc(var(--u)*0.3)] font-black wide text-blaze">
		{common.triggers[breakdown.trick]}
	</p>
	<ol
		class={compact
			? 'mt-[calc(var(--u)*0.9)] space-y-[calc(var(--u)*0.6)]'
			: 'mt-[calc(var(--u)*1.4)] space-y-[calc(var(--u)*0.9)]'}
	>
		{#each breakdown.lines.slice(0, 3) as line, i (i)}
			<li class="flex gap-[calc(var(--u)*1.2)] animate-rise" style="animation-delay:{300 + i * 220}ms">
				<span class="{compact ? 't-sm' : 't-md'} num w-[1.1em] shrink-0 font-black text-lure">{i + 1}</span>
				<span class="{compact ? 't-sm' : 't-md'} font-semibold text-bone">{line}</span>
			</li>
		{/each}
	</ol>
</div>
