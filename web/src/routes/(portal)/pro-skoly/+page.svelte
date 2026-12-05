<script lang="ts">
	import { tick } from 'svelte';
	import { page } from '$app/state';
	import { teacherTips } from '$lib/content/real';
	import { common, schools as t } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { h2 } from '$lib/ui/portal/classes';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import PageHead from '$lib/ui/portal/PageHead.svelte';

	const lines = [common.help.police, common.help.linka, common.help.bilyKruh];
	// Verified Policie ČR advice for a pupil who turns out to be a victim.
	const victimTip = teacherTips.find((tip) => tip.text.includes('OSPOD'));
	// The printed letter points to this page by address instead of repeating the data terms.
	const termsAddress = $derived(`${page.url.host}/pro-skoly`);

	// Each sheet has its own print button; only the chosen one is printed.
	let printTarget = $state<'letter' | 'guide'>('letter');
	async function printSheet(target: 'letter' | 'guide') {
		printTarget = target;
		await tick();
		window.print();
	}
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<PageHead title={t.h1} center class="print:hidden">
	<nav class="mt-4" aria-label={t.tocLabel}>
		<ul class="flex flex-wrap justify-center gap-3">
			{#each t.toc as item (item.id)}
				<li>
					<a href="#{item.id}" class="pbtn pbtn-outline">
						<Icon name="chevron-down" size={18} />{item.label}
					</a>
				</li>
			{/each}
		</ul>
	</nav>
</PageHead>

<section
	id="dopis"
	class="mx-auto max-w-7xl scroll-mt-24 px-5 py-12 md:px-8 md:py-16 {printTarget === 'letter'
		? ''
		: 'print:hidden'}"
	aria-labelledby="dopis-h"
