<!--
  Article editor. Header fields, an example picked from the scenario collection (copied into the
  article), flag zones, the two advice lists and an optional real case with an https source.
  Right column: the example preview and a plain preview of the article text.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { beforeNavigate } from '$app/navigation';
	import { enhance } from '$app/forms';
	import type { Trigger, World } from '$lib/api/types';
	import { common } from '$lib/i18n/cs/common';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { canon, fieldId, replayEarlyChoices } from '$lib/admin/form';
	import {
		applyArticleOp,
		encodeOp,
		type ArticleDraft,
		type ListKey,
		type Op,
		type PickableScenario
	} from '$lib/admin/draft';
	import {
		TRIGGERS,
		WORLDS,
		isHttpsUrl,
		realBrandHints,
		sourceHost,
		type FieldErrors
	} from '$lib/admin/rules';
	import { formatStamp } from '$lib/admin/format';
	import Icon from '$lib/ui/Icon.svelte';
	import ApprovePanel from './ApprovePanel.svelte';
	import ErrorSummary from './ErrorSummary.svelte';
	import FieldError from './FieldError.svelte';
	import PreviewPane from './PreviewPane.svelte';
	import StatusChip from './StatusChip.svelte';

	interface Props {
		start: ArticleDraft;
		isNew: boolean;
		record: { approved: boolean; updatedAt: string } | null;
		scenarios: PickableScenario[];
		errors: FieldErrors | null;
		message: string | null;
		flash: string | null;
	}
	let { start, isNew, record, scenarios, errors, message, flash }: Props = $props();

	const f = t.articleForm;
	// The page re-keys this component when the saved record changes.
	// svelte-ignore state_referenced_locally
	let draft = $state<ArticleDraft>(structuredClone(start));
	// svelte-ignore state_referenced_locally
	const initial = canon(start);
	const dirty = $derived(canon(draft) !== initial);
	let saving = $state(false);
	let tab = $state<'edit' | 'preview'>('edit');
	let sourceTouched = $state(false);
	let formEl = $state<HTMLFormElement>();
	onMount(() => formEl && replayEarlyChoices(formEl));

	const exampleId = $derived(draft.example?.scenarioId ?? '');
	const inList = $derived(scenarios.some((s) => s.id === exampleId));
	const zones = $derived(draft.example ? draft.example.items.flatMap((i) => i.parts) : []);
	const hints = $derived(draft.example ? realBrandHints(draft.example) : {});
	const sourceBad = $derived(
		draft.hasRealCase &&
			(sourceTouched || !!errors?.['realCase.sourceUrl']) &&
			!isHttpsUrl(draft.realCase.sourceUrl)
	);

	function pick(id: string) {
		const s = scenarios.find((x) => x.id === id);
		if (!s) return;
		draft.example = structuredClone(s.scenario);
		draft.flagZoneIds = [...s.flagZoneIds];
	}

	const a = (path: string) => {
		const bad = !!errors?.[path]?.length;
		return {
			id: fieldId(path),
			name: path,
			'aria-invalid': bad ? ('true' as const) : undefined,
			'aria-describedby': bad ? `${fieldId(path)}-err` : undefined
		};
	};

	const labels = $derived.by(() => {
		const l: Record<string, string> = {
			'': '',
			slug: f.slug,
			world: f.world,
			trick: f.trick,
			title: f.articleTitle,
			lead: f.lead,
			example: f.example,
			flagZoneIds: f.s2,
			whyItWorks: f.s3,
			whatToDo: f.s4,
			realCase: f.s5,
			'realCase.text': f.caseText,
			'realCase.sourceUrl': f.caseSource
		};
		draft.whyItWorks.forEach((_, i) => (l[`whyItWorks[${i}]`] = f.reason(i + 1)));
		draft.whatToDo.forEach((_, i) => (l[`whatToDo[${i}]`] = f.step(i + 1)));
		return l;
	});

	function op(o: Op) {
		return {
			type: 'submit' as const,
			name: '_op',
			value: encodeOp(o),
			formaction: '?/op',
			formnovalidate: true,
			onclick: (e: MouseEvent) => {
				e.preventDefault();
				applyArticleOp(draft, o);
			}
		};
	}

	beforeNavigate(({ cancel, type }) => {
		if (!dirty || saving) return;
		if (type === 'leave') cancel();
		else if (!confirm(t.editor.leaveConfirm)) cancel();
	});
</script>

