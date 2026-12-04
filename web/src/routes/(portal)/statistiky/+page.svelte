<!--
  /statistiky: the approved stats as sober number cards, each with its source, a note on how to read
  them, and what nobody measures yet (13–15-year-olds).
-->
<script lang="ts">
	import { articles } from '$lib/i18n/cs/articles';
	import LoadError from '$lib/ui/articles/LoadError.svelte';
	import SourceLink from '$lib/ui/articles/SourceLink.svelte';
	import { splitStatValue } from '$lib/ui/articles/util';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const t = articles.stats;

	const n = $derived(data.stats.length);
	/** Fill the last row: 3 per row on desktop (6-col grid), 2 per row on tablet. */
	function span(i: number): string {
		const rest = n % 3;
		const lg =
			rest === 2 && i >= n - 2
				? 'lg:col-span-3'
				: rest === 1 && i === n - 1
					? 'lg:col-span-6'
					: 'lg:col-span-2';
		const md = n % 2 === 1 && i === n - 1 ? 'md:col-span-2' : '';
		return `${lg} ${md}`;
	}
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-10 md:px-8 md:pt-14">
	<h1 class="text-4xl font-semibold tracking-tight md:text-5xl">{t.h1}</h1>
	<p class="mt-4 max-w-[68ch] text-lg leading-relaxed text-print-2">{t.lead}</p>
</section>

<section class="mx-auto mt-8 max-w-7xl px-5 md:px-8" aria-label={t.h1}>
	{#if data.failed}
		<LoadError title={t.error.title} text={t.error.text} retry={t.error.retry} />
	{:else if n === 0}
		<p class="card p-6 text-[16px] text-print-2">{t.empty}</p>
	{:else}
		<ul class="grid gap-6 md:grid-cols-2 lg:grid-cols-6">
			{#each data.stats as s, i (s.id)}
				{@const v = splitStatValue(s.value)}
				<li class="card flex flex-col p-6 md:p-7 {span(i)}">
					<p class="num leading-none font-semibold tracking-tight text-print">
						{#if v.pre}<span class="mr-1.5 align-baseline text-xl font-medium text-print-2 md:text-2xl">
								{v.pre.trim()}
							</span>{/if}<span class="text-[2.6rem] md:text-5xl">{v.big}</span>{#if v.post}<span
								class="ml-1.5 text-xl font-medium text-print-2 md:text-2xl"
							>
								{v.post.trim()}
							</span>{/if}
					</p>
					<p class="mt-3 max-w-[40ch] text-[16px] leading-snug text-print-2">{s.label}</p>
					<div class="mt-auto pt-4">
						<div class="border-t border-rule pt-1">
							<SourceLink url={s.sourceUrl} prefix="{t.source}:" />
						</div>
					</div>
				</li>
			{/each}
		</ul>
	{/if}
</section>

<section class="mx-auto mt-14 max-w-7xl px-5 md:px-8" aria-labelledby="explain-h">
	<h2 id="explain-h" class="text-2xl font-semibold tracking-tight">{t.explain.title}</h2>
	<p class="mt-3 max-w-[68ch] text-[17px] leading-[1.6] text-print-2">{t.explain.text}</p>
</section>

<section class="mx-auto mt-14 max-w-7xl px-5 md:px-8" aria-labelledby="kids-h">
	<h2 id="kids-h" class="text-2xl font-semibold tracking-tight">{t.unknown.title}</h2>
	<div class="mt-5 grid gap-6 lg:grid-cols-12">
		<div class="rounded-lg border border-dashed border-print-3/60 bg-paper-2 p-6 md:p-7 lg:col-span-4">
			<p class="text-[2.2rem] leading-none font-semibold tracking-tight text-print-3 md:text-[2.6rem]">
				{t.unknown.value}
			</p>
			<p class="mt-3 text-[16px] leading-snug text-print-2">{t.unknown.label}</p>
		</div>
		<div class="max-w-[68ch] space-y-4 text-[17px] leading-[1.6] lg:col-span-8">
			{#each t.unknown.paras as para (para)}
				<p>{para}</p>
			{/each}
		</div>
	</div>
</section>

<section class="mx-auto mt-14 max-w-7xl px-5 md:px-8">
	<div class="card flex flex-col gap-5 bg-paper-2 p-6 md:flex-row md:items-center md:justify-between md:p-8">
		<div>
			<h2 class="text-xl font-semibold">{t.cta.title}</h2>
			<p class="mt-1.5 max-w-[60ch] text-[16px] text-print-2">{t.cta.text}</p>
		</div>
		<div class="flex flex-wrap items-center gap-x-5 gap-y-3">
			<a href="/start" class="pbtn">{t.cta.btn} <Icon name="arrow-right" size={18} /></a>
			<a href="/novinky" class="plink inline-flex min-h-11 items-center text-[15px]">{t.cta.news}</a>
		</div>
	</div>
</section>
