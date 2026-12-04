<script lang="ts">
	import type { ArticleDraft } from '$lib/admin/draft';
	import type { FieldErrors } from '$lib/admin/rules';
	import ArticleEditor from '$lib/admin/ui/ArticleEditor.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';

	let { data, form } = $props();
	const start = $derived((form?.values as ArticleDraft | undefined) ?? data.start);
</script>

<svelte:head><title>{t.articles.new} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 pt-5 lg:px-8 lg:pt-7">
	<nav class="text-[13.5px] text-print-3"><a class="plink" href="/admin/articles">{t.articles.title}</a></nav>
	<h1 class="mt-1 mb-5 text-[1.6rem] font-bold tracking-tight">{t.articles.new}</h1>
	<ArticleEditor
		{start}
		isNew
		record={null}
		scenarios={data.scenarios}
		errors={(form?.errors as FieldErrors | undefined) ?? null}
		message={form?.message ?? null}
		flash={null}
	/>
</div>
