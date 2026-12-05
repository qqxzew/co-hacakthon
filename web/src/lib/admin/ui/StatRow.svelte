<!--
  One stat, edited in place. The inputs look like text until hovered or focused. Save posts `?/save`
  with `_id`; approve is a sibling form (forms can't nest).
-->
<script lang="ts">
	import { enhance } from '$app/forms';
	import type { Stat, StatRecord } from '$lib/api/types';
	import { canon, fieldId } from '$lib/admin/form';
	import { formatStamp } from '$lib/admin/format';
	import { isHttpsUrl, sourceHost, type FieldErrors } from '$lib/admin/rules';
	import { admin as t } from '$lib/i18n/cs/admin';
	import Icon from '$lib/ui/Icon.svelte';
	import ApprovePanel from './ApprovePanel.svelte';
	import FieldError from './FieldError.svelte';
	import StatusChip from './StatusChip.svelte';

	interface Props {
		record: StatRecord;
		/** Values + errors from a failed save of this row. */
		failed: { values: Stat; errors: FieldErrors; message: string | null } | null;
		flash: string | null;
	}
	let { record, failed, flash }: Props = $props();

	// svelte-ignore state_referenced_locally
	const base: Stat = { id: record.id, value: record.value, label: record.label, sourceUrl: record.sourceUrl };
	// svelte-ignore state_referenced_locally
	let v = $state<Stat>({ ...(failed?.values ?? base) });
	const dirty = $derived(canon(v) !== canon(base));
	const errors = $derived(failed?.errors ?? null);
	let saving = $state(false);
	let touched = $state(false);
	const sourceBad = $derived((touched || !!errors?.sourceUrl) && !isHttpsUrl(v.sourceUrl));
	const p = (k: string) => `stat-${record.id}-${k}`;
	const err = (k: string) => (errors?.[k]?.length ? `${fieldId(k)}-err` : undefined);
</script>

<li id="stat-{record.id}" class="scroll-mt-28 px-4 py-4 md:px-5" class:is-flash={!!flash}>
	<div class="flex flex-col gap-3 md:flex-row md:items-start md:gap-6">
		<form
			method="post"
			action="?/save"
			class="grid min-w-0 flex-1 grid-cols-1 gap-1 md:grid-cols-[minmax(9rem,13rem)_minmax(0,1fr)] md:gap-x-5"
			use:enhance={() => {
				saving = true;
				return async ({ update }) => {
					await update({ reset: false });
					saving = false;
				};
			}}
		>
			<input type="hidden" name="_id" value={record.id} />
			<div>
				<label class="sr-only" for={p('value')}>{t.stats.value}</label>
				<input
					id={p('value')}
					name="value"
					class="inline num w-full text-[1.65rem] leading-tight font-semibold"
					bind:value={v.value}
					aria-invalid={errors?.value ? 'true' : undefined}
					aria-describedby={err('value')}
				/>
				<FieldError {errors} path="value" />
			</div>
			<div class="min-w-0">
				<label class="sr-only" for={p('label')}>{t.stats.label}</label>
				<textarea
					id={p('label')}
					name="label"
					rows="2"
					class="inline w-full resize-none text-[15px]/[1.45]"
					bind:value={v.label}
					aria-invalid={errors?.label ? 'true' : undefined}
					aria-describedby={err('label')}></textarea>
				<FieldError {errors} path="label" />
				{#if failed?.message}<p class="aerr">{failed.message}</p>{/if}
			</div>
			<div class="min-w-0 md:col-span-2">
				<div class="mt-1 flex flex-wrap items-center gap-x-2 gap-y-0.5">
					<label class="shrink-0 text-[12.5px] font-semibold text-print-3" for={p('src')}>
						{t.stats.source}
					</label>
					<input
						id={p('src')}
						name="sourceUrl"
						type="url"
						pattern="https://.+"
						class="inline order-last w-full font-mono text-[12.5px] text-print-2 md:order-none md:w-auto md:min-w-0 md:flex-1"
						bind:value={v.sourceUrl}
						onblur={() => (touched = true)}
						aria-invalid={sourceBad ? 'true' : undefined}
						aria-describedby={err('sourceUrl')}
					/>
					{#if isHttpsUrl(v.sourceUrl)}
						<a
							href={v.sourceUrl}
							target="_blank"
							rel="noopener noreferrer"
							class="flex shrink-0 items-center gap-1 text-[12.5px] text-signal hover:underline max-md:ml-auto"
						>
							{sourceHost(v.sourceUrl)}<Icon name="external" size={13} />
						</a>
					{/if}
				</div>
				{#if sourceBad && !errors?.sourceUrl}<p class="aerr">{t.errors.https}</p>{/if}
				<FieldError {errors} path="sourceUrl" />
			</div>
			{#if dirty || errors}
				<div class="mt-2 flex items-center gap-3 md:col-start-2">
					<button
						class="pbtn !min-h-9 pointer-coarse:!min-h-11 !px-3 !py-1 text-[13.5px]"
						type="submit"
						disabled={saving}
					>
						{t.stats.save}
					</button>
					{#if record.approved}<span class="text-[12.5px] text-print-3">{t.stats.editHint}</span>{/if}
				</div>
			{:else}
				<noscript><button class="abtn mt-2 md:col-start-2" type="submit">{t.stats.save}</button></noscript>
			{/if}
		</form>

		<div class="flex shrink-0 flex-wrap items-center gap-3 md:flex-col md:items-end">
			<StatusChip approved={record.approved} />
			<ApprovePanel
				kind="stat"
				approved={record.approved}
				checks={[t.stats.approveCheck]}
				{dirty}
				hidden={{ _id: record.id }}
				placement="down"
				compact
			/>
		</div>
	</div>
	<p class="mt-2 flex flex-wrap gap-x-3 text-[12.5px] text-print-3">
		<span class="font-mono">{record.id}</span>
		<span class="num">{t.list.updated} {formatStamp(record.updatedAt)}</span>
		{#if flash}<span class="flex items-center gap-1 font-semibold text-print" role="status">
				<Icon name="check" size={14} />{flash}
			</span>{/if}
	</p>
</li>

<style>
	.inline {
		border: 1px solid transparent;
		border-radius: 0.3rem;
		background: transparent;
		padding: 0.15rem 0.35rem;
		margin-left: -0.35rem;
		color: inherit;
	}
	.inline:hover {
		border-color: var(--color-rule);
		border-style: dashed;
	}
	.inline:focus {
		border-style: solid;
		border-color: var(--color-signal);
		background: #fff;
		outline: 2px solid color-mix(in oklab, var(--color-signal) 30%, transparent);
		outline-offset: 0;
	}
	.inline[aria-invalid='true'] {
		border-color: var(--color-warn);
		border-style: solid;
	}
	.is-flash {
		background: color-mix(in oklab, var(--color-mark) 60%, transparent);
	}
</style>
