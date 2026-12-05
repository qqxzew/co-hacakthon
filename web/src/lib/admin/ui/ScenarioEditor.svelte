<!--
  Scenario editor. Form on the left, live ScenarioView preview on the right (tabs on a phone).
  Every input is named with its contract path, so the form also posts without JavaScript; structural
  buttons (add/remove/reorder) run locally with JS and fall back to the `?/op` action without it.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { beforeNavigate } from '$app/navigation';
	import { enhance } from '$app/forms';
	import type { ScenarioItem, Trigger, World } from '$lib/api/types';
	import { brands } from '$lib/content/catalog';
	import { common } from '$lib/i18n/cs/common';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { canon, fieldId, replayEarlyChoices } from '$lib/admin/form';
	import { applyScenarioOp, encodeOp, needsOptions, type Op, type ScenarioDraft } from '$lib/admin/draft';
	import {
		CHANNELS,
		FROMS,
		KINDS,
		TRIGGERS,
		WORLDS,
		ZONE_KINDS,
		realBrandHints,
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
		start: ScenarioDraft;
		isNew: boolean;
		record: { approved: boolean; updatedAt: string } | null;
		errors: FieldErrors | null;
		message: string | null;
		flash: string | null;
	}
	let { start, isNew, record, errors, message, flash }: Props = $props();

	const f = t.scenarioForm;
	// The page re-keys this component when the saved record changes, so `start` is read once on purpose.
	// svelte-ignore state_referenced_locally
	let draft = $state<ScenarioDraft>(structuredClone(start));
	// svelte-ignore state_referenced_locally
	const initial = canon(start);
	const dirty = $derived(canon(draft) !== initial);
	let saving = $state(false);
	let tab = $state<'edit' | 'preview'>('edit');
	let formEl = $state<HTMLFormElement>();
	onMount(() => formEl && replayEarlyChoices(formEl));

	const brand = $derived(brands.find((b) => b.name === draft.scenario.brand));
	const hints = $derived(realBrandHints(draft.scenario));
	const withOptions = $derived(needsOptions(draft.kinds));
	const flagged = $derived(
		draft.scenario.items.flatMap((it) => it.parts).filter((p) => draft.flagZoneIds.includes(p.zoneId))
	);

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
			id: f.id,
			isScam: f.isScam,
			world: f.world,
			trigger: f.trigger,
			level: f.level,
			kinds: f.kinds,
			'scenario.channel': f.channel,
			'scenario.brand': f.brand,
			'scenario.sender.name': f.senderName,
			'scenario.sender.handle': f.senderHandle,
			'scenario.items': f.s3,
			flagZoneIds: f.s4,
			options: f.s5,
			correctOptionId: f.s5,
			breakdown: f.s6
		};
		draft.scenario.items.forEach((it, i) => {
			l[`scenario.items[${i}]`] = f.item(i + 1);
			it.parts.forEach(
				(_, j) => (l[`scenario.items[${i}].parts[${j}]`] = `${f.item(i + 1)}, ${f.part(j + 1).toLowerCase()}`)
			);
		});
		draft.options.forEach((_, i) => (l[`options[${i}]`] = f.option(i + 1)));
		draft.lines.forEach((_, i) => (l[`breakdown.lines[${i}]`] = f.line(i + 1)));
		return l;
	});

	/** Op button attrs: local with JS, `?/op` round-trip without it. */
	function op(o: Op) {
		return {
			type: 'submit' as const,
			name: '_op',
			value: encodeOp(o),
			formaction: '?/op',
			formnovalidate: true,
			onclick: (e: MouseEvent) => {
				e.preventDefault();
				applyScenarioOp(draft, o);
			}
		};
	}

	beforeNavigate(({ cancel, type }) => {
		if (!dirty || saving) return;
		if (type === 'leave') cancel();
		else if (!confirm(t.editor.leaveConfirm)) cancel();
	});

	const triggerLabel = (tr: (typeof TRIGGERS)[number]) => `${common.triggers[tr]} (${t.triggerHints[tr]})`;
