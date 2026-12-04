<script lang="ts">
	import wearly from '$fixtures/scenario-wearly-dpx.json';
	import type { FaqAudience, Scenario } from '$lib/api/types';
	import { portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import AnnotatedPhone from '$lib/ui/portal/AnnotatedPhone.svelte';

	let { data } = $props();
	const t = portal.home;
	const scenario = wearly as Scenario;

	let audience = $state<FaqAudience>('teacher');
	const audiences: FaqAudience[] = ['teacher', 'parent', 'student'];
	const faqFor = $derived(data.faq.filter((f) => f.audience === audience));

	const total = 45;
	const ticks = [0, 5, 10, 15, 20, 25, 30, 35, 40, 45];

	function host(url: string): string {
		try {
			return new URL(url).hostname.replace(/^www\./, '');
		} catch {
			return url;
		}
	}
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.lead} />
</svelte:head>

<!-- Hero: headline left, a real scam message marked by hand on the right. -->
<section class="mx-auto max-w-7xl px-5 pt-10 pb-16 md:px-8 md:pt-16 lg:pb-24">
	<div class="grid items-start gap-12 lg:grid-cols-12 lg:gap-8">
		<div class="lg:col-span-6 lg:pt-6">
			<p class="eyebrow text-print-3">{t.eyebrow}</p>
			<h1
				class="mt-5 font-serif text-[2.6rem] leading-[1.04] font-medium tracking-[-0.015em] text-balance sm:text-6xl lg:text-[3.6rem] xl:text-[3.9rem]"
			>
				{t.h1a} <span class="mark">{t.h1mark}</span>{t.h1b}
			</h1>
			<p class="mt-7 max-w-[56ch] text-[17px] leading-relaxed text-print-2 md:text-lg">{t.lead}</p>
			<div class="mt-9 flex flex-wrap items-center gap-4">
				<a href="/start" class="pbtn text-base">{portal.cta} <Icon name="arrow-right" size={18} /></a>
				<a href="/jak-to-funguje" class="pbtn pbtn-outline text-base">{t.ctaSecondary}</a>
			</div>
			<p class="mt-5 flex items-center gap-2 text-sm text-print-3">
				<Icon name="check" size={16} class="text-signal" />
				{t.needs}
			</p>
		</div>
		<div class="lg:col-span-6">
			<AnnotatedPhone {scenario} notes={t.annotations} caption={t.phoneCaption} />
		</div>
	</div>
</section>

