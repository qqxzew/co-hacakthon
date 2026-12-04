<!--
  /clanky/[slug]: headline and lead, the "Najdi past" exercise (sticky side column on desktop,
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
	import { formatDate, worldHref } from '$lib/ui/articles/util';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const t = articles.detail;
	const a = $derived(data.article);
</script>

<svelte:head>
	<title>{a.title.replace(/^[„"]|[“"]$/g, '')}{t.titleSuffix}</title>
	<meta name="description" content={a.lead} />
</svelte:head>

<article class="mx-auto max-w-7xl px-5 pt-6 md:px-8 md:pt-10">
	<div class="grid gap-x-12 lg:grid-cols-12">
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
			<h1 class="mt-4 text-[2rem] leading-[1.15] font-semibold tracking-tight text-balance md:text-[2.6rem]">
				{a.title}
			</h1>
			<p class="mt-5 max-w-[68ch] text-[19px] leading-relaxed text-print-2">{a.lead}</p>
			<p class="mt-5 flex flex-wrap items-center gap-x-3 gap-y-2 text-[14px] text-print-3">
				<TrickStamp trick={a.trick} label />
				<span>
					{t.updated}
					<time datetime={a.updatedAt}>{formatDate(a.updatedAt)}</time>
				</span>
			</p>
		</header>

		<aside class="mt-8 lg:col-span-5 lg:col-start-8 lg:row-span-2 lg:row-start-1 lg:mt-2">
			<div
				class="sticky-card card p-5 sm:p-6 lg:sticky lg:top-24 lg:max-h-[calc(100dvh-7rem)] lg:overflow-y-auto"
			>
				<TrapGame scenario={a.example} flagZoneIds={a.flagZoneIds} whyId="proc" />
			</div>
		</aside>

		<div class="lg:col-span-7 lg:row-start-2">
			<section id="proc" class="mt-12 scroll-mt-28" aria-labelledby="why-h">
				<h2 id="why-h" class="text-2xl font-semibold tracking-tight">{t.why}</h2>
				<ul class="mt-4 max-w-[68ch] list-disc space-y-3 pl-6 marker:text-print-3">
					{#each a.whyItWorks as reason (reason)}
						<li class="pl-1 text-[17px] leading-[1.6]">{reason}</li>
					{/each}
				</ul>
			</section>

			<section class="mt-12" aria-labelledby="what-h">
				<h2 id="what-h" class="text-2xl font-semibold tracking-tight">{t.what}</h2>
				<div class="card mt-4 max-w-[68ch] p-5 md:p-6">
					<ol class="space-y-4">
						{#each a.whatToDo as step, i (step)}
							<li class="flex gap-3.5">
								<span
									class="num grid size-7 shrink-0 place-items-center rounded-full bg-signal text-[14px] font-semibold text-white"
									aria-hidden="true"
								>
									{i + 1}
								</span>
								<p class="pt-0.5 text-[17px] leading-[1.6]">{step}</p>
							</li>
						{/each}
					</ol>
					<p class="mt-5 border-t border-rule pt-4 text-[15px] text-print-2">
						{t.ruleLabel}: <strong class="font-semibold text-print">{common.rule3z.join(' – ')}</strong>
					</p>
				</div>
			</section>

			{#if a.realCase}
				<section class="mt-12" aria-labelledby="case-h">
					<h2 id="case-h" class="text-2xl font-semibold tracking-tight">{t.realCase}</h2>
					<div class="mt-4 max-w-[68ch] border-l-4 border-signal pl-5">
						<p class="text-[17px] leading-[1.6]">{a.realCase.text}</p>
						<SourceLink url={a.realCase.sourceUrl} prefix="{t.source}:" class="mt-2" />
					</div>
				</section>
			{/if}

			{#if data.related.length}
				<section class="mt-12 max-w-[68ch]" aria-labelledby="rel-h">
					<div class="flex flex-wrap items-baseline justify-between gap-3">
						<h2 id="rel-h" class="text-2xl font-semibold tracking-tight">{t.related}</h2>
						<a href="/clanky" class="plink text-[15px]">{t.allArticles}</a>
					</div>
					<ul class="mt-4 space-y-3">
						{#each data.related as r (r.slug)}
							<li class="card group relative px-5 py-4">
								<p class="flex flex-wrap items-center gap-2 text-[14px] text-print-3">
									<span>{common.worlds[r.world]}</span>
									<TrickStamp trick={r.trick} />
									{#if r.reason !== 'other'}
										<span>({r.reason === 'world' ? t.relatedSameWorld : t.relatedSameTrick})</span>
									{/if}
								</p>
								<p class="mt-2 text-lg leading-snug font-semibold">
									<StretchedLink href="/clanky/{r.slug}">{r.title}</StretchedLink>
								</p>
							</li>
						{/each}
					</ul>
				</section>
			{/if}
		</div>
	</div>
</article>

<section class="mx-auto mt-16 grid max-w-7xl gap-6 px-5 md:grid-cols-2 md:px-8">
	<div class="card p-6 md:p-8">
		<h2 class="text-xl font-semibold">{t.cta.checkTitle}</h2>
		<p class="mt-2 max-w-[52ch] text-[16px] leading-relaxed text-print-2">{t.cta.checkText}</p>
		<a href="/kontrola" class="pbtn mt-5">{t.cta.checkBtn} <Icon name="arrow-right" size={18} /></a>
		<p class="mt-3 text-[13px] text-print-3">{t.cta.checkNote}</p>
	</div>
	<div class="card p-6 md:p-8">
		<h2 class="text-xl font-semibold">{t.cta.helpTitle}</h2>
		<p class="mt-2 max-w-[52ch] text-[16px] leading-relaxed text-print-2">{t.cta.helpText}</p>
		<a href="/pomoc" class="pbtn pbtn-outline mt-5">{t.cta.helpBtn} <Icon name="arrow-right" size={18} /></a>
	</div>
</section>

<style>
	.sticky-card {
		scrollbar-width: thin;
		scrollbar-color: var(--color-rule) transparent;
	}
</style>
