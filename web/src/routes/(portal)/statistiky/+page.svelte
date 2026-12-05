<!--
  /statistiky: the approved stats as number cards, each with its source, a note on how to read
  them, and one line on what nobody measures yet (13–15-year-olds).
-->
<script lang="ts">
	import { articles } from '$lib/i18n/cs/articles';
	import LoadError from '$lib/ui/articles/LoadError.svelte';
	import SourceLink from '$lib/ui/articles/SourceLink.svelte';
	import { splitStatValue, typo } from '$lib/ui/articles/util';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const t = articles.stats;
	const section = 'mx-auto grid max-w-7xl gap-4 px-5 py-10 md:px-8 md:py-12 lg:grid-cols-12 lg:gap-10';
	const sectionH = 'text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]';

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

<section class="mx-auto max-w-7xl px-5 pt-8 md:px-8 md:pt-10" aria-labelledby="stats-h">
	<h1 id="stats-h" class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">
		{t.h1}
	</h1>

	<div class="mt-6">
		{#if data.failed}
			<LoadError title={t.error.title} text={t.error.text} retry={t.error.retry} />
		{:else if n === 0}
			<p class="card p-5 text-[16px] text-print-2">{t.empty}</p>
		{:else}
			<ul class="grid gap-4 md:grid-cols-2 lg:grid-cols-6">
				{#each data.stats as s, i (s.id)}
					{@const v = splitStatValue(s.value)}
					<li class="card flex flex-col p-5 md:p-6 {span(i)}">
						<p class="num leading-none font-semibold tracking-[-0.02em] text-print">
							{#if v.pre}<span class="mr-1.5 text-xl font-medium text-print-2">{v.pre.trim()}</span>{/if}<span
								class="text-[2.25rem] md:text-[2.5rem]"
							>
								{v.big}
							</span>{#if v.post}<span class="ml-1.5 text-xl font-medium text-print-2">
									{v.post.trim()}
								</span>{/if}
						</p>
						<p class="mt-3 max-w-[40ch] text-[15.5px] leading-snug text-print-2">{typo(s.label)}</p>
						<div class="mt-auto pt-4">
							<div class="border-t border-rule pt-1">
								<SourceLink url={s.sourceUrl} prefix="{t.source}:" />
							</div>
						</div>
					</li>
				{/each}
			</ul>
		{/if}
	</div>
</section>

<section class="mt-12 border-t border-rule md:mt-16" aria-labelledby="explain-h">
	<div class={section}>
		<h2 id="explain-h" class="{sectionH} lg:col-span-4">{t.explain.title}</h2>
		<div class="max-w-[64ch] space-y-4 text-[16.5px] leading-[1.6] text-print-2 lg:col-span-8">
			<p>{typo(t.explain.text)}</p>
			<p>{typo(t.explain.kids)}</p>
		</div>
	</div>
</section>

<section class="mx-auto max-w-7xl px-5 md:px-8">
	<div class="card flex flex-col gap-5 p-5 md:flex-row md:items-center md:justify-between md:p-6">
		<div>
			<h2 class="text-xl font-semibold">{t.cta.title}</h2>
			<p class="mt-1.5 max-w-[60ch] text-[15.5px] text-print-2">{typo(t.cta.text)}</p>
		</div>
		<div class="flex flex-wrap items-center gap-x-5 gap-y-2">
			<a href="/start" class="pbtn">{t.cta.btn} <Icon name="arrow-right" size={18} /></a>
			<a href="/novinky" class="plink inline-flex min-h-11 items-center text-[15px]">{typo(t.cta.news)}</a>
		</div>
	</div>
</section>
