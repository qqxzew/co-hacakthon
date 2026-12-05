<script lang="ts">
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
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<PageHead title={t.h1} class="print:hidden">
	<nav class="mt-4" aria-label={t.tocLabel}>
		<ul class="flex flex-wrap gap-x-6">
			{#each t.toc as item (item.id)}
				<li>
					<a href="#{item.id}" class="plink inline-flex min-h-11 items-center text-[16px] font-medium">
						{item.label}
					</a>
				</li>
			{/each}
		</ul>
	</nav>
</PageHead>

<section
	id="dopis"
	class="mx-auto max-w-7xl scroll-mt-24 px-5 py-12 md:px-8 md:py-16"
	aria-labelledby="dopis-h"
>
	<div class="grid gap-5 lg:grid-cols-12 lg:gap-10">
		<div class="lg:sticky lg:top-24 lg:col-span-4 lg:self-start print:hidden">
			<h2 id="dopis-h" class={h2}>
				{t.letter.title}
			</h2>
			<p class="mt-2 text-[16px] leading-relaxed text-print-2">{nbsp(t.letter.hint)}</p>
			<button class="pbtn mt-5" onclick={() => window.print()}>
				<Icon name="printer" size={18} />{t.letter.print}
			</button>
		</div>

		<article
			class="sheet card px-6 py-8 text-[15.5px] leading-relaxed sm:px-10 sm:py-10 lg:col-span-8 print:col-span-12 print:border-0 print:p-0 print:shadow-none"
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
	class="scroll-mt-24 border-y border-rule bg-paper-2 print:hidden"
	aria-labelledby="navod-h"
>
	<div class="mx-auto grid max-w-7xl gap-5 px-5 py-12 md:px-8 md:py-16 lg:grid-cols-12 lg:gap-10">
		<h2 id="navod-h" class="{h2} lg:col-span-4">
			{t.guide.title}
		</h2>
		<div class="space-y-6 lg:col-span-8">
			<ol class="card divide-y divide-rule">
				{#each t.guide.steps as s, i (s.t)}
					<li class="grid grid-cols-[2rem_1fr] gap-x-2 px-5 py-4">
						<span class="num pt-px font-semibold text-print-3">{i + 1}.</span>
						<div>
							<h3 class="font-semibold">{nbsp(s.t)}</h3>
							<p class="mt-1 max-w-[68ch] text-[15.5px] leading-relaxed text-print-2">{nbsp(s.d)}</p>
						</div>
					</li>
				{/each}
			</ol>

			<div class="card border-l-4 border-l-signal p-5">
				<h3 class="font-semibold">{t.guide.disclosure.title}</h3>
				<p class="mt-1 max-w-[68ch] text-[15.5px] leading-relaxed text-print-2">
					{nbsp(t.guide.disclosure.text)}
				</p>
				{#if victimTip}
					<p class="mt-2 max-w-[68ch] text-[15.5px] leading-relaxed text-print-2">{nbsp(victimTip.text)}</p>
					<a
						href={victimTip.source.url}
						target="_blank"
						rel="noopener noreferrer"
						class="plink mt-2 inline-flex min-h-11 items-center gap-1 text-[13px] md:min-h-0"
					>
						{victimTip.source.name}
						<Icon name="external" size={13} />
					</a>
				{/if}
			</div>
		</div>
	</div>
</section>

<section
	id="zpracovani"
	class="mx-auto max-w-7xl scroll-mt-24 px-5 pt-12 md:px-8 md:pt-16 print:hidden"
	aria-labelledby="zpracovani-h"
>
	<div class="grid gap-5 lg:grid-cols-12 lg:gap-10">
		<div class="lg:col-span-4">
			<h2 id="zpracovani-h" class={h2}>
				{t.terms.title}
			</h2>
			<p class="mt-2 text-[16px] leading-relaxed text-print-2">{nbsp(t.terms.intro)}</p>
		</div>
		<div class="lg:col-span-8">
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
	}
</style>
