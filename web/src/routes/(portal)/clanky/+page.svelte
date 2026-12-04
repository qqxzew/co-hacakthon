<!--
  /clanky: the article index. A wide card for the first article (with its full example message),
  a grid of cards for the rest, then the six tricks as a reference list.
  The filter is plain links (?svet=…), so a filtered list is shareable and works without JS.
-->
<script lang="ts">
	import { navigating } from '$app/state';
	import type { Trigger } from '$lib/api/types';
	import { common } from '$lib/i18n/cs';
	import { articles } from '$lib/i18n/cs/articles';
	import LoadError from '$lib/ui/articles/LoadError.svelte';
	import MessageSnippet from '$lib/ui/articles/MessageSnippet.svelte';
	import StretchedLink from '$lib/ui/articles/StretchedLink.svelte';
	import TrickStamp from '$lib/ui/articles/TrickStamp.svelte';
	import { worldHref, worldOrder } from '$lib/ui/articles/util';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const t = articles.index;

	const featured = $derived(data.entries[0]);
	const others = $derived(data.entries.slice(1));
	const busy = $derived(navigating.to?.url.pathname === '/clanky');
	const triggers = Object.keys(t.tricks.items) as Trigger[];
	const pageTitle = $derived(data.world ? `${common.worlds[data.world]} · ${t.title}` : t.title);
</script>

<svelte:head>
	<title>{pageTitle}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-10 md:px-8 md:pt-14">
	<h1 class="text-4xl font-semibold tracking-tight md:text-5xl">{t.h1}</h1>
	<p class="mt-4 max-w-[68ch] text-lg leading-relaxed text-print-2">{t.lead}</p>
	<p class="mt-2 max-w-[68ch] text-[15px] leading-relaxed text-print-3">{t.note}</p>

	{#if !data.failed}
		<nav aria-label={t.filterLabel} class="mt-8">
			<ul class="flex flex-wrap gap-2">
				<li>
					<a
						href={worldHref(null)}
						data-sveltekit-noscroll
						class="chip"
						class:is-active={!data.world}
						aria-current={!data.world ? 'page' : undefined}
					>
						{t.all}<span class="count num">{data.total}</span>
					</a>
				</li>
				{#each worldOrder as w (w)}
					<li>
						<a
							href={worldHref(w)}
							data-sveltekit-noscroll
							class="chip"
							class:is-active={data.world === w}
							class:is-empty={data.counts[w] === 0}
							aria-current={data.world === w ? 'page' : undefined}
						>
							{common.worlds[w]}<span class="count num">{data.counts[w]}</span>
						</a>
					</li>
				{/each}
			</ul>
		</nav>
	{/if}
</section>

{#if data.failed}
	<section class="mx-auto max-w-7xl px-5 pt-10 md:px-8">
		<LoadError title={t.error.title} text={t.error.text} retry={t.error.retry} />
	</section>
{:else}
	<div class="mx-auto max-w-7xl px-5 pt-8 transition-opacity duration-200 md:px-8" class:opacity-50={busy}>
		{#if !featured}
			<div class="card p-8">
				<p class="text-lg font-semibold">{t.empty.title}</p>
				<a href="/clanky" class="pbtn pbtn-outline mt-5">{t.empty.back}</a>
			</div>
		{:else}
			<article class="card group relative grid overflow-hidden lg:grid-cols-12">
				<div class="p-6 md:p-8 lg:col-span-7 lg:p-10">
					<p class="flex flex-wrap items-center gap-2">
						<span class="text-[14px] text-print-3">{common.worlds[featured.world]}</span>
						<TrickStamp trick={featured.trick} />
					</p>
					<h2 class="mt-4 text-[1.75rem] leading-tight font-semibold tracking-tight text-balance md:text-4xl">
						<StretchedLink href="/clanky/{featured.slug}">{featured.title}</StretchedLink>
					</h2>
					<p class="mt-4 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{featured.lead}</p>
					<p class="mt-6 inline-flex items-center gap-2 font-semibold text-signal" aria-hidden="true">
						{t.read}
						<Icon name="arrow-right" size={18} />
					</p>
				</div>
				{#if featured.example}
					<div
						class="flex items-center border-t border-rule bg-paper-2 p-6 md:p-8 lg:col-span-5 lg:border-t-0 lg:border-l"
					>
						<MessageSnippet
							scenario={featured.example}
							size="compact"
							items={featured.example.items.length}
							height={26}
							fade={featured.example.items.length > 4}
							class="mx-auto w-full max-w-[340px]"
						/>
					</div>
				{/if}
			</article>

			{#if others.length}
				<ul class="mt-6 grid gap-6 md:grid-cols-2 lg:grid-cols-3">
					{#each others as a (a.slug)}
						<li class="card group relative flex flex-col overflow-hidden">
							{#if a.example}
								<div
									class="h-[11rem] overflow-hidden border-b border-rule bg-paper-2 px-5 pt-5"
									aria-hidden="true"
								>
									<MessageSnippet scenario={a.example} height={10} class="mx-auto w-full max-w-[300px]" />
								</div>
							{/if}
							<div class="flex flex-1 flex-col p-5">
								<p class="flex flex-wrap items-center gap-2">
									<span class="text-[14px] text-print-3">{common.worlds[a.world]}</span>
									<TrickStamp trick={a.trick} />
								</p>
								<h2 class="mt-3 text-xl leading-snug font-semibold text-balance">
									<StretchedLink href="/clanky/{a.slug}">{a.title}</StretchedLink>
								</h2>
								<p class="mt-2 text-[15px] leading-relaxed text-print-2">{a.lead}</p>
							</div>
						</li>
					{/each}
				</ul>
			{/if}
		{/if}
	</div>

	<section class="mx-auto mt-16 max-w-7xl px-5 md:px-8" aria-labelledby="tricks-h">
		<h2 id="tricks-h" class="text-2xl font-semibold tracking-tight md:text-3xl">{t.tricks.title}</h2>
		<p class="mt-3 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{t.tricks.lead}</p>
		<dl class="card mt-6 grid divide-y divide-rule md:grid-cols-2 md:divide-y-0">
			{#each triggers as tr, i (tr)}
				<div
					class="flex flex-col gap-1 border-rule px-5 py-4 sm:flex-row sm:gap-4"
					class:md:border-t={i >= 2}
					class:md:border-l={i % 2 === 1}
				>
					<dt class="shrink-0 font-semibold sm:w-36">{common.triggers[tr]}</dt>
					<dd class="text-[15px] leading-relaxed text-print-2">{t.tricks.items[tr]}</dd>
				</div>
			{/each}
		</dl>
	</section>
{/if}

<style>
	.chip {
		display: inline-flex;
		align-items: center;
		gap: 0.45rem;
		min-height: 2.75rem;
		padding: 0.5rem 0.9rem;
		border: 1px solid var(--color-rule);
		border-radius: 0.375rem;
		background: #fff;
		font-size: 15px;
		font-weight: 500;
		color: var(--color-print);
		transition:
			background-color 0.15s,
			border-color 0.15s;
	}
	.chip:hover {
		border-color: #b9c2d0;
		background: var(--color-paper-2);
	}
	.chip .count {
		font-size: 13px;
		color: var(--color-print-3);
	}
	.chip.is-empty {
		color: var(--color-print-3);
	}
	.chip.is-active {
		border-color: var(--color-signal);
		background: var(--color-signal);
		color: #fff;
	}
	.chip.is-active .count {
		color: rgb(255 255 255 / 0.85);
	}
</style>