>
	<div class="grid gap-5">
		<div class="text-center print:hidden">
			<h2 id="dopis-h" class={h2}>
				{t.letter.title}
			</h2>
			<p class="mx-auto mt-2 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.letter.hint)}</p>
			<button class="pbtn mt-5" onclick={() => printSheet('letter')}>
				<Icon name="printer" size={18} />{t.letter.print}
			</button>
		</div>

		<article
			class="sheet card mx-auto w-full max-w-3xl px-6 py-8 text-[15.5px] leading-relaxed sm:px-10 sm:py-10 print:max-w-none print:border-0 print:p-0 print:shadow-none"
		>
			<header class="flex flex-wrap items-start justify-between gap-4 border-b border-rule pb-5">
				<Logo tone="paper" class="text-xl" />
				<p class="text-[13px] leading-snug text-print-3">{t.letter.subtitle}</p>
			</header>

			<p class="mt-8">{t.letter.greeting}</p>
			<p class="mt-4">
				<span class="blank">{t.letter.blanks.date}</span>
				<span class="blank">{t.letter.blanks.klass}</span>
				{nbsp(t.letter.paragraphs[0])}
			</p>
			<p class="mt-4">{nbsp(t.letter.paragraphs[1])}</p>
			<p class="mt-4">{nbsp(t.letter.dataNote(termsAddress))}</p>
			<p class="mt-4">{nbsp(t.letter.paragraphs[2])}</p>

			<h3 class="mt-8 font-semibold">{nbsp(t.letter.talk.title)}</h3>
			<ul class="mt-2 list-disc space-y-1.5 pl-5 marker:text-print-3">
				{#each t.letter.talk.items as it (it)}
					<li>{nbsp(it)}</li>
				{/each}
			</ul>

			<h3 class="mt-8 font-semibold">{t.letter.helpTitle}</h3>
			<ul class="mt-3 grid gap-3 sm:grid-cols-3">
				{#each lines as h (h.number)}
					<li class="border-l-2 border-rule pl-3">
						<span class="num block text-lg font-semibold">{h.number}</span>
						<span class="block text-[13px] leading-snug text-print-2">
							{h.label}{#if 'note' in h}, {h.note}{/if}
						</span>
					</li>
				{/each}
			</ul>

			<footer class="mt-12 text-[14px]">
				<p>{t.letter.closing}</p>
				<div class="mt-10 grid grid-cols-2 items-end gap-8">
					<span></span>
					<div>
						<span class="block h-px w-full bg-print-2"></span>
						<p class="mt-1 text-print-3">{t.letter.signature}</p>
					</div>
				</div>
			</footer>
		</article>
	</div>
</section>

<section
	id="navod"
	class="scroll-mt-24 border-y border-rule bg-paper-2 print:border-0 print:bg-transparent {printTarget ===
	'guide'
		? ''
		: 'print:hidden'}"
	aria-labelledby="navod-h"
>
	<div class="mx-auto grid max-w-7xl gap-5 px-5 py-12 md:px-8 md:py-16 print:p-0">
		<div class="text-center print:hidden">
			<h2 id="navod-h" class={h2}>
				{t.guide.title}
			</h2>
			<p class="mx-auto mt-2 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.guide.hint)}</p>
			<button class="pbtn mt-5" onclick={() => printSheet('guide')}>
				<Icon name="printer" size={18} />{t.guide.print}
			</button>
		</div>

		<article
			class="method card mx-auto w-full max-w-4xl min-w-0 px-6 py-8 text-[15px] leading-relaxed sm:px-10 sm:py-10 print:max-w-none print:border-0 print:p-0 print:shadow-none"
		>
			<header class="flex flex-wrap items-start justify-between gap-4 border-b border-rule pb-4">
				<Logo tone="paper" class="text-xl" />
				<p class="text-[13px] leading-snug text-print-3">{t.guide.subtitle}</p>
			</header>

			<dl class="mt-5 grid gap-x-8 gap-y-2 sm:grid-cols-2 print:mt-3 print:grid-cols-2 print:gap-y-1">
				{#each t.guide.meta as m (m.k)}
					<div>
						<dt class="text-[13px] text-print-3">{m.k}</dt>
						<dd>{nbsp(m.v)}</dd>
					</div>
				{/each}
			</dl>

			<h3 class="mt-6 font-semibold">{t.guide.goals.title}</h3>
			<p class="mt-1">{t.guide.goals.lead}</p>
			<ul class="mt-1 list-disc space-y-1 pl-5 marker:text-print-3">
				{#each t.guide.goals.items as it (it)}
					<li>{nbsp(it)}</li>
				{/each}
			</ul>

			<h3 class="mt-6 font-semibold">{t.guide.plan.title}</h3>
			<div class="mt-2 overflow-x-auto">
				<table class="w-full min-w-[34rem] border-collapse text-left align-top">
					<thead>
						<tr class="border-b border-rule text-[13px] text-print-3">
							<th scope="col" class="w-24 py-1.5 pr-3 font-medium print:w-16">{t.guide.plan.head.time}</th>
							<th scope="col" class="py-1.5 pr-4 font-medium">{t.guide.plan.head.what}</th>
							<th scope="col" class="py-1.5 font-medium">{t.guide.plan.head.you}</th>
						</tr>
					</thead>
					<tbody class="divide-y divide-rule">
						{#each t.guide.plan.rows as r (r.time)}
							<tr class="align-top">
								<th scope="row" class="num py-2 pr-3 font-semibold whitespace-nowrap">{r.time}</th>
								<td class="py-2 pr-4 text-print-2">{nbsp(r.what)}</td>
								<td class="py-2">{nbsp(r.you)}</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>

			<div class="mt-6 grid gap-6 md:grid-cols-2 print:mt-3 print:grid-cols-2 print:gap-8">
				<div>
					<h3 class="font-semibold">{t.guide.questions.title}</h3>
					<ol class="mt-1 list-decimal space-y-1 pl-5 marker:text-print-3">
						{#each t.guide.questions.items as it (it)}
							<li>{nbsp(it)}</li>
						{/each}
					</ol>
					<p class="mt-2 text-[13.5px] leading-snug text-print-2">{nbsp(t.guide.questions.answer)}</p>
				</div>
				<div>
					<h3 class="font-semibold">{t.guide.rules.title}</h3>
					<ul class="mt-1 list-disc space-y-1 pl-5 marker:text-print-3">
						{#each t.guide.rules.items as it (it)}
							<li>{nbsp(it)}</li>
						{/each}
					</ul>
					<h3 class="mt-4 font-semibold">{t.guide.disclosure.title}</h3>
					<p class="mt-1">{nbsp(t.guide.disclosure.text)}</p>
					{#if victimTip}
						<p class="mt-1">{nbsp(victimTip.text)}</p>
						<a
							href={victimTip.source.url}
							target="_blank"
							rel="noopener noreferrer"
							class="plink mt-1 inline-flex min-h-11 items-center gap-1 text-[13px] md:min-h-0 print:hidden"
						>
							{victimTip.source.name}
							<Icon name="external" size={13} />
						</a>
					{/if}
				</div>
			</div>

			<h3 class="mt-6 font-semibold">{t.guide.after.title}</h3>
			<ul class="mt-1 list-disc gap-x-8 space-y-1 pl-5 marker:text-print-3 print:columns-2 [&>li]:break-inside-avoid">
				{#each t.guide.after.items as it (it)}
					<li>{nbsp(it)}</li>
				{/each}
			</ul>
			<p class="mt-3 border-l-2 border-l-signal pl-3 font-medium">{nbsp(t.guide.after.grading)}</p>
		</article>
	</div>
</section>

<section
	id="zpracovani"
	class="mx-auto max-w-7xl scroll-mt-24 px-5 pt-12 md:px-8 md:pt-16 print:hidden"
	aria-labelledby="zpracovani-h"
>
	<div class="grid gap-5">
		<div class="text-center">
			<h2 id="zpracovani-h" class={h2}>
				{t.terms.title}
			</h2>
			<p class="mt-2 text-[16px] leading-relaxed text-print-2">{nbsp(t.terms.intro)}</p>
		</div>
		<div>
			<dl class="card divide-y divide-rule">
				{#each t.terms.rows as r (r.k)}
					<div class="grid gap-1 px-5 py-4 sm:grid-cols-[11rem_1fr] sm:gap-6">
						<dt class="font-semibold">{r.k}</dt>
						<dd class="text-[15.5px] leading-relaxed text-print-2">{nbsp(r.v)}</dd>
					</div>
				{/each}
			</dl>
			<p class="mt-4 text-sm text-print-3">{nbsp(t.terms.note)}</p>
		</div>
	</div>
</section>

<style>
	.blank {
		display: inline-block;
		min-width: 6.5rem;
		margin-right: 0.5rem;
		border-bottom: 1px solid var(--color-print-2);
		color: var(--color-print-3);
		font-size: 0.8em;
		line-height: 1.6;
		vertical-align: baseline;
	}
	@media (min-width: 640px) {
		.blank {
			min-width: 9rem;
		}
	}
	@media print {
		.sheet {
			font-size: 11.5pt;
		}
		@page {
			size: A4;
			margin: 12mm 14mm;
		}
		.method {
			font-size: 8.5pt;
			line-height: 1.35;
		}
		.method table {
			min-width: 0;
		}
		.method :global(:is(td, th)) {
			padding-top: 0.25rem;
			padding-bottom: 0.25rem;
		}
		.method :global(:is(p, dt, dd, th, td, li)) {
			font-size: inherit;
		}
		.method :global(h3) {
			margin-top: 0.75rem;
		}
		.method :global(li + li) {
			margin-top: 0.1rem;
		}
	}
</style>
