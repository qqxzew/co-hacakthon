<!--
  /kontrola: AI check of a suspicious message (text and/or screenshot) → findings (quote → trick → how
  to verify) + follow-up chat. Never says "safe". Help block first on grooming/sexting/blackmail signals.
-->
<script lang="ts">
	import { PUBLIC_API_URL } from '$app/env/public';
	import { getRestClient } from '$lib/api/rest-client';
	import type { CheckResult } from '$lib/api/types';
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';
	import Chat from '$lib/ui/check/Chat.svelte';
	import Composer from '$lib/ui/check/Composer.svelte';
	import ErrorPanel from '$lib/ui/check/ErrorPanel.svelte';
	import Findings from '$lib/ui/check/Findings.svelte';
	import HelpBlock from '$lib/ui/check/HelpBlock.svelte';
	import MarkedMessage from '$lib/ui/check/MarkedMessage.svelte';
	import Reading from '$lib/ui/check/Reading.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import { toCheckError, type CheckErrorState } from '$lib/ui/check/check';
	import { tick } from 'svelte';

	type View =
		| { kind: 'idle' }
		| { kind: 'loading'; text: string; imageUrl: string | null }
		| { kind: 'result'; result: CheckResult; sentText: string; fromImage: boolean }
		| { kind: 'error'; error: CheckErrorState };

	let text = $state('');
	let image = $state<File | null>(null);
	let view = $state<View>({ kind: 'idle' });
	let run = 0;
	let resultsEl: HTMLElement | undefined = $state();
	let topEl: HTMLElement | undefined = $state();

	const reduced = () =>
		typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;

	async function submit() {
		if (view.kind === 'loading' || (!text.trim() && !image)) return;
		const id = ++run;
		const sentText = text.trim();
		const sentImage = image;
		const imageUrl = sentImage ? URL.createObjectURL(sentImage) : null;
		view = { kind: 'loading', text: sentText, imageUrl };
		await reveal();
		try {
			const client = await getRestClient(fetch, PUBLIC_API_URL);
			const result = await client.check({ text: sentText || null, image: sentImage });
			if (id !== run) return;
			view = { kind: 'result', result, sentText, fromImage: !!sentImage && !sentText };
		} catch (err) {
			if (id !== run) return;
			view = { kind: 'error', error: toCheckError(err) };
		} finally {
			if (imageUrl) URL.revokeObjectURL(imageUrl);
		}
		await reveal();
	}

	async function reveal() {
		await tick();
		resultsEl?.scrollIntoView({ behavior: reduced() ? 'auto' : 'smooth', block: 'start' });
		resultsEl?.focus({ preventScroll: true });
	}

	function again() {
		run++;
		text = '';
		image = null;
		view = { kind: 'idle' };
		topEl?.scrollIntoView({ behavior: reduced() ? 'auto' : 'smooth' });
		tick().then(() => document.getElementById('kontrola-text')?.focus({ preventScroll: true }));
	}

	function useSample(sample: string) {
		text = sample;
		image = null;
		document.getElementById('kontrola-text')?.focus();
	}

	/** What to highlight: what the AI read (OCR + text), else what was pasted. */
	const shownText = $derived(
		view.kind === 'result' ? view.result.extractedText?.trim() || view.sentText : ''
	);
</script>

