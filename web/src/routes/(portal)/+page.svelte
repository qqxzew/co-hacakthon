<script lang="ts">
	import wearly from '$fixtures/scenario-wearly-dpx.json';
	import type { FaqAudience, Scenario } from '$lib/api/types';
	import { portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import AnnotatedPhone from '$lib/ui/portal/AnnotatedPhone.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';

	let { data } = $props();
	const t = portal.home;
	const scenario = wearly as Scenario;

	let audience = $state<FaqAudience>('teacher');
	const audiences: FaqAudience[] = ['teacher', 'parent', 'student'];
	const faqFor = $derived(data.faq.filter((f) => f.audience === audience));

	const total = 45;
	const ticks = [0, 5, 10, 15, 20, 25, 30, 35, 40, 45];
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="border-b border-rule">
	<div
		class="mx-auto grid max-w-7xl items-start gap-12 px-5 py-10 md:px-8 md:py-16 lg:grid-cols-12 lg:gap-10"
	>
		<div class="lg:col-span-6 lg:pt-2">
			<h1 class="text-[2rem] leading-[1.15] font-semibold tracking-[-0.015em] text-balance md:text-[2.5rem]">
				{nbsp(t.h1)}
			</h1>
			{#each t.lead as p (p)}
				<p class="mt-4 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{nbsp(p)}</p>
			{/each}
			<div class="mt-7 flex flex-wrap gap-3">
				<a href="/start" class="pbtn">{portal.cta} <Icon name="arrow-right" size={18} /></a>
				<a href="/jak-to-funguje" class="pbtn pbtn-outline">{t.ctaSecondary}</a>
			</div>
			<dl class="mt-10 grid overflow-hidden rounded-lg border border-rule sm:grid-cols-[auto_1fr]">
				{#each t.facts as f, i (f.k)}
					<div class="px-4 py-3 {i > 0 ? 'border-t border-rule sm:border-t-0 sm:border-l' : ''}">
						<dt class="text-[13px] text-print-3">{f.k}</dt>
						<dd class="mt-0.5 text-[15px] leading-snug font-medium">{nbsp(f.v)}</dd>
					</div>
				{/each}
			</dl>
		</div>
		<div class="lg:col-span-6">
			<AnnotatedPhone {scenario} notes={t.annotations} caption={t.phoneCaption} />
		</div>
	</div>
</section>

<section class="border-b border-rule bg-paper-2" aria-labelledby="prubeh">
	<div class="mx-auto max-w-7xl px-5 py-12 md:px-8 md:py-16">
		<h2 id="prubeh" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]">
			{t.timeline.title}
		</h2>
		<p class="mt-2 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.timeline.lead)}</p>

		<div class="card mt-8 overflow-hidden">
			<div class="hidden border-b border-rule px-5 pt-5 pb-2 md:block" aria-hidden="true">
				<div class="flex h-9 overflow-hidden rounded border border-rule text-[13px] font-medium">
					{#each t.timeline.phases as ph, i (ph.name)}
						{@const len = ph.to - ph.from}
						<div
							class="flex items-center truncate {len >= 5 ? 'px-2' : 'num justify-center px-1'} {i > 0
								? 'border-l border-rule'
								: ''} {i === 2 ? 'bg-mark text-signal-deep' : 'bg-paper text-print-2'}"
							style="width: {(len / total) * 100}%"
							title="{ph.name} · {len} min"
						>
							{len >= 5 ? ph.name : len}
						</div>
					{/each}
				</div>
				<div class="relative mt-1.5 h-5 text-xs text-print-3">
					{#each ticks as m (m)}
						<span
							class="num absolute {m === 0 ? '' : m === total ? '-translate-x-full' : '-translate-x-1/2'}"
							style="left: {(m / total) * 100}%"
						>
							{m}
						</span>
					{/each}
				</div>
			</div>
			<ol class="divide-y divide-rule">
				{#each t.timeline.phases as ph (ph.name)}
					<li class="grid gap-x-6 gap-y-1 px-5 py-3.5 sm:grid-cols-[6.5rem_8rem_1fr] sm:items-baseline">
						<div class="flex items-baseline gap-2.5 sm:contents">
							<p class="num text-sm text-print-3">{ph.from}–{ph.to}&nbsp;min</p>
							<p class="font-semibold">{ph.name}</p>
						</div>
						<p class="text-[15px] leading-relaxed text-print-2">{nbsp(ph.text)}</p>
					</li>
				{/each}
			</ol>
		</div>
	</div>
</section>

<section class="mx-auto max-w-7xl px-5 py-12 md:px-8 md:py-16" aria-labelledby="zpravy">
	<div class="grid gap-8 lg:grid-cols-12 lg:gap-10">
		<div class="lg:col-span-4">
			<h2 id="zpravy" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]">
				{t.probes.title}
			</h2>
			<p class="mt-3 text-[16px] leading-relaxed text-print-2">{nbsp(t.probes.lead)}</p>
			<p class="mt-3 text-[16px] leading-relaxed text-print-2">{nbsp(t.probes.engine)}</p>
			<a href="/jak-to-funguje" class="plink mt-4 inline-flex min-h-11 items-center gap-1.5 font-medium">
				{t.probes.engineLink}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
		<div class="card overflow-hidden lg:col-span-8">
			<table class="w-full text-left">
				<thead class="border-b border-rule bg-paper-2 text-[13px] text-print-3">
					<tr>
						<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.probes.colTrick}</th>
						<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.probes.colExample}</th>
					</tr>
				</thead>
				<tbody class="divide-y divide-rule">
					{#each t.probes.items as p (p.trick)}
						<tr class="align-baseline">
							<th scope="row" class="w-[38%] px-4 py-3 text-[15px] font-semibold sm:w-48 sm:px-5">
								{p.trick}
							</th>
							<td class="px-4 py-3 text-[15px] leading-snug text-print-2 sm:px-5">{nbsp(p.what)}</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>
	</div>
</section>

<section class="mx-auto max-w-7xl px-5 md:px-8" aria-labelledby="overovani">
	<div class="grid gap-8 border-t border-rule py-12 md:py-16 lg:grid-cols-12 lg:gap-10">
		<h2 id="overovani" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem] lg:col-span-4">
			{t.verify.title}
		</h2>
		<div class="grid gap-8 md:grid-cols-[1fr_17rem] md:items-start lg:col-span-8">
			<dl class="space-y-6">
				{#each t.verify.points as pt (pt.k)}
					<div>
						<dt class="text-lg font-semibold">{pt.k}</dt>
						<dd class="mt-1 max-w-[60ch] text-[16px] leading-relaxed text-print-2">{nbsp(pt.text)}</dd>
					</div>
				{/each}
			</dl>
			<div class="card p-4 font-phone text-[15px]" aria-hidden="true">
				<p class="max-w-[85%] rounded-2xl rounded-bl-md bg-paper-2 px-3.5 py-2">{t.verify.chat.q}</p>
				<p class="mt-2 ml-auto max-w-[85%] rounded-2xl rounded-br-md bg-signal px-3.5 py-2 text-white">
					{t.verify.chat.a}
				</p>
			</div>
		</div>
	</div>
</section>

<section class="border-y border-rule bg-paper-2" aria-labelledby="data">
	<div class="mx-auto grid max-w-7xl gap-8 px-5 py-12 md:px-8 md:py-16 lg:grid-cols-12 lg:gap-10">
		<h2 id="data" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem] lg:col-span-4">
			{t.data.title}
		</h2>
		<div class="lg:col-span-8">
			<div class="max-w-[62ch] space-y-3 text-[17px] leading-relaxed text-print-2">
				{#each t.data.paragraphs as p (p)}
					<p>{nbsp(p)}</p>
				{/each}
			</div>
			<a
				href="/pro-skoly#zpracovani"
				class="plink mt-4 inline-flex min-h-11 items-center gap-1.5 font-medium"
			>
				{t.data.link}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
	</div>
</section>

{#if data.faq.length}
	<section class="mx-auto max-w-7xl px-5 py-12 md:px-8 md:py-16" aria-labelledby="faq-h">
		<div class="grid gap-8 lg:grid-cols-12 lg:gap-10">
			<div class="lg:col-span-4">
				<h2 id="faq-h" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]">{t.faq.title}</h2>
				<div
					class="mt-5 inline-flex rounded-md border border-rule bg-paper-2 p-1"
					role="tablist"
					aria-label={t.faq.tabsLabel}
				>
					{#each audiences as a (a)}
						<button
							role="tab"
							id="faq-tab-{a}"
							aria-selected={audience === a}
							aria-controls="faq-panel"
							class="min-h-11 rounded px-4 text-sm font-medium transition-colors {audience === a
								? 'bg-paper text-print shadow-[0_1px_2px_rgb(15_29_54/0.12)]'
								: 'text-print-2 hover:text-print'}"
							onclick={() => (audience = a)}
						>
							{t.faq[a]}
						</button>
					{/each}
				</div>
			</div>
			<div
				id="faq-panel"
				class="card divide-y divide-rule lg:col-span-8"
				role="tabpanel"
				aria-labelledby="faq-tab-{audience}"
			>
				{#each faqFor as f (f.id)}
					<details class="group">
						<summary
							class="flex min-h-14 cursor-pointer list-none items-center justify-between gap-6 px-5 py-3 text-[16px] font-semibold"
						>
							{nbsp(f.question)}
							<Icon
								name="chevron-down"
								size={18}
								class="shrink-0 text-print-3 transition-transform group-open:rotate-180"
							/>
						</summary>
						<p class="max-w-[68ch] px-5 pb-5 text-[16px] leading-relaxed whitespace-pre-line text-print-2">
							{nbsp(f.answer)}
						</p>
					</details>
				{/each}
			</div>
		</div>
	</section>
{/if}

<section class="mx-auto max-w-7xl px-5 md:px-8" aria-labelledby="pred">
	<div class="grid gap-4 border-t border-rule pt-10 md:pt-12 lg:grid-cols-12 lg:gap-10">
		<h2 id="pred" class="text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem] lg:col-span-4">
			{t.before.title}
		</h2>
		<ul class="flex flex-wrap gap-x-8 lg:col-span-8 lg:items-center">
			{#each t.before.links as l (l.href)}
				<li>
					<a href={l.href} class="plink inline-flex min-h-11 items-center gap-1.5 text-[16px] font-medium">
						{l.label}
						<Icon name="arrow-right" size={16} />
					</a>
				</li>
			{/each}
		</ul>
	</div>
</section>
