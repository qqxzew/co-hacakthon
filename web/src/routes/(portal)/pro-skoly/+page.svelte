<script lang="ts">
	import { common, schools as t } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	const lines = [common.help.police, common.help.linka, common.help.bilyKruh];
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-10 pb-6 md:px-8 md:pt-16 print:hidden">
	<p class="eyebrow text-print-3">{t.eyebrow}</p>
	<h1 class="mt-4 max-w-3xl font-serif text-[2.4rem] leading-[1.06] font-medium md:text-6xl">{t.h1}</h1>
	<nav class="mt-8 flex flex-wrap gap-x-8 gap-y-2 border-y border-rule py-4" aria-label="Obsah stránky">
		{#each t.toc as item, i (item.id)}
			<a href="#{item.id}" class="flex min-h-10 items-center gap-2 font-semibold hover:text-signal">
				<span class="num font-mono text-xs text-print-3">{String(i + 1).padStart(2, '0')}</span>{item.label}
			</a>
		{/each}
	</nav>
</section>

<!-- Letter: looks like the sheet it prints to. -->
<section id="dopis" class="mx-auto max-w-7xl scroll-mt-28 px-5 py-12 md:px-8">
	<div class="grid gap-10 lg:grid-cols-12">
		<div class="lg:col-span-4 print:hidden">
			<p class="eyebrow text-print-3">{t.letter.eyebrow}</p>
			<h2 class="mt-3 font-serif text-4xl">{t.letter.title}</h2>
			<p class="mt-4 max-w-sm text-[15px] leading-relaxed text-print-2">{t.letter.hint}</p>
			<button class="pbtn mt-6" onclick={() => window.print()}>
				<Icon name="printer" size={18} />{t.letter.print}
			</button>
		</div>

		<article
			class="sheet relative bg-white px-7 py-9 text-[15.5px] leading-relaxed shadow-[6px_6px_0_0_var(--color-paper-3)] sm:px-12 sm:py-12 lg:col-span-8 print:col-span-12 print:px-0 print:py-0 print:shadow-none"
		>
			<header class="flex items-start justify-between gap-6 border-b-2 border-print pb-5">
				<Logo tone="paper" class="text-2xl" />
				<p class="text-right text-[13px] leading-snug text-print-3">
					{common.brand}<br />preventivní hodina, 13–15 let
				</p>
			</header>

			<p class="mt-8">{t.letter.greeting}</p>
			<p class="mt-4">
				<span class="blank">{t.letter.blanks.date}</span>
				<span class="blank">{t.letter.blanks.klass}</span>
				{t.letter.paragraphs[0]}
			</p>
			{#each t.letter.paragraphs.slice(1) as p (p)}
				<p class="mt-4">{p}</p>
			{/each}

			<h3 class="mt-8 font-bold">{t.letter.talk.title}</h3>
			<ul class="mt-2 space-y-2">
				{#each t.letter.talk.items as it (it)}
					<li class="flex gap-3"><span aria-hidden="true">–</span>{it}</li>
				{/each}
			</ul>

			<h3 class="mt-8 font-bold">{t.letter.helpTitle}</h3>
			<ul class="mt-2 grid gap-3 sm:grid-cols-3">
				{#each lines as h (h.number)}
					<li class="border-l-2 border-print pl-3">
						<span class="num block font-mono text-lg font-semibold">{h.number}</span>
						<span class="block text-[13px] leading-snug">
							{h.label}{#if 'note' in h}, {h.note}{/if}
						</span>
					</li>
				{/each}
			</ul>

			<footer class="mt-12 grid grid-cols-2 gap-8 text-[14px]">
				<p>{t.letter.closing}<br /><span class="blank mt-6 block w-full"></span></p>
				<p class="self-end text-print-3"><span class="blank block w-full"></span>{t.letter.signature}</p>
			</footer>
		</article>
	</div>
</section>

<section id="navod" class="scroll-mt-28 border-y border-rule bg-paper-2/60 print:hidden">
	<div class="mx-auto max-w-7xl px-5 py-16 md:px-8 md:py-20">
		<p class="eyebrow text-print-3">{t.guide.eyebrow}</p>
		<h2 class="mt-3 font-serif text-4xl md:text-5xl">{t.guide.title}</h2>
		<ol class="mt-10 grid gap-x-12 gap-y-10 md:grid-cols-2 lg:grid-cols-3">
			{#each t.guide.steps as s, i (s.t)}
				<li class="relative">
					<span class="wide num block text-5xl leading-none font-black text-print/15">{i + 1}</span>
					<h3 class="mt-2 text-lg font-bold">{s.t}</h3>
					<p class="mt-2 text-[15.5px] leading-relaxed text-print-2">{s.d}</p>
				</li>
			{/each}
		</ol>
		<p class="mt-12 max-w-3xl border-l-4 border-mark bg-paper pl-5 py-4 pr-5 text-[16px] leading-relaxed">
			{t.guide.note}
		</p>
	</div>
</section>

<section id="zpracovani" class="mx-auto max-w-7xl scroll-mt-28 px-5 py-16 md:px-8 md:py-20 print:hidden">
	<div class="grid gap-10 lg:grid-cols-12">
		<div class="lg:col-span-4">
			<p class="eyebrow text-print-3">{t.terms.eyebrow}</p>
			<h2 class="mt-3 font-serif text-4xl">{t.terms.title}</h2>
			<p class="mt-4 max-w-sm text-[16px] leading-relaxed text-print-2">{t.terms.intro}</p>
		</div>
		<div class="lg:col-span-8">
			<dl class="divide-y divide-rule border-y-2 border-print">
				{#each t.terms.rows as r (r.k)}
					<div class="grid gap-1 py-4 sm:grid-cols-[12rem_1fr] sm:gap-6">
						<dt class="font-bold">{r.k}</dt>
						<dd class="text-[16px] leading-relaxed text-print-2">{r.v}</dd>
					</div>
				{/each}
			</dl>
			<p class="mt-5 text-sm text-print-3">{t.terms.note}</p>
		</div>
	</div>
</section>

<style>
	.blank {
		display: inline-block;
		min-width: 9rem;
		margin-right: 0.5rem;
		border-bottom: 1.5px solid var(--color-print);
		color: var(--color-print-3);
		font-size: 0.8em;
		line-height: 1.6;
		vertical-align: baseline;
	}
	@media print {
		.sheet {
			font-size: 11.5pt;
		}
	}
</style>
