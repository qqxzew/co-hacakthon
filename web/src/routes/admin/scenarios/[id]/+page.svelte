<script lang="ts">
	import { page } from '$app/state';
	import type { ScenarioDraft } from '$lib/admin/draft';
	import type { FieldErrors } from '$lib/admin/rules';
	import ScenarioEditor from '$lib/admin/ui/ScenarioEditor.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { common } from '$lib/i18n/cs/common';

	let { data, form } = $props();
	const start = $derived((form?.values as ScenarioDraft | undefined) ?? data.start);
	const flash = $derived.by(() => {
		const q = page.url.searchParams;
		if (q.get('done') === 'approved') return t.approve.done;
		if (q.get('done') === 'unapproved') return t.approve.unapproved;
		if (q.has('created')) return t.editor.created;
		if (q.has('saved')) return t.editor.saved;
		return null;
	});
	const r = $derived(data.record);
</script>

<svelte:head><title>{r.scenario.sender.name} · {t.scenarios.title} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 pt-5 lg:px-8 lg:pt-7">
	<nav class="text-[13.5px] text-print-3">
		<a class="plink" href="/admin/scenarios">{t.scenarios.title}</a>
	</nav>
	<div class="mt-1 mb-5 flex flex-wrap items-baseline gap-x-3 gap-y-1">
		<h1 class="text-[1.6rem] font-bold tracking-tight">{r.scenario.sender.name}</h1>
		<span class="font-mono text-[13px] text-print-3">{r.id}</span>
		<span class="text-[13.5px] text-print-2">
			{common.worlds[r.world]} · {r.isScam && r.trigger ? common.triggers[r.trigger] : t.scenarios.legit}
		</span>
	</div>
	{#key `${r.updatedAt}|${r.approved}`}
		<ScenarioEditor
			{start}
			isNew={false}
			record={{ approved: r.approved, updatedAt: r.updatedAt }}
			errors={(form?.errors as FieldErrors | undefined) ?? null}
			message={form?.message ?? null}
			{flash}
		/>
	{/key}
</div>
