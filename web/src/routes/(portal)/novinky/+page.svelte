<!--
  /novinky: real news about scams, newest first, grouped by year (year in the 4-column heading
  slot, items in the 8-column content slot). Each item: date, title, summary, source link, and a link
  to the articles of its area (world) when set.
-->
<script lang="ts">
	import type { NewsItem } from '$lib/api/types';
	import { common } from '$lib/i18n/cs';
	import { articles } from '$lib/i18n/cs/articles';
	import LoadError from '$lib/ui/articles/LoadError.svelte';
	import SourceLink from '$lib/ui/articles/SourceLink.svelte';
	import TrickStamp from '$lib/ui/articles/TrickStamp.svelte';
	import { formatDayMonth, typo, worldHref } from '$lib/ui/articles/util';

	let { data } = $props();
	const t = articles.news;

	const groups = $derived.by(() => {
		const out: { year: string; items: NewsItem[] }[] = [];
		for (const item of data.items) {
			const year = item.publishedAt.slice(0, 4);
			const last = out.at(-1);
			if (last?.year === year) last.items.push(item);
			else out.push({ year, items: [item] });
		}
		return out;
	});
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-8 md:px-8 md:pt-10" aria-labelledby="novinky-h">
	<h1 id="novinky-h" class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">
		{t.h1}
	</h1>
	<p class="mt-3 max-w-[64ch] text-[17px] leading-relaxed text-print-2">{typo(t.lead)}</p>
</section>

<div class="mx-auto mt-8 max-w-7xl px-5 md:px-8">
	{#if data.failed}
		<LoadError title={t.error.title} text={t.error.text} retry={t.error.retry} />
	{:else if data.items.length === 0}
		<p class="card p-5 text-[16px] text-print-2">{t.empty}</p>
	{:else}
		{#each groups as g (g.year)}
			<section
				class="grid gap-4 border-t border-rule py-8 lg:grid-cols-12 lg:gap-10"
				aria-labelledby="y-{g.year}"
			>
				<h2
					id="y-{g.year}"
					class="num text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem] lg:col-span-4"
				>
					{g.year}
				</h2>
				<ol class="divide-y divide-rule lg:col-span-8">
					{#each g.items as item (item.id)}
						<li class="py-5 first:pt-0 last:pb-0 md:py-6">
							<article class="max-w-[68ch]">
								<p class="num text-[14px] text-print-3">
									<time datetime={item.publishedAt}>{formatDayMonth(item.publishedAt)}</time>
								</p>
								<h3 class="mt-1 text-xl leading-snug font-semibold text-balance">{typo(item.title)}</h3>
								<p class="mt-2 text-[15.5px] leading-relaxed text-print-2">{typo(item.summary)}</p>
								<div class="mt-1.5 flex flex-wrap items-center gap-x-5">
									<SourceLink url={item.sourceUrl} name={item.sourceName} prefix={t.readAt} />
									{#if item.world}
										<a
											href={worldHref(item.world)}
											class="plink inline-flex min-h-11 items-center text-[14px]"
										>
											{typo(t.worldLink(common.worlds[item.world]))}
										</a>
									{/if}
									{#if item.trick}<TrickStamp trick={item.trick} />{/if}
								</div>
							</article>
						</li>
					{/each}
				</ol>
			</section>
		{/each}
	{/if}
</div>