</script>

<div class="lg:hidden sticky top-[6.25rem] z-30 -mx-4 mb-4 border-b border-rule bg-paper-2/95 px-4 py-2">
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
		id="scenario-form"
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
				{t.editor.approvedEditWarn.scenario}
			</p>
		{/if}

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s1}</h2>
			<div class="mt-4 grid gap-4 md:grid-cols-2">
				<div>
					<label class="alabel" for={fieldId('id')}>{f.id}</label>
					{#if isNew}
						<input
							class="ainput font-mono"
							{...a('id')}
							bind:value={draft.id}
							autocomplete="off"
							spellcheck="false"
							placeholder="sc-gam-friend-03"
						/>
						<p class="ahint">{f.idHint}</p>
					{:else}
						<input
							class="ainput font-mono"
							id={fieldId('id')}
							value={draft.id}
							readonly
							aria-describedby="id-locked"
						/>
						<p class="ahint" id="id-locked">{f.idLocked}</p>
					{/if}
					<FieldError {errors} path="id" />
				</div>
				<fieldset id={fieldId('isScam')}>
					<legend class="alabel">{f.isScam}</legend>
					<div class="seg">
						<label>
							<input type="radio" name="isScam" value={true} bind:group={draft.isScam} /><span>{f.scam}</span>
						</label>
						<label>
							<input type="radio" name="isScam" value={false} bind:group={draft.isScam} /><span>
								{f.legit}
							</span>
						</label>
					</div>
					<FieldError {errors} path="isScam" />
				</fieldset>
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
				{#if draft.isScam}
					<div>
						<label class="alabel" for={fieldId('trigger')}>{f.trigger}</label>
						<select
							class="ainput"
							{...a('trigger')}
							onchange={(e) => (draft.trigger = (e.currentTarget.value || null) as Trigger | null)}
						>
							<option value="" disabled selected={!draft.trigger}>–</option>
							{#each TRIGGERS as tr (tr)}
								<option value={tr} selected={draft.trigger === tr}>{triggerLabel(tr)}</option>
							{/each}
						</select>
						<FieldError {errors} path="trigger" />
					</div>
				{/if}
				<fieldset id={fieldId('level')}>
					<legend class="alabel">{f.level}</legend>
					<div class="seg">
						{#each [1, 2, 3] as const as lv (lv)}
							<label>
								<input type="radio" name="level" value={lv} bind:group={draft.level} /><span>
									<span class="num">{lv}</span>
									{f.levels[lv]}
								</span>
							</label>
						{/each}
					</div>
					<FieldError {errors} path="level" />
				</fieldset>
				<fieldset id={fieldId('kinds')} class="md:col-span-2">
					<legend class="alabel">{f.kinds}</legend>
					<div class="flex flex-wrap gap-2">
						{#each KINDS as k (k)}
							<label class="check-chip">
								<input type="checkbox" name="kinds" value={k} bind:group={draft.kinds} />
								<span>{t.kinds[k]}</span>
							</label>
						{/each}
					</div>
					<FieldError {errors} path="kinds" />
				</fieldset>
			</div>
		</section>

		<section class="card p-4 md:p-5">
			<h2 class="ah2">{f.s2}</h2>
			<div class="mt-4 grid gap-4 md:grid-cols-2">
				<fieldset class="md:col-span-2" id={fieldId('scenario.channel')}>
					<legend class="alabel">{f.channel}</legend>
					<div class="seg flex-wrap">
						{#each CHANNELS as ch (ch)}
							<label>
								<input
									type="radio"
									name="scenario.channel"
									value={ch}
									bind:group={draft.scenario.channel}
								/><span>{f.channels[ch]}</span>
							</label>
						{/each}
					</div>
					<FieldError {errors} path="scenario.channel" />
				</fieldset>
				<div class="md:col-span-2">
					<label class="alabel" for={fieldId('scenario.brand')}>{f.brand}</label>
					<select
						class="ainput md:max-w-sm"
						{...a('scenario.brand')}
						onchange={(e) => {
							const v = e.currentTarget.value;
							if (v) draft.scenario.brand = v;
							else delete draft.scenario.brand;
						}}
					>
						<option value="" selected={!draft.scenario.brand}>{f.noBrand}</option>
						{#each brands as b (b.id)}
							<option value={b.name} selected={draft.scenario.brand === b.name}>
								{b.name}{t.brandKinds[b.id] ? ` (${t.brandKinds[b.id]})` : ''}
							</option>
						{/each}
					</select>
					{#if brand}
						<p class="mt-1.5 flex flex-wrap gap-x-4 gap-y-1 font-mono text-[12.5px] text-print-2">
							<span><span class="font-sans text-print-3">{f.brandReal}:</span> {brand.domain}</span>
							<span>
								<span class="font-sans text-print-3">{f.brandFake}:</span>
								{brand.fakeDomains.join(', ')}
							</span>
						</p>
					{/if}
					<FieldError {errors} path="scenario.brand" />
				</div>
				<div>
					<label class="alabel" for={fieldId('scenario.sender.name')}>{f.senderName}</label>
					<input
						class="ainput"
						{...a('scenario.sender.name')}
						bind:value={draft.scenario.sender.name}
						autocomplete="off"
					/>
					<FieldError {errors} path="scenario.sender.name" />
				</div>
				<div>
					<label class="alabel" for={fieldId('scenario.sender.handle')}>
						{f.senderHandle} <span class="font-normal text-print-3">({t.editor.optional})</span>
					</label>
					<input
						class="ainput"
						{...a('scenario.sender.handle')}
						bind:value={draft.scenario.sender.handle}
						autocomplete="off"
					/>
					<FieldError {errors} path="scenario.sender.handle" />
				</div>
				<div class="flex flex-wrap gap-x-6 gap-y-2 md:col-span-2">
					<label class="flex min-h-11 items-center gap-2.5 text-[14.5px]">
						<input
							type="checkbox"
							name="scenario.sender.verified"
							bind:checked={draft.scenario.sender.verified}
							class="size-4 accent-signal"
						/>
						{f.verified}
					</label>
					<label class="flex min-h-11 items-center gap-2.5 text-[14.5px]">
						<input
							type="checkbox"
							name="scenario.sender.looksLikeClassmate"
							bind:checked={draft.scenario.sender.looksLikeClassmate}
							class="size-4 accent-signal"
						/>
						{f.classmate}
					</label>
				</div>
			</div>
		</section>

		<section class="card p-4 md:p-5" id={fieldId('scenario.items')}>
			<h2 class="ah2">{f.s3}</h2>
			<p class="ahint">{f.partsHint}</p>
			<FieldError {errors} path="scenario.items" />
			<ol class="mt-4 grid gap-4">
				{#each draft.scenario.items as item, i (item.itemId)}
					{@const ip = `scenario.items[${i}]`}
					<li class="rounded-md border border-rule bg-paper-2/50">
						<input type="hidden" name="{ip}.itemId" value={item.itemId} />
						<div class="flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-rule px-3 py-2">
							<h3 class="mr-auto text-[14px] font-semibold">{f.item(i + 1)}</h3>
							<label class="flex items-center gap-1.5 text-[13px] text-print-2">
								{f.from}
								<select
									class="ainput !min-h-9 pointer-coarse:!min-h-11 !w-auto !py-1 text-[13.5px]"
									name="{ip}.from"
									onchange={(e) => (item.from = e.currentTarget.value as ScenarioItem['from'])}
								>
									{#each FROMS as fr (fr)}
										<option value={fr} selected={item.from === fr}>{f.fromOpts[fr]}</option>
									{/each}
								</select>
							</label>
							<label class="flex items-center gap-1.5 text-[13px] text-print-2">
								{f.delay}
								<input
									class="ainput num !min-h-9 pointer-coarse:!min-h-11 !w-24 !py-1 text-[13.5px]"
									type="number"
									min="0"
									step="100"
									{...a(`${ip}.delayMs`)}
									bind:value={item.delayMs}
								/>
								{f.delayUnit}
							</label>
							<span class="flex">
								<button
									class="aicon"
									{...op({ op: 'moveItem', i, d: -1 })}
									disabled={i === 0}
									aria-label={t.editor.up}
								>
									<Icon name="chevron-up" size={18} />
								</button>
								<button
									class="aicon"
									{...op({ op: 'moveItem', i, d: 1 })}
									disabled={i === draft.scenario.items.length - 1}
									aria-label={t.editor.down}
								>
									<Icon name="chevron-down" size={18} />
								</button>
								<button
									class="aicon"
									{...op({ op: 'removeItem', i })}
									disabled={draft.scenario.items.length === 1}
									aria-label="{t.editor.remove}: {f.item(i + 1)}"
								>
									<Icon name="close" size={18} />
								</button>
							</span>
						</div>
						<FieldError {errors} path="{ip}.delayMs" />
						<FieldError {errors} path="{ip}.parts" />
						<ul class="grid gap-3 p-3">
							{#each item.parts as part, j (part.zoneId)}
								{@const zp = `${ip}.parts[${j}]`}
								{@const isFlag = draft.flagZoneIds.includes(part.zoneId)}
								<li
									class="part grid gap-2 rounded-md border bg-paper p-2.5"
									class:is-flag={draft.isScam && isFlag}
								>
									<input type="hidden" name="{zp}.zoneId" value={part.zoneId} />
									<div class="flex flex-wrap items-center gap-2">
										<span class="text-[12.5px] font-semibold text-print-3">{f.part(j + 1)}</span>
										<select
											class="ainput !min-h-9 pointer-coarse:!min-h-11 !w-auto !py-1 text-[13.5px]"
											name="{zp}.kind"
											aria-label={f.partKind}
											onchange={(e) => {
												const v = e.currentTarget.value as (typeof ZONE_KINDS)[number];
												if (v === 'text') delete part.kind;
												else part.kind = v;
											}}
										>
											{#each ZONE_KINDS as zk (zk)}
												<option value={zk} selected={(part.kind ?? 'text') === zk}>{f.partKinds[zk]}</option>
											{/each}
										</select>
										{#if draft.isScam}
											<label
												class="flag-toggle ml-1 flex min-h-9 pointer-coarse:min-h-11 items-center gap-1.5 rounded px-2 text-[13.5px] font-semibold"
											>
												<input
													type="checkbox"
													name="flagZoneIds"
													value={part.zoneId}
													bind:group={draft.flagZoneIds}
													class="size-4 accent-warn"
												/>
												{f.partFlag}
											</label>
										{/if}
										<span class="ml-auto flex">
											<button
												class="aicon"
												{...op({ op: 'movePart', i, j, d: -1 })}
												disabled={j === 0}
												aria-label={t.editor.up}
											>
												<Icon name="chevron-up" size={18} />
											</button>
											<button
												class="aicon"
												{...op({ op: 'movePart', i, j, d: 1 })}
												disabled={j === item.parts.length - 1}
												aria-label={t.editor.down}
											>
												<Icon name="chevron-down" size={18} />
											</button>
											<button
												class="aicon"
												{...op({ op: 'removePart', i, j })}
												disabled={item.parts.length === 1}
												aria-label="{t.editor.remove}: {f.part(j + 1)}"
											>
												<Icon name="close" size={18} />
											</button>
										</span>
									</div>
									<textarea
										class="ainput !min-h-[2.75rem] font-phone"
										rows={part.kind === 'link' ? 1 : 2}
										class:font-mono={part.kind === 'link'}
										{...a(`${zp}.text`)}
										bind:value={part.text}
										spellcheck={part.kind !== 'link'}></textarea>
									{#if hints[part.zoneId]}
										{#each hints[part.zoneId] as b (b)}<p class="aerr">{t.errors.realBrand(b)}</p>{/each}
									{/if}
									<FieldError {errors} path="{zp}.text" />
								</li>
							{/each}
						</ul>
						<div class="px-3 pb-3">
							<button class="abtn" {...op({ op: 'addPart', i })}>
								<Icon name="plus" size={16} />{f.addPart}
							</button>
						</div>
					</li>
				{/each}
			</ol>
			<button class="abtn mt-4" {...op({ op: 'addItem' })}><Icon name="plus" size={16} />{f.addItem}</button>
		</section>

		<section class="card p-4 md:p-5" id={fieldId('flagZoneIds')}>
			<h2 class="ah2">{f.s4}</h2>
			{#if draft.isScam}
				<p class="ahint">{f.flagsLead}</p>
				{#if flagged.length}
					<ul class="mt-3 flex flex-wrap gap-2">
						{#each flagged as z (z.zoneId)}
							<li
								class="max-w-full truncate rounded border border-warn/30 bg-[#fdf1f0] px-2 py-1 font-phone text-[13.5px] text-print"
							>
								{z.text || '…'}
							</li>
						{/each}
					</ul>
				{:else}
					<p class="mt-3 text-[14px] text-print-2">{f.flagsNone}</p>
				{/if}
			{:else}
				<p class="mt-2 text-[14px] text-print-2">{f.flagsLegit}</p>
			{/if}
			<FieldError {errors} path="flagZoneIds" />
		</section>

		{#if withOptions}
			<section class="card p-4 md:p-5" id={fieldId('options')}>
				<h2 class="ah2">{f.s5}</h2>
				<p class="ahint">{f.optionsLead}</p>
				<FieldError {errors} path="options" />
				<FieldError {errors} path="correctOptionId" />
				<ol class="mt-3 grid gap-2">
					{#each draft.options as o, k (o.optionId)}
						<li class="flex items-center gap-2">
							<input type="hidden" name="options[{k}].optionId" value={o.optionId} />
							<label
								class="flex min-h-11 shrink-0 items-center gap-1.5 text-[13px] text-print-2"
								title={f.correct}
							>
								<input
									type="radio"
									name="correctOptionId"
									value={o.optionId}
									bind:group={draft.correctOptionId}
									class="size-4 accent-signal"
								/>
								<span class="max-sm:sr-only">{f.correct}</span>
							</label>
							<input
								class="ainput min-w-0 flex-1 font-phone"
								{...a(`options[${k}].text`)}
								bind:value={o.text}
								aria-label={f.option(k + 1)}
							/>
							<button
								class="aicon shrink-0"
								{...op({ op: 'removeOption', i: k })}
								aria-label="{t.editor.remove}: {f.option(k + 1)}"
							>
								<Icon name="close" size={18} />
							</button>
						</li>
						<FieldError {errors} path="options[{k}].text" />
					{/each}
				</ol>
				<button class="abtn mt-3" {...op({ op: 'addOption' })}>
					<Icon name="plus" size={16} />{f.addOption}
				</button>
			</section>
		{:else}
			{#each draft.options as o, k (o.optionId)}
				<input type="hidden" name="options[{k}].optionId" value={o.optionId} />
				<input type="hidden" name="options[{k}].text" value={o.text} />
			{/each}
		{/if}

		{#if draft.isScam}
			<section class="card p-4 md:p-5" id={fieldId('breakdown')}>
				<h2 class="ah2">{f.s6}</h2>
				<p class="ahint">{f.breakdownLead}</p>
				<FieldError {errors} path="breakdown.lines" />
				<ol class="mt-3 grid gap-2" id={fieldId('breakdown.lines')}>
					{#each draft.lines as _line, k (k)}
						<li class="flex items-center gap-2">
							<span class="num w-5 shrink-0 text-right text-[13px] text-print-3">{k + 1}.</span>
							<input
								class="ainput min-w-0 flex-1"
								{...a(`breakdown.lines[${k}]`)}
								bind:value={draft.lines[k]}
								aria-label={f.line(k + 1)}
								maxlength="140"
							/>
							<button
								class="aicon shrink-0"
								{...op({ op: 'listRemove', key: 'lines', i: k })}
								disabled={draft.lines.length === 1}
								aria-label="{t.editor.remove}: {f.line(k + 1)}"
							>
								<Icon name="close" size={18} />
							</button>
						</li>
						<FieldError {errors} path="breakdown.lines[{k}]" />
					{/each}
				</ol>
				<button class="abtn mt-3" {...op({ op: 'listAdd', key: 'lines' })} disabled={draft.lines.length >= 3}>
					<Icon name="plus" size={16} />{f.addLine}
				</button>
			</section>
		{:else}
			{#each draft.lines as line, k (k)}<input
					type="hidden"
					name="breakdown.lines[{k}]"
					value={line}
				/>{/each}
		{/if}
		{#if !draft.isScam && draft.trigger}<input type="hidden" name="trigger" value={draft.trigger} />{/if}
	</form>

	<aside class="min-w-0 lg:sticky lg:top-6" class:max-lg:hidden={tab === 'edit'}>
		<PreviewPane
			scenario={draft.scenario}
			flagZoneIds={draft.flagZoneIds}
			canFlag={draft.isScam}
			onFlags={(ids) => (draft.flagZoneIds = ids)}
		/>
		{#if draft.isScam && draft.lines.some((l) => l.trim())}
			<div class="card mt-4 p-4">
				<p class="text-[13px] font-semibold text-print-3">
					{f.s6}{#if draft.trigger}{' '}· {common.triggers[draft.trigger]}{/if}
				</p>
				<ul class="mt-2 grid gap-1 text-[14.5px]">
					{#each draft.lines.filter((l) => l.trim()) as l, k (k)}<li>{l}</li>{/each}
				</ul>
			</div>
		{/if}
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
		form="scenario-form"
		class="pbtn !min-h-11"
		class:pbtn-outline={!isNew && !dirty}
		disabled={saving}
	>
		{saving ? t.editor.saving : t.editor.save}
	</button>
	{#if record}
		<ApprovePanel kind="scenario" approved={record.approved} checks={t.approve.checks.scenario} {dirty} />
	{/if}
</div>

<style>
	.seg {
		display: flex;
		gap: 0.375rem;
	}
	.seg label {
		position: relative;
	}
	.seg input,
	.check-chip input {
		position: absolute;
		opacity: 0;
		width: 1px;
		height: 1px;
	}
	.seg label > span,
	.check-chip > span {
		display: inline-flex;
		align-items: center;
		gap: 0.3rem;
		min-height: 2.75rem;
		padding: 0.4rem 0.85rem;
		border: 1px solid #c3cbd8;
		border-radius: 0.375rem;
		background: #fff;
		font-size: 14px;
		font-weight: 500;
		color: var(--color-print-2);
		cursor: pointer;
	}
	.seg input:checked + span,
	.check-chip input:checked + span {
		border-color: var(--color-signal);
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 0 0 0 1px var(--color-signal);
	}
	.seg input:focus-visible + span,
	.check-chip input:focus-visible + span {
		outline: 3px solid var(--color-signal);
		outline-offset: 2px;
	}
	.check-chip input:checked + span::before {
		content: '✓';
		font-weight: 700;
		color: var(--color-signal);
	}
	.part {
		border-color: var(--color-rule);
	}
	.part.is-flag {
		border-color: color-mix(in oklab, var(--color-warn) 45%, transparent);
		box-shadow: inset 3px 0 0 var(--color-warn);
	}
	.flag-toggle {
		color: var(--color-print-2);
	}
	.part.is-flag .flag-toggle {
		color: var(--color-warn);
		background: #fdf1f0;
	}
	.tab-on {
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 0 0 0 1px var(--color-signal);
	}
</style>
