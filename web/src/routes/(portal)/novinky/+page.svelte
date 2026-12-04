<!--
  /novinky: real news about scams, newest first, grouped by year. Each item: date, title, summary,
  source link, and the article area (world) when set.
-->
<script lang="ts">
	import type { NewsItem } from '$lib/api/types';
	import { common } from '$lib/i18n/cs';
	import { articles } from '$lib/i18n/cs/articles';
	import LoadError from '$lib/ui/articles/LoadError.svelte';
	import SourceLink from '$lib/ui/articles/SourceLink.svelte';
	import TrickStamp from '$lib/ui/articles/TrickStamp.svelte';
	import { formatDayMonth, worldHref } from '$lib/ui/articles/util';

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

<section class="mx-auto max-w-7xl px-5 pt-10 md:px-8 md:pt-14">
	<h1 class="text-4xl font-semibold tracking-tight md:text-5xl">{t.h1}</h1>
	<p class="mt-4 max-w-[68ch] text-lg leading-relaxed text-print-2">{t.lead}</p>
</section>

<div class="mx-auto mt-10 max-w-7xl px-5 md:px-8">
	{#if data.failed}
		<LoadError title={t.error.title} text={t.error.text} retry={t.error.retry} />
	{:else if data.items.length === 0}
		<p class="card p-6 text-[16px] text-print-2">{t.empty}</p>
	{:else}
		{#each groups as g (g.year)}
			<section class="mb-12" aria-labelledby="y-{g.year}">
				<h2 id="y-{g.year}" class="num border-b-2 border-print pb-2 text-xl font-semibold">{g.year}</h2>
				<ol class="divide-y divide-rule">
					{#each g.items as item (item.id)}
						<li class="grid gap-x-8 gap-y-1.5 py-6 md:grid-cols-12">
							<p class="num pt-1 text-[14px] text-print-3 md:col-span-2">
								<time datetime={item.publishedAt}>{formatDayMonth(item.publishedAt)}</time>
							</p>
							<article class="max-w-[75ch] md:col-span-10">
								<h3 class="text-xl leading-snug font-semibold text-balance">{item.title}</h3>
								<p class="mt-2 text-[16px] leading-relaxed text-print-2">{item.summary}</p>
								<div class="mt-1.5 flex flex-wrap items-center gap-x-4">
									<SourceLink url={item.sourceUrl} name={item.sourceName} prefix={t.readAt} />
									{#if item.world}
										<a
											href={worldHref(item.world)}
											class="group inline-flex min-h-11 items-center"
											aria-label={t.worldLink(common.worlds[item.world])}
										>
											<span
												class="rounded border border-rule bg-white px-2 py-0.5 text-[13px] font-medium text-print-2 group-hover:border-signal group-hover:text-signal"
											>
												{common.worlds[item.world]}
											</span>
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
