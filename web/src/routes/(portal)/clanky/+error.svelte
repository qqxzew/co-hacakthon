<!--
  Error boundary for /clanky and /clanky/[slug]: a 404 for unknown slugs, an outage message
  otherwise. Renders inside the portal layout, so header, help strip and footer stay.
-->
<script lang="ts">
	import { page } from '$app/state';
	import { articles } from '$lib/i18n/cs/articles';
	import Icon from '$lib/ui/Icon.svelte';

	const notFound = $derived(page.status === 404);
	const t = $derived(notFound ? articles.detail.notFound : articles.detail.failed);
</script>

<svelte:head>
	<title>{t.metaTitle}</title>
	<meta name="robots" content="noindex" />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-12 md:px-8 md:pt-20">
	<div class="max-w-[60ch]">
		<p class="text-[14px] font-semibold text-print-3">{t.eyebrow}</p>
		<h1 class="mt-2 text-4xl font-semibold tracking-tight md:text-5xl">{t.title}</h1>
		<p class="mt-4 text-lg leading-relaxed text-print-2">{t.text}</p>
		<div class="mt-8 flex flex-wrap items-center gap-3">
			{#if notFound}
				<a href="/clanky" class="pbtn">
					{articles.detail.notFound.back}
					<Icon name="arrow-right" size={18} />
				</a>
				<a href="/kontrola" class="pbtn pbtn-outline">{articles.detail.notFound.check}</a>
			{:else}
				<a href={page.url.pathname} data-sveltekit-reload class="pbtn">
					<Icon name="refresh" size={18} />{articles.detail.failed.retry}
				</a>
				<a href="/clanky" class="pbtn pbtn-outline">{articles.detail.failed.back}</a>
			{/if}
		</div>
	</div>
</section>
