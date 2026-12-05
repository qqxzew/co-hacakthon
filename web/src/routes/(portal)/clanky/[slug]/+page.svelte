<!--
  /clanky/[slug]: headline and lead, the "Najdi háčky" exercise (sticky side column on desktop,
  inline on phone), then why it works, what to do, the real case with its source, related articles
  and links to /kontrola and /pomoc.
-->
<script lang="ts">
	import { common } from '$lib/i18n/cs';
	import { articles } from '$lib/i18n/cs/articles';
	import SourceLink from '$lib/ui/articles/SourceLink.svelte';
	import StretchedLink from '$lib/ui/articles/StretchedLink.svelte';
	import TrapGame from '$lib/ui/articles/TrapGame.svelte';
	import TrickStamp from '$lib/ui/articles/TrickStamp.svelte';
	import { formatDate, typo, worldHref } from '$lib/ui/articles/util';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const t = articles.detail;
	const a = $derived(data.article);
	const h2 = 'text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]';
</script>

<svelte:head>
	<title>{a.title.replace(/^[„"]|[“"]$/g, '')}{t.titleSuffix}</title>
	<meta name="description" content={a.lead} />
</svelte:head>

<article class="mx-auto max-w-7xl px-5 pt-4 md:px-8 md:pt-6">
	<div class="grid gap-x-10 lg:grid-cols-12">
		<header class="lg:col-span-7 lg:row-start-1">
			<nav aria-label={t.breadcrumbLabel}>
				<ol class="flex flex-wrap items-center gap-x-2 text-[14px] text-print-3">
					<li><a href="/clanky" class="plink inline-flex min-h-11 items-center">{t.breadcrumb}</a></li>
					<li aria-hidden="true">›</li>
					<li>
						<a href={worldHref(a.world)} class="plink inline-flex min-h-11 items-center">
							{common.worlds[a.world]}
						</a>
					</li>
				</ol>
			</nav>
			<h1
				class="mt-2 text-[2rem] leading-tight font-semibold tracking-[-0.015em] text-balance md:text-[2.5rem]"
			>
				{typo(a.title)}
			</h1>
			<p class="mt-4 max-w-[64ch] text-[18px] leading-relaxed text-print-2">{typo(a.lead)}</p>
			<p class="mt-4 flex flex-wrap items-center gap-x-3 gap-y-2 text-[14px] text-print-3">
				<TrickStamp trick={a.trick} label />
				<span>
					{t.updated}
					<time datetime={a.updatedAt}>{formatDate(a.updatedAt)}</time>
				</span>
			</p>
		</header>

		<aside class="mt-8 lg:col-span-5 lg:col-start-8 lg:row-span-2 lg:row-start-1 lg:mt-3">
			<div
				class="sticky-card card p-5 sm:p-6 lg:sticky lg:top-24 lg:max-h-[calc(100dvh-7rem)] lg:overflow-y-auto"
			>
				<TrapGame scenario={a.example} flagZoneIds={a.flagZoneIds} whyId="proc" />
			</div>
		</aside>

		<div class="max-w-[68ch] lg:col-span-7 lg:row-start-2">
			<section id="proc" class="mt-12 scroll-mt-28" aria-labelledby="why-h">
				<h2 id="why-h" class={h2}>{t.why}</h2>
				<ul class="mt-4 list-disc space-y-2.5 pl-6 marker:text-print-3">
					{#each a.whyItWorks as reason (reason)}
						<li class="pl-1 text-[17px] leading-[1.6]">{typo(reason)}</li>
					{/each}
				</ul>
			</section>

			<section class="mt-12" aria-labelledby="what-h">
				<h2 id="what-h" class={h2}>{t.what}</h2>
				<ol class="card mt-4 divide-y divide-rule">
					{#each a.whatToDo as step, i (step)}
						<li class="grid grid-cols-[2rem_1fr] gap-x-2 px-5 py-4">
							<span class="num pt-px font-semibold text-signal">{i + 1}.</span>
							<p class="text-[16.5px] leading-[1.6]">{typo(step)}</p>
						</li>
					{/each}
				</ol>
			</section>

			{#if a.realCase}
				<section class="mt-12" aria-labelledby="case-h">
					<h2 id="case-h" class={h2}>{t.realCase}</h2>
					<div class="card mt-4 border-l-4 border-l-signal px-5 pt-4 pb-2">
						<p class="text-[16.5px] leading-[1.6]">{typo(a.realCase.text)}</p>
						<SourceLink url={a.realCase.sourceUrl} prefix="{t.source}:" class="mt-1" />
					</div>
				</section>
			{/if}

			{#if data.related.length}
				<section class="mt-12" aria-labelledby="rel-h">
					<div class="flex flex-wrap items-baseline justify-between gap-x-4">
						<h2 id="rel-h" class={h2}>{t.related}</h2>
						<a href="/clanky" class="plink inline-flex min-h-11 items-center text-[15px]">{t.allArticles}</a>
					</div>
					<ul class="card mt-3 divide-y divide-rule">
						{#each data.related as r (r.slug)}
							<li class="group relative px-5 py-4">
								<p class="flex flex-wrap items-center gap-2 text-[14px] text-print-3">
									<span>{common.worlds[r.world]}</span>
									<TrickStamp trick={r.trick} />
								</p>
								<p class="mt-2 text-lg leading-snug font-semibold">
									<StretchedLink href="/clanky/{r.slug}">{typo(r.title)}</StretchedLink>
								</p>
							</li>
						{/each}
					</ul>
				</section>
			{/if}
		</div>
	</div>
</article>

<section class="mx-auto mt-14 grid max-w-7xl gap-4 px-5 md:grid-cols-2 md:px-8">
	<div class="card flex flex-col p-5 md:p-6">
		<h2 class="text-xl font-semibold">{t.cta.checkTitle}</h2>
		<p class="mt-2 max-w-[52ch] text-[15.5px] leading-relaxed text-print-2">{typo(t.cta.checkText)}</p>
		<div class="mt-auto pt-5">
			<a href="/kontrola" class="pbtn">{t.cta.checkBtn} <Icon name="arrow-right" size={18} /></a>
		</div>
	</div>
	<div class="card flex flex-col p-5 md:p-6">
		<h2 class="text-xl font-semibold">{t.cta.helpTitle}</h2>
		<p class="mt-2 max-w-[52ch] text-[15.5px] leading-relaxed text-print-2">{typo(t.cta.helpText)}</p>
		<div class="mt-auto pt-5">
			<a href="/pomoc" class="pbtn pbtn-outline">{t.cta.helpBtn} <Icon name="arrow-right" size={18} /></a>
		</div>
	</div>
</section>

<style>
	.sticky-card {
		scrollbar-width: thin;
		scrollbar-color: var(--color-rule) transparent;
	}
</style>
