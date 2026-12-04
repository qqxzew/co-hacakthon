<script lang="ts">
	import { page } from '$app/state';
	import { admin as t } from '$lib/i18n/cs/admin';
</script>

<svelte:head><title>{t.errorPage.title} · {t.titleSuffix}</title></svelte:head>

<div class="paper min-h-[60vh] bg-paper-2 px-4 py-10 lg:px-8">
	<div class="card mx-auto max-w-lg p-6">
		<p class="num text-[13px] font-semibold text-print-3">{page.status}</p>
		<h1 class="mt-1 text-[1.4rem] font-bold">{t.errorPage.title}</h1>
		<p class="mt-2 text-[15px] text-print-2">
			{page.status === 404 && !page.error?.message?.includes(' ')
				? t.errorPage.notFound
				: page.error?.message}
		</p>
		<a class="pbtn mt-5" href="/admin">{t.errorPage.back}</a>
	</div>
</div>
