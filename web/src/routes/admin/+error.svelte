<script lang="ts">
	import { page } from '$app/state';
	import { admin as t } from '$lib/i18n/cs/admin';

	// Kit's default 404 message is a single English word; our own messages are Czech sentences.
	const message = $derived(
		page.status === 404 && !page.error?.message?.includes(' ') ? t.errorPage.notFound : page.error?.message
	);
</script>

<svelte:head><title>{t.errorPage.title(page.status)} · {t.titleSuffix}</title></svelte:head>

<div class="paper min-h-[60vh] bg-paper px-4 py-5 lg:px-8 lg:py-7">
	<div class="card max-w-lg p-6">
		<h1 class="ah1">{t.errorPage.title(page.status)}</h1>
		<p class="mt-2 text-[15px] text-print-2">{message}</p>
		<a class="pbtn mt-5" href="/admin">{t.errorPage.back}</a>
	</div>
</div>