{#snippet list(key: ListKey & ('whyItWorks' | 'whatToDo'), label: (n: number) => string, addLabel: string)}
	<FieldError {errors} path={key} />
	<ol class="mt-3 grid gap-2" id={fieldId(key)}>
		{#each draft[key] as _item, k (k)}
			<li class="flex items-start gap-2">
				<span class="num mt-2.5 w-5 shrink-0 text-right text-[13px] text-print-3">{k + 1}.</span>
				<div class="min-w-0 flex-1">
					<textarea
						class="ainput"
						rows="2"
						{...a(`${key}[${k}]`)}
						bind:value={draft[key][k]}
						aria-label={label(k + 1)}></textarea>
					<FieldError {errors} path="{key}[{k}]" />
				</div>
				<span class="flex shrink-0 flex-col sm:flex-row">
					<button
						class="aicon"
						{...op({ op: 'listMove', key, i: k, d: -1 })}
						disabled={k === 0}
						aria-label={t.editor.up}
					>
						<Icon name="chevron-up" size={18} />
					</button>
					<button
						class="aicon"
						{...op({ op: 'listMove', key, i: k, d: 1 })}
						disabled={k === draft[key].length - 1}
						aria-label={t.editor.down}
					>
						<Icon name="chevron-down" size={18} />
					</button>
					<button
						class="aicon"
						{...op({ op: 'listRemove', key, i: k })}
						disabled={draft[key].length === 1}
						aria-label="{t.editor.remove}: {label(k + 1)}"
					>
						<Icon name="close" size={18} />
					</button>
				</span>
			</li>
		{/each}
	</ol>
	<button class="abtn mt-3" {...op({ op: 'listAdd', key })} disabled={draft[key].length >= 8}>
		<Icon name="plus" size={16} />{addLabel}
	</button>
{/snippet}

<div class="sticky top-[6.25rem] z-30 -mx-4 mb-4 border-b border-rule bg-paper-2/95 px-4 py-2 lg:hidden">
	<div class="grid grid-cols-2 rounded-md border border-rule bg-paper p-0.5 text-[14px]" role="tablist">
		{#each [['edit', t.editor.editTab], ['preview', t.editor.previewTab]] as [k, label] (k)}
			<button
				type="button"
				role="tab"
				aria-selected={tab === k}
				class="min-h-10 rounded font-semibold text-print-2"
				class:tab-on={tab === k}
				onclick={() => (tab = k as 'edit' | 'preview')}
			>
				{label}
			</button>
		{/each}
	</div>
</div>

<div
	class="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(320px,400px)] xl:grid-cols-[minmax(0,1fr)_420px]"
>
	<form
		bind:this={formEl}
		id="article-form"
		method="post"
		action="?/save"
		class="grid min-w-0 grid-cols-1 gap-5"
		class:max-lg:hidden={tab === 'preview'}
		use:enhance={() => {
			saving = true;
			return async ({ update }) => {
				await update({ reset: false });
				saving = false;
			};
		}}
	>
		<span id="f-form"></span>
		<ErrorSummary {errors} {message} {labels} />
		{#if record?.approved}
			<p class="rounded-md border border-[#e3c46f] bg-[#fdf6e0] px-4 py-2.5 text-[14px] text-[#5c4400]">
				{t.editor.approvedEditWarn.article}
			</p>
		{/if}

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s1}</h2>
			<div class="mt-4 grid gap-4 md:grid-cols-2">
				<div class="md:col-span-2">
					<label class="alabel" for={fieldId('slug')}>{f.slug}</label>
					<div class="flex items-stretch">
						<span
							class="flex items-center rounded-l-md border border-r-0 border-[#c3cbd8] bg-paper-2 px-2.5 font-mono text-[13.5px] text-print-3"
						>
							{f.slugPrefix}
						</span>
						{#if isNew}
							<input
								class="ainput rounded-l-none font-mono"
								{...a('slug')}
								bind:value={draft.slug}
								autocomplete="off"
								spellcheck="false"
								placeholder="nove-cislo-kod"
							/>
						{:else}
							<input
								class="ainput rounded-l-none font-mono"
								id={fieldId('slug')}
								value={draft.slug}
								readonly
							/>
						{/if}
					</div>
					<p class="ahint">{isNew ? f.slugHint : f.slugLocked}</p>
					<FieldError {errors} path="slug" />
				</div>
				<div>
					<label class="alabel" for={fieldId('world')}>{f.world}</label>
					<select
						class="ainput"
						{...a('world')}
						onchange={(e) => (draft.world = e.currentTarget.value as World)}
					>
						{#each WORLDS as w (w)}
							<option value={w} selected={draft.world === w}>{common.worlds[w]}</option>
						{/each}
					</select>
					<FieldError {errors} path="world" />
				</div>
				<div>
					<label class="alabel" for={fieldId('trick')}>{f.trick}</label>
					<select
						class="ainput"
						{...a('trick')}
						onchange={(e) => (draft.trick = e.currentTarget.value as Trigger)}
					>
						{#each TRIGGERS as tr (tr)}
							<option value={tr} selected={draft.trick === tr}>{common.triggers[tr]}</option>
						{/each}
					</select>
					<FieldError {errors} path="trick" />
				</div>
				<div class="md:col-span-2">
					<label class="alabel" for={fieldId('title')}>{f.articleTitle}</label>
					<input class="ainput text-[16px] font-semibold" {...a('title')} bind:value={draft.title} />
					<FieldError {errors} path="title" />
				</div>
				<div class="md:col-span-2">
					<label class="alabel" for={fieldId('lead')}>{f.lead}</label>
					<textarea class="ainput" rows="3" {...a('lead')} bind:value={draft.lead}></textarea>
					<FieldError {errors} path="lead" />
				</div>
			</div>
		</section>

		<section class="card p-4 md:p-5" id={fieldId('flagZoneIds')}>
			<h2 class="ah2">{f.s2}</h2>
			<div class="mt-4">
				<label class="alabel" for={fieldId('example')}>{f.example}</label>
				<select
					class="ainput"
					id={fieldId('example')}
					name="_exampleId"
					onchange={(e) => pick(e.currentTarget.value)}
					aria-invalid={errors?.example ? 'true' : undefined}
				>
					{#if !draft.example}<option value="" disabled selected>{f.exampleNone}</option>{/if}
					{#if draft.example && !inList}
						<option value={exampleId} selected>{f.exampleCurrent(exampleId)}</option>
					{/if}
					{#each scenarios as s (s.id)}
						<option value={s.id} selected={s.id === exampleId}>
							{s.name} · {s.id}{s.approved ? '' : ` (${t.states.draft.toLowerCase()})`}
						</option>
					{/each}
				</select>
				<input type="hidden" name="_example" value={draft.example ? JSON.stringify(draft.example) : ''} />
				<p class="ahint">{f.exampleHint}</p>
				<FieldError {errors} path="example" />
				{#each Object.entries(hints) as [, names] (names.join())}
					{#each names as b (b)}<p class="aerr">{t.errors.realBrand(b)}</p>{/each}
				{/each}
			</div>

			{#if zones.length}
				<p class="alabel mt-5">{f.flagsLead}</p>
				<ul class="grid gap-1.5">
					{#each zones as z (z.zoneId)}
						<li>
							<label
								class="zone flex min-h-11 items-start gap-2.5 rounded-md border px-3 py-2 font-phone text-[14px]"
								class:is-flag={draft.flagZoneIds.includes(z.zoneId)}
							>
								<input
									type="checkbox"
									name="flagZoneIds"
									value={z.zoneId}
									bind:group={draft.flagZoneIds}
									class="mt-0.5 size-4 shrink-0 accent-warn"
								/>
								<span class="min-w-0" class:font-mono={z.kind === 'link'}>{z.text}</span>
							</label>
						</li>
					{/each}
				</ul>
			{/if}
			<FieldError {errors} path="flagZoneIds" />
		</section>

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s3}</h2>
			{@render list('whyItWorks', f.reason, f.addReason)}
		</section>

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s4}</h2>
			{@render list('whatToDo', f.step, f.addStep)}
		</section>

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s5}</h2>
			<label class="mt-3 flex min-h-11 items-center gap-2.5 text-[14.5px] font-semibold">
				<input
					type="checkbox"
					name="hasRealCase"
					bind:checked={draft.hasRealCase}
					class="size-4 accent-signal"
				/>
				{f.hasCase}
			</label>
			{#if draft.hasRealCase}
				<div class="mt-3 grid gap-4">
					<div>
						<label class="alabel" for={fieldId('realCase.text')}>{f.caseText}</label>
						<textarea class="ainput" rows="4" {...a('realCase.text')} bind:value={draft.realCase.text}
						></textarea>
						<p class="ahint">{f.caseTextHint}</p>
						<FieldError {errors} path="realCase.text" />
					</div>
					<div>
						<label class="alabel" for={fieldId('realCase.sourceUrl')}>{f.caseSource}</label>
						<input
							class="ainput font-mono text-[14px]"
							type="url"
							inputmode="url"
							pattern="https://.+"
							{...a('realCase.sourceUrl')}
							aria-invalid={sourceBad ? 'true' : undefined}
							bind:value={draft.realCase.sourceUrl}
							onblur={() => (sourceTouched = true)}
							placeholder="https://policie.gov.cz/…"
						/>
						{#if sourceBad && !errors?.['realCase.sourceUrl']}<p class="aerr">{t.errors.https}</p>{/if}
						<FieldError {errors} path="realCase.sourceUrl" />
					</div>
				</div>
			{:else}
				<input type="hidden" name="realCase.text" value={draft.realCase.text} />
				<input type="hidden" name="realCase.sourceUrl" value={draft.realCase.sourceUrl} />
			{/if}
		</section>
	</form>

	<aside class="grid min-w-0 gap-4 lg:sticky lg:top-6" class:max-lg:hidden={tab === 'edit'}>
		<PreviewPane
			scenario={draft.example}
			flagZoneIds={draft.flagZoneIds}
			onFlags={(ids) => (draft.flagZoneIds = ids)}
		/>
		<article class="card p-4 md:p-5" aria-label={f.proof}>
			<p class="text-[12.5px] font-semibold text-print-3">
				{f.proof} · {common.worlds[draft.world]} · {common.triggers[draft.trick]}
			</p>
			<h3 class="mt-2 text-[1.25rem]/[1.25] font-semibold">{draft.title || '…'}</h3>
			{#if draft.lead}<p class="mt-2 text-[14.5px]/[1.5] text-print-2">{draft.lead}</p>{/if}
			{#if draft.whyItWorks.some((x) => x.trim())}
				<h4 class="mt-4 text-[13.5px] font-semibold">{f.proofWhy}</h4>
				<ul class="mt-1 list-disc pl-5 text-[14px]/[1.5] text-print-2">
					{#each draft.whyItWorks.filter((x) => x.trim()) as x, i (i)}<li>{x}</li>{/each}
				</ul>
			{/if}
			{#if draft.whatToDo.some((x) => x.trim())}
				<h4 class="mt-4 text-[13.5px] font-semibold">{f.proofWhat}</h4>
				<ol class="mt-1 list-decimal pl-5 text-[14px]/[1.5] text-print-2">
					{#each draft.whatToDo.filter((x) => x.trim()) as x, i (i)}<li>{x}</li>{/each}
				</ol>
			{/if}
			{#if draft.hasRealCase && draft.realCase.text.trim()}
				<blockquote class="mt-4 border-l-2 border-rule pl-3 text-[14px]/[1.5] text-print-2">
					{draft.realCase.text}
					{#if isHttpsUrl(draft.realCase.sourceUrl)}
						<span class="mt-1 block text-[12.5px] text-print-3">{sourceHost(draft.realCase.sourceUrl)}</span>
					{/if}
				</blockquote>
			{/if}
		</article>
	</aside>
</div>

<div
	class="sticky bottom-0 z-30 -mx-4 mt-8 flex flex-wrap items-center gap-x-4 gap-y-2 border-t border-rule bg-paper/95 px-4 py-3 sm:backdrop-blur-[2px] lg:-mx-8 lg:px-8"
>
	<div class="mr-auto flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 text-[13.5px]" aria-live="polite">
		{#if record}<StatusChip approved={record.approved} />{/if}
		{#if dirty}
			<span class="font-semibold text-print">{t.editor.dirty}</span>
		{:else if flash}
			<span class="flex items-center gap-1.5 text-print-2"><Icon name="check" size={16} />{flash}</span>
		{:else if record}
			<span class="text-print-3">{t.editor.updated(formatStamp(record.updatedAt))}</span>
		{/if}
	</div>
	<button
		type="submit"
		form="article-form"
		class="pbtn !min-h-11"
		class:pbtn-outline={!isNew && !dirty}
		disabled={saving}
	>
		{saving ? t.editor.saving : t.editor.save}
	</button>
	{#if record}
		<ApprovePanel kind="article" approved={record.approved} checks={t.approve.checks.article} {dirty} />
	{/if}
</div>

<style>
	.zone {
		border-color: var(--color-rule);
		cursor: pointer;
	}
	.zone.is-flag {
		border-color: color-mix(in oklab, var(--color-warn) 45%, transparent);
		background: #fdf1f0;
	}
	.tab-on {
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 0 0 0 1px var(--color-signal);
	}
</style>
