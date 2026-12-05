<!--
  Findings: quote → trick → how to verify, one numbered card per finding.
  The number matches the superscript in MarkedMessage.
-->
<script lang="ts">
	import type { CheckFinding } from '$lib/api/types';
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';

	let { findings }: { findings: readonly CheckFinding[] } = $props();
</script>

<ol class="space-y-4">
	{#each findings as f, i (i)}
		<li class="card animate-rise overflow-hidden" style="animation-delay: {i * 80}ms">
			<div class="flex items-start gap-3 border-b border-rule px-4 py-4 md:px-6">
				<span
					class="num mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full bg-signal text-sm font-bold text-white"
					aria-label="{check.result.quote} {i + 1}"
				>
					{i + 1}
				</span>
				<blockquote class="font-phone text-[17px] leading-relaxed md:text-lg">
					<span class="mark">„{f.quote}“</span>
				</blockquote>
			</div>
			<div class="grid md:grid-cols-2">
				<div class="px-4 py-4 md:px-6">
					<p class="text-[13px] font-semibold tracking-wide text-print-3 uppercase">{check.result.trick}</p>
					<p class="mt-1 text-lg font-semibold">{check.tricks[f.trick] ?? check.tricks.other}</p>
					<p class="mt-1 text-[16px] leading-relaxed text-print-2">{f.explanation}</p>
				</div>
				<div class="border-t border-rule bg-paper-2/60 px-4 py-4 md:border-t-0 md:border-l md:px-6">
					<p class="text-[13px] font-semibold tracking-wide text-print-3 uppercase">{check.result.verify}</p>
					<p class="mt-1 text-[16px] leading-relaxed text-print">{f.howToVerify}</p>
					{#if f.articleSlug}
						<a
							href="/clanky/{f.articleSlug}"
							class="plink mt-3 inline-flex items-center gap-1 text-[15px] font-medium"
						>
							{check.result.article}
							<Icon name="arrow-right" size={16} />
						</a>
					{/if}
				</div>
			</div>
		</li>
	{/each}
</ol>
