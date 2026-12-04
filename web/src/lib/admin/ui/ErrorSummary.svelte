<!-- Top-of-form summary: a general message and every field error, each linking to its field. -->
<script lang="ts">
	import { fieldId } from '$lib/admin/form';
	import type { FieldErrors } from '$lib/admin/rules';
	import { admin as t } from '$lib/i18n/cs/admin';

	let {
		errors,
		message = null,
		labels = {}
	}: {
		errors: FieldErrors | null | undefined;
		message?: string | null;
		labels?: Record<string, string>;
	} = $props();

	const entries = $derived(Object.entries(errors ?? {}).filter(([, v]) => v.length));
	const count = $derived(entries.reduce((n, [, v]) => n + v.length, 0));

	function labelFor(path: string): string {
		if (labels[path]) return labels[path];
		const base = Object.keys(labels)
			.filter((k) => path.startsWith(k))
			.sort((a, b) => b.length - a.length)[0];
		return base ? labels[base] : '';
	}
	let box = $state<HTMLElement>();
	$effect(() => {
		if ((count || message) && box) box.focus();
	});
</script>

{#if message || count}
	<div
		bind:this={box}
		tabindex="-1"
		role="alert"
		class="rounded-md border border-warn/40 bg-[#fdf1f0] px-4 py-3 text-[14px] text-print outline-none"
	>
		{#if message}<p class="font-semibold text-warn">{message}</p>{/if}
		{#if count}
			<p class="font-semibold text-warn">{t.editor.errorsTitle(count)}</p>
			<ul class="mt-1.5 grid gap-1">
				{#each entries as [path, msgs] (path)}
					{#each msgs as m (m)}
						<li>
							<a class="plink" href="#{fieldId(path || 'form')}">
								{#if labelFor(path)}<span class="font-semibold">{labelFor(path)}:</span>{/if}
								{m}
							</a>
						</li>
					{/each}
				{/each}
			</ul>
		{/if}
	</div>
{/if}
