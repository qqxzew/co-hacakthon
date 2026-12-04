<script lang="ts">
	import type { ScenarioDraft } from '$lib/admin/draft';
	import type { FieldErrors } from '$lib/admin/rules';
	import ScenarioEditor from '$lib/admin/ui/ScenarioEditor.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';

	let { data, form } = $props();
	const start = $derived((form?.values as ScenarioDraft | undefined) ?? data.start);
</script>

<svelte:head><title>{t.scenarios.new} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 pt-5 lg:px-8 lg:pt-7">
	<nav class="text-[13.5px] text-print-3">
		<a class="plink" href="/admin/scenarios">{t.scenarios.title}</a>
	</nav>
	<h1 class="mt-1 mb-5 text-[1.6rem] font-bold tracking-tight">{t.scenarios.new}</h1>
	<ScenarioEditor
		{start}
		isNew
		record={null}
		errors={(form?.errors as FieldErrors | undefined) ?? null}
		message={form?.message ?? null}
		flash={null}
	/>
</div>