<!-- Timeline: a 45-minute ruler, segment widths are real minutes. -->
<section class="border-y border-rule bg-paper-2/60">
	<div class="mx-auto max-w-7xl px-5 py-16 md:px-8 md:py-20">
		<div class="flex flex-wrap items-end justify-between gap-4">
			<div>
				<p class="eyebrow text-print-3">{t.timeline.eyebrow}</p>
				<h2 class="mt-3 max-w-2xl font-serif text-3xl leading-tight md:text-[2.6rem]">{t.timeline.title}</h2>
			</div>
		</div>

		<!-- Desktop ruler -->
		<div class="mt-12 hidden md:block" aria-hidden="true">
			<div class="relative flex h-14 overflow-hidden rounded-md border-2 border-print">
				{#each t.timeline.phases as ph, i (ph.name)}
					<div
						class="seg relative flex items-center border-print px-2 text-sm font-bold"
						class:border-l-2={i > 0}
						class:quiz={ph.name === 'Kvíz'}
						class:reveal={ph.name === 'Odhalení'}
						style="width: {((ph.to - ph.from) / total) * 100}%"
					>
						<span class="truncate">{ph.to - ph.from >= 5 ? ph.name : ''}</span>
					</div>
				{/each}
			</div>
			<div class="relative mt-2 h-5 font-mono text-xs text-print-3">
				{#each ticks as m (m)}
					<span class="num absolute -translate-x-1/2" style="left: {(m / total) * 100}%">{m}′</span>
				{/each}
			</div>
		</div>

		<ol class="mt-10 grid gap-x-8 gap-y-8 sm:grid-cols-2 md:mt-8 lg:grid-cols-6">
			{#each t.timeline.phases as ph, i (ph.name)}
				<li class="relative border-l-2 border-print pl-4 md:border-l-0 md:border-t-2 md:pt-4 md:pl-0">
					<p class="num font-mono text-xs text-print-3">{ph.from}–{ph.to} min</p>
					<p class="mt-1 text-lg font-bold" class:text-signal={ph.name === 'Odhalení'}>
						<span class="mr-1 font-mono text-xs font-normal text-print-3">
							{String(i + 1).padStart(2, '0')}
						</span>
						{ph.name}
					</p>
					<p class="mt-1.5 text-[15px] leading-snug text-print-2">{ph.text}</p>
				</li>
			{/each}
		</ol>
	</div>
</section>

<!-- Under the surface: the one dark block on the page, a glimpse of the game's lake. -->
<section class="lake ripple relative overflow-hidden">
	<div class="mx-auto max-w-7xl px-5 py-20 md:px-8 md:py-28">
		<p class="eyebrow text-mute">{t.hidden.eyebrow}</p>
		<div class="mt-8 grid gap-14 lg:grid-cols-12">
			<div class="lg:col-span-4">
				<p class="flex items-end gap-4">
					<span class="wide text-[9rem] leading-[0.8] font-black text-lure">{t.hidden.count}</span>
					<span class="pb-3 text-2xl leading-tight font-bold">{t.hidden.countLabel}</span>
				</p>
				<p class="mt-8 max-w-sm text-[17px] leading-relaxed text-mute">{t.hidden.intro}</p>
			</div>
			<ul class="divide-y divide-line border-y border-line lg:col-span-8">
				{#each t.hidden.probes as p, i (p.trick)}
					<li
						class="grid grid-cols-[2.2rem_1fr] gap-x-3 py-4 sm:grid-cols-[2.2rem_11rem_1fr] sm:items-baseline"
					>
						<span class="num font-mono text-xs text-mute">{String(i + 1).padStart(2, '0')}</span>
						<span class="eyebrow text-blaze">{p.trick}</span>
						<span class="col-start-2 mt-1 font-phone text-[17px] sm:col-start-3 sm:mt-0">{p.what}</span>
					</li>
				{/each}
			</ul>
		</div>

		<figure class="mt-20 grid gap-8 lg:grid-cols-12">
			<Icon name="hook" size={56} class="text-lure lg:col-span-1" />
			<blockquote class="font-serif text-[2rem] leading-[1.15] text-balance italic md:text-5xl lg:col-span-9">
				„{t.hidden.quote}“
			</blockquote>
			<figcaption class="-mt-3 text-sm text-mute lg:col-span-9 lg:col-start-2">
				{t.hidden.quoteNote}
			</figcaption>
		</figure>

		<div
			class="mt-16 flex flex-col gap-6 border-t border-line pt-8 md:flex-row md:items-center md:justify-between"
		>
			<p class="max-w-2xl text-[17px] leading-relaxed">{t.hidden.engine}</p>
			<a href="/jak-to-funguje" class="btn btn-sm shrink-0">
				{t.hidden.engineLink}
				<Icon name="arrow-right" />
			</a>
		</div>
	</div>
</section>

<!-- What they take away: three points, three different weights. -->
<section class="mx-auto max-w-7xl px-5 py-20 md:px-8 md:py-28">
	<p class="eyebrow text-print-3">{t.verify.eyebrow}</p>
	<h2 class="mt-3 max-w-3xl font-serif text-4xl leading-tight md:text-5xl">{t.verify.title}</h2>

	<div class="mt-14 grid gap-12 lg:grid-cols-12">
		<div class="lg:col-span-6">
			<p class="flex items-baseline gap-3">
				<span class="wide text-8xl leading-none font-black">3</span>
				<span class="font-mono text-2xl">s</span>
			</p>
			<h3 class="mt-4 text-2xl font-bold">{t.verify.points[0].k}</h3>
			<p class="mt-2 max-w-md text-[17px] leading-relaxed text-print-2">{t.verify.points[0].text}</p>
		</div>

		<div class="lg:col-span-4">
			<div
				class="rounded-xl border border-rule bg-white/60 p-4 font-phone text-[15px] shadow-[4px_4px_0_0_var(--color-paper-3)]"
			>
				<p class="max-w-[80%] rounded-2xl rounded-bl-md bg-paper-2 px-3.5 py-2">Posílal jsi to?</p>
				<p class="mt-2 ml-auto max-w-[80%] rounded-2xl rounded-br-md bg-print px-3.5 py-2 text-paper">
					Ne, to nejsem já!
				</p>
				<p class="mt-3 text-center text-xs text-print-3">+ body pro oba</p>
			</div>
			<h3 class="mt-6 text-2xl font-bold">{t.verify.points[1].k}</h3>
			<p class="mt-2 text-[17px] leading-relaxed text-print-2">{t.verify.points[1].text}</p>
		</div>

		<div class="border-t-2 border-print pt-6 lg:col-span-3 lg:border-t-0 lg:border-l-2 lg:pt-0 lg:pl-8">
			<ol class="space-y-1 font-serif text-3xl">
				{#each ['Zastav', 'Zavěs', 'Zkontroluj'] as w, i (w)}
					<li><span class="mr-2 font-mono text-sm text-print-3">{i + 1}</span>{w}</li>
				{/each}
			</ol>
			<p class="mt-5 text-[15px] leading-relaxed text-print-2">{t.verify.points[2].text}</p>
		</div>
	</div>
</section>

<!-- Data: what the game needs vs. what it never does. -->
<section class="border-y border-rule bg-paper-2/60">
	<div class="mx-auto grid max-w-7xl gap-12 px-5 py-16 md:px-8 md:py-20 lg:grid-cols-12">
		<div class="lg:col-span-4">
			<p class="eyebrow text-print-3">{t.data.eyebrow}</p>
			<h2 class="mt-3 font-serif text-4xl leading-tight">{t.data.title}</h2>
		</div>
		<div class="grid gap-10 sm:grid-cols-2 lg:col-span-8">
			<div>
				<h3 class="border-b-2 border-print pb-2 font-bold">{t.data.kept.title}</h3>
				<ul class="mt-4 space-y-3">
					{#each t.data.kept.items as it (it)}
						<li class="flex gap-3 text-[16px] leading-snug">
							<Icon name="check" size={18} class="mt-0.5 shrink-0" />{it}
						</li>
					{/each}
				</ul>
				<p class="mt-5 text-sm text-print-3">{t.data.kept.note}</p>
			</div>
			<div>
				<h3 class="border-b-2 border-signal pb-2 font-bold text-signal">{t.data.never.title}</h3>
				<ul class="mt-4 space-y-3">
					{#each t.data.never.items as it (it)}
						<li class="flex gap-3 text-[16px] leading-snug">
							<Icon name="cross" size={18} class="mt-0.5 shrink-0 text-signal" />{it}
						</li>
					{/each}
				</ul>
			</div>
		</div>
	</div>
</section>

{#if data.stats.length}
	<section class="mx-auto max-w-7xl px-5 py-20 md:px-8">
		<div class="flex flex-wrap items-baseline justify-between gap-4">
			<p class="eyebrow text-print-3">{t.numbers.eyebrow}</p>
			<a href="/statistiky" class="plink text-sm font-semibold">{t.numbers.more} →</a>
		</div>
		<div class="mt-8 grid gap-10 md:grid-cols-3">
			{#each data.stats as s, i (s.id)}
				<div class:md:pt-10={i === 1} class:md:pt-4={i === 2}>
					<p class="wide num text-5xl leading-none font-black md:text-6xl">{s.value}</p>
					<p class="mt-3 max-w-xs text-[16px] leading-snug">{s.label}</p>
					<a
						href={s.sourceUrl}
						target="_blank"
						rel="noopener noreferrer"
						class="mt-3 inline-flex items-center gap-1 text-[13px] text-print-3 hover:text-signal"
					>
						{host(s.sourceUrl)}
						<Icon name="external" size={13} />
					</a>
				</div>
			{/each}
		</div>
	</section>
{/if}

{#if data.faq.length}
	<section class="mx-auto max-w-7xl px-5 pb-8 md:px-8" aria-labelledby="faq-h">
		<div class="grid gap-10 lg:grid-cols-12">
			<div class="lg:col-span-4">
				<h2 id="faq-h" class="eyebrow text-print-3">{t.faq.eyebrow}</h2>
				<div class="mt-5 inline-flex rounded-md border-2 border-print p-0.5" role="tablist">
					{#each audiences as a (a)}
						<button
							role="tab"
							aria-selected={audience === a}
							class="min-h-10 rounded-[3px] px-4 text-sm font-semibold transition-colors"
							class:bg-print={audience === a}
							class:text-paper={audience === a}
							onclick={() => (audience = a)}
						>
							{t.faq[a]}
						</button>
					{/each}
				</div>
			</div>
			<div class="divide-y divide-rule border-y border-rule lg:col-span-8" role="tabpanel">
				{#each faqFor as f (f.id)}
					<details class="group py-1">
						<summary
							class="flex min-h-14 cursor-pointer list-none items-center justify-between gap-6 py-3 text-lg font-semibold"
						>
							{f.question}
							<span
								class="grid size-8 shrink-0 place-items-center rounded-full border border-print/30 transition-transform group-open:rotate-45"
								aria-hidden="true"
							>
								<Icon name="close" size={14} class="rotate-45" />
							</span>
						</summary>
						<p class="max-w-[68ch] pb-5 text-[16px] leading-relaxed whitespace-pre-line text-print-2">
							{f.answer}
						</p>
					</details>
				{/each}
			</div>
		</div>
	</section>
{/if}

<section class="mx-auto mt-16 max-w-7xl px-5 md:px-8">
	<div class="relative overflow-hidden rounded-xl bg-mark px-6 py-12 md:px-14 md:py-16">
		<div class="relative grid items-end gap-8 md:grid-cols-[1fr_auto]">
			<div>
				<h2 class="font-serif text-4xl leading-tight md:text-5xl">{t.closing.title}</h2>
				<p class="mt-3 max-w-xl text-[17px] text-print-2">{t.closing.text}</p>
			</div>
			<div class="flex flex-wrap gap-4">
				<a href="/start" class="pbtn !shadow-[3px_3px_0_0_var(--color-print)]">
					{portal.cta}
					<Icon name="arrow-right" />
				</a>
				<a href="/pro-skoly" class="pbtn pbtn-outline">{t.closing.secondary}</a>
			</div>
		</div>
		<Icon
			name="hook"
			size={220}
			class="pointer-events-none absolute -top-10 -right-8 text-print/[0.07] md:right-6"
		/>
	</div>
</section>

<style>
	.seg {
		background: var(--color-paper);
	}
	.seg.quiz {
		background: var(--color-ink);
		color: var(--color-lure);
	}
	.seg.reveal {
		background: var(--color-mark);
	}
</style>