{#snippet againButton(extra: string)}
	<button type="button" class="pbtn pbtn-outline w-full {extra}" onclick={again}>
		<Icon name="refresh" size={18} />
		{check.result.again}
	</button>
{/snippet}

<svelte:head>
	<title>{check.meta.title}</title>
	<meta name="description" content={check.meta.description} />
</svelte:head>

<div bind:this={topEl} class="mx-auto max-w-7xl scroll-mt-28 px-5 pt-8 md:px-8 md:pt-10">
	<h1 class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">
		{check.hero.title}
	</h1>
	<p class="mt-3 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{nbsp(check.hero.lead)}</p>

	<div class="mt-7 grid gap-x-10 gap-y-8 lg:grid-cols-12">
		<div class="min-w-0 lg:col-span-8">
			<Composer bind:text bind:image busy={view.kind === 'loading'} onsubmit={submit} />
			<p class="mt-3 flex max-w-[68ch] gap-2 text-sm leading-relaxed text-print-2">
				<Icon name="eye" size={16} class="mt-0.5 shrink-0 text-print-3" />
				<span>
					{nbsp(check.notice.text)}
					<a href="/pro-skoly#zpracovani" class="plink whitespace-nowrap">{check.notice.link}</a>
				</span>
			</p>
		</div>

		<aside class="lg:col-span-4">
			<h2 class="text-sm font-semibold text-print-2">{check.input.samplesTitle}</h2>
			<ul class="mt-2 space-y-2">
				{#each check.input.samples as s (s.label)}
					<li>
						<button
							type="button"
							class="card flex min-h-12 w-full items-center justify-between gap-3 px-4 py-3 text-left transition-colors hover:border-signal"
							onclick={() => useSample(s.text)}
						>
							<span class="font-medium text-signal">{s.label}</span>
							<Icon name="arrow-right" size={18} class="text-print-3" />
						</button>
					</li>
				{/each}
			</ul>
		</aside>
	</div>

	<div
		bind:this={resultsEl}
		tabindex="-1"
		class="mt-12 scroll-mt-28 outline-none md:mt-14"
		aria-live="polite"
	>
		{#if view.kind === 'loading'}
			<Reading text={view.text} imageUrl={view.imageUrl} />
		{:else if view.kind === 'error'}
			<div class="lg:w-8/12">
				<ErrorPanel error={view.error} onretry={submit} />
			</div>
		{:else if view.kind === 'result'}
			{@const r = view.result}
			{@const hasFindings = r.findings.length > 0 && !r.noneFound}
			{#if r.helpAlert}
				<div class="mb-10"><HelpBlock /></div>
			{/if}

			<div class="grid gap-x-10 gap-y-10 lg:grid-cols-12">
				<div class="min-w-0 lg:col-span-8">
					<div class="flex flex-wrap items-baseline justify-between gap-x-6 gap-y-2">
						<h2 class="text-sm font-semibold text-print-2">
							{view.fromImage ? check.result.messageFromImage : check.result.messageTitle}
						</h2>
						<p class="flex items-center gap-1.5 text-[13px] font-medium text-print-3">
							<Icon name="question" size={16} />
							{check.result.disclaimer}
						</p>
					</div>
					{#if shownText}
						<div class="mt-2"><MarkedMessage text={shownText} findings={r.findings} /></div>
					{/if}

					{#if hasFindings}
						<h2 class="mt-10 text-2xl font-semibold md:text-[1.75rem]">
							{check.result.findingsTitle}
							<span class="num ml-1 font-normal text-print-3">{r.findings.length}</span>
						</h2>
						<div class="mt-4"><Findings findings={r.findings} /></div>
					{:else}
						<div class="card mt-8 border-l-4 border-l-signal p-5 md:p-6">
							<h2 class="text-2xl font-semibold">{check.result.noneTitle}</h2>
							<p class="mt-2 max-w-[62ch] text-[17px] leading-relaxed text-print-2">
								{nbsp(check.result.noneText)}
							</p>
						</div>
					{/if}
				</div>

				<aside class="lg:col-span-4">
					{#if hasFindings}
						<div class="card p-5 lg:sticky lg:top-28">
							<h2 class="text-lg font-semibold">{check.result.nextTitle}</h2>
							<ol class="mt-3 space-y-3">
								{#each check.result.next as step, i (i)}
									<li class="grid grid-cols-[1.5rem_1fr] text-[15.5px] leading-snug text-print-2">
										<span class="num font-semibold text-signal">{i + 1}.</span>{nbsp(step)}
									</li>
								{/each}
							</ol>
							<a href="/pomoc" class="plink mt-4 inline-flex items-center gap-1.5 text-[15px] font-medium">
								{check.result.helpLink}
								<Icon name="arrow-right" size={16} />
							</a>
							{@render againButton('mt-5')}
						</div>
					{:else}
						<div class="lg:sticky lg:top-28 lg:pt-7">{@render againButton('')}</div>
					{/if}
				</aside>

				<div class="min-w-0 lg:col-span-8">
					{#key r.checkId}
						<Chat context={r} />
					{/key}
				</div>
			</div>
		{/if}
	</div>
</div>
