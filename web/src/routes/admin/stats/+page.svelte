<script lang="ts">
	import { enhance } from '$app/forms';
	import { page } from '$app/state';
	import type { Stat } from '$lib/api/types';
	import { fieldId } from '$lib/admin/form';
	import { isHttpsUrl, type FieldErrors } from '$lib/admin/rules';
	import FieldError from '$lib/admin/ui/FieldError.svelte';
	import FilterBar from '$lib/admin/ui/FilterBar.svelte';
	import StatRow from '$lib/admin/ui/StatRow.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';

	let { data, form } = $props();
	const s = t.stats;

	type Failed = {
		values: Stat;
		errors: FieldErrors;
		message: string | null;
		statId?: string;
		approveId?: string;
	};
	const failed = $derived(form as Failed | null | undefined);
	const newFailed = $derived(failed && failed.statId === '' ? failed : null);

	const flashId = $derived(page.url.searchParams.get('stat'));
	const flashText = $derived.by(() => {
		const q = page.url.searchParams;
		if (q.get('done') === 'approved') return t.approve.done;
		if (q.get('done') === 'unapproved') return t.approve.unapproved;
		if (q.has('created')) return s.created;
		if (q.has('saved')) return s.saved;
		return null;
	});

	// svelte-ignore state_referenced_locally
	let nv = $state<Stat>({
		...(newFailed?.values ?? { id: '', value: '', label: '', sourceUrl: 'https://' })
	});
	let adding = $state(false);
	let touched = $state(false);
	const newSourceBad = $derived((touched || !!newFailed?.errors?.sourceUrl) && !isHttpsUrl(nv.sourceUrl));
	const err = (k: string) => (newFailed?.errors?.[k]?.length ? `${fieldId(k)}-err` : undefined);

	function rowFailure(id: string) {
		if (!failed) return null;
		if (failed.statId === id) return failed;
		if (failed.approveId === id)
			return { values: null as unknown as Stat, errors: {}, message: failed.message };
		return null;
	}
</script>

<svelte:head><title>{s.title} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 py-5 lg:px-8 lg:py-7">
	<div>
		<h1 class="text-[1.6rem] font-bold tracking-tight">{s.title}</h1>
		<p class="mt-1 text-[14.5px] text-print-2">{s.lead}</p>
	</div>

	<div class="mt-5 grid grid-cols-1 items-start gap-5 xl:grid-cols-12">
		<div class="min-w-0 xl:col-span-8">
			<FilterBar />
			<section class="card mt-4 overflow-hidden">
				<p class="border-b border-rule px-4 py-2 text-[13px] text-print-3">
					{t.list.count(data.list.length)}
				</p>
				{#if data.list.length === 0}
					<p class="px-4 py-10 text-center text-[14.5px] text-print-2">
						{data.filtered ? t.list.empty : s.empty}
						{#if data.filtered}<a class="plink ml-2" href="/admin/stats">{t.list.reset}</a>{/if}
					</p>
				{:else}
					<ul class="divide-y divide-rule">
						{#each data.list as r (`${r.id}|${r.updatedAt}|${r.approved}`)}
							{@const rf = rowFailure(r.id)}
							<StatRow
								record={r}
								failed={rf && rf.values ? rf : null}
								flash={flashId === r.id ? flashText : rf?.message && !rf.values ? rf.message : null}
							/>
						{/each}
					</ul>
				{/if}
			</section>
		</div>

		<section class="card min-w-0 p-4 md:p-5 xl:col-span-4" id="nove" aria-labelledby="new-h">
			<h2 id="new-h" class="text-[1.05rem] font-bold">{s.newTitle}</h2>
			<form
				method="post"
				action="?/save"
				class="mt-4 grid gap-4"
				use:enhance={() => {
					adding = true;
					return async ({ update, result }) => {
						await update({ reset: false });
						adding = false;
						if (result.type === 'redirect') {
							nv = { id: '', value: '', label: '', sourceUrl: 'https://' };
							touched = false;
						}
					};
				}}
			>
				{#if newFailed?.message}<p class="aerr">{newFailed.message}</p>{/if}
				<div>
					<label class="alabel" for={fieldId('id')}>{s.id}</label>
					<input
						class="ainput font-mono"
						id={fieldId('id')}
						name="id"
						bind:value={nv.id}
						placeholder={s.idHint}
						autocomplete="off"
						spellcheck="false"
						aria-invalid={newFailed?.errors?.id ? 'true' : undefined}
						aria-describedby={err('id')}
					/>
					<FieldError errors={newFailed?.errors} path="id" />
				</div>
				<div>
					<label class="alabel" for={fieldId('value')}>{s.value}</label>
					<input
						class="ainput num text-[1.1rem] font-bold"
						id={fieldId('value')}
						name="value"
						bind:value={nv.value}
						placeholder={s.valueHint}
						aria-invalid={newFailed?.errors?.value ? 'true' : undefined}
						aria-describedby={err('value')}
					/>
					<FieldError errors={newFailed?.errors} path="value" />
				</div>
				<div>
					<label class="alabel" for={fieldId('label')}>{s.label}</label>
					<textarea
						class="ainput"
						rows="2"
						id={fieldId('label')}
						name="label"
						bind:value={nv.label}
						placeholder={s.labelHint}
						aria-invalid={newFailed?.errors?.label ? 'true' : undefined}
						aria-describedby={err('label')}></textarea>
					<FieldError errors={newFailed?.errors} path="label" />
				</div>
				<div>
					<label class="alabel" for={fieldId('sourceUrl')}>{s.source}</label>
					<input
						class="ainput font-mono text-[14px]"
						type="url"
						pattern="https://.+"
						id={fieldId('sourceUrl')}
						name="sourceUrl"
						bind:value={nv.sourceUrl}
						onblur={() => (touched = true)}
						aria-invalid={newSourceBad ? 'true' : undefined}
						aria-describedby={err('sourceUrl')}
					/>
					{#if newSourceBad && !newFailed?.errors?.sourceUrl}<p class="aerr">{t.errors.https}</p>{/if}
					<FieldError errors={newFailed?.errors} path="sourceUrl" />
				</div>
				<button class="pbtn" type="submit" disabled={adding}>{s.add}</button>
			</form>
		</section>
	</div>
</div>
