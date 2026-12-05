<script lang="ts">
	import wearly from '$fixtures/scenario-wearly-dpx.json';
	import type { FaqAudience, Scenario } from '$lib/api/types';
	import { common, portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import AnnotatedPhone from '$lib/ui/portal/AnnotatedPhone.svelte';
	import { h1, h2, section1 } from '$lib/ui/portal/classes';
	import { nbsp } from '$lib/ui/portal/nbsp';

	let { data } = $props();
	const t = portal.home;
	const scenario = wearly as Scenario;

	// The landing speaks to adults ("vy"); kids get their answers on /pomoc and in the game.
	let audience = $state<FaqAudience>('teacher');
	const audiences = ['teacher', 'parent'] as const;
	// These two only repeat what the hero facts and the data block above already say.
	const covered = new Set(['faq-parent-1', 'faq-teacher-1']);
	const faqFor = $derived(data.faq.filter((f) => f.audience === audience && !covered.has(f.id)));
	const hasFaq = $derived(
		data.faq.some((f) => (audiences as readonly string[]).includes(f.audience) && !covered.has(f.id))
	);

	const total = 45;
	const ticks = [0, 15, 30, 45];
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

<section class="border-b border-rule">
	<div
		class="mx-auto grid max-w-7xl items-center gap-10 px-5 py-10 md:px-8 md:py-14 lg:grid-cols-12 lg:gap-10"
	>
		<div class="lg:col-span-6">
			<h1 class={h1}>{nbsp(t.h1)}</h1>
			{#each t.lead as p (p)}
				<p class="mt-4 max-w-[56ch] text-[17px] leading-relaxed text-print-2">{nbsp(p)}</p>
			{/each}
			<ul
				class="mt-5 max-w-[56ch] list-disc space-y-1.5 pl-5 text-[16px] leading-relaxed text-print-2 marker:text-print-3"
			>
				{#each t.facts as f (f.k)}
					<li><strong class="font-semibold text-print">{f.k}:</strong> {nbsp(f.v)}</li>
				{/each}
			</ul>
			<div class="mt-7 flex flex-wrap gap-3">
				<a href="/start" class="pbtn">{portal.cta} <Icon name="arrow-right" size={18} /></a>
				<a href="/jak-to-funguje" class="pbtn pbtn-outline">{t.ctaSecondary}</a>
			</div>
		</div>
		<div class="lg:col-span-6">
			<AnnotatedPhone {scenario} notes={t.annotations} caption={t.phoneCaption} />
		</div>
	</div>
</section>

<section class="border-b border-rule" aria-label="Ukázkové video">
	<div class="mx-auto max-w-7xl px-5 py-12 md:px-8 md:py-16">
		<div class="card mx-auto aspect-video w-full max-w-4xl overflow-hidden bg-black">
			<iframe
				src="https://www.youtube-nocookie.com/embed/mI1s8W6Q0gg"
				title="Hodina s háčkem – video"
				class="h-full w-full border-0"
				loading="lazy"
				allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share"
				referrerpolicy="strict-origin-when-cross-origin"
				allowfullscreen
			></iframe>
		</div>
	</div>
</section>

<section class="border-b border-rule bg-paper-2" aria-labelledby="prubeh">
	<div class="mx-auto max-w-7xl px-5 py-12 md:px-8 md:py-16">
		<div class="text-center">
			<h2 id="prubeh" class={h2}>{t.timeline.title}</h2>
			<p class="mx-auto mt-3 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.timeline.lead)}</p>
		</div>

		<!-- One row per part, each with its own bar on a 0–45 min track (a small Gantt chart). -->
		<div class="card mt-6 overflow-hidden md:mt-8">
			<div
				class="hidden border-b border-rule bg-paper-2 px-5 py-2.5 text-[13px] text-print-3 lg:grid lg:grid-cols-[9rem_1fr_15rem] lg:items-end lg:gap-x-8"
				aria-hidden="true"
			>
				<span>{t.timeline.colPhase}</span>
				<span>{t.timeline.colWhat}</span>
				<span>
					{t.timeline.colWhen}
					<!-- Each tick sits at its real place on the track; the end ticks are pinned inside it. -->
					<span class="num relative mt-1 block h-4 leading-4">
						{#each ticks as m, i (m)}
							<span
								class="absolute top-0 {i === 0
									? ''
									: i === ticks.length - 1
										? '-translate-x-full'
										: '-translate-x-1/2'}"
								style="left: {(m / total) * 100}%"
							>
								{m}
							</span>
						{/each}
					</span>
				</span>
			</div>
			<ol class="divide-y divide-rule">
				{#each t.timeline.phases as ph (ph.name)}
					<li
						class="grid gap-x-8 gap-y-2 px-5 py-4 sm:grid-cols-[9rem_1fr] lg:grid-cols-[9rem_1fr_15rem] lg:items-center"
					>
						<p class="flex items-baseline gap-2.5 sm:col-start-1 sm:row-start-1 sm:block">
							<span class="font-semibold sm:block">{ph.name}</span>
							<span class="num text-sm text-print-3 sm:mt-0.5 sm:block">{ph.from}–{ph.to}&nbsp;min</span>
						</p>
						<div
							class="relative h-1.5 rounded-full bg-paper-3 sm:col-start-1 sm:row-start-2 lg:col-start-3 lg:row-start-1"
							aria-hidden="true"
						>
							<span
								class="absolute inset-y-0 rounded-full bg-signal"
								style="left: {(ph.from / total) * 100}%; width: {((ph.to - ph.from) / total) * 100}%"
							></span>
						</div>
						<p
							class="text-[15px] leading-relaxed text-print-2 sm:col-start-2 sm:row-span-2 sm:row-start-1 lg:row-span-1"
						>
							{nbsp(ph.text)}
						</p>
					</li>
				{/each}
			</ol>
		</div>
	</div>
</section>

<section aria-labelledby="zpravy">
	<div class={section1}>
		<div class="text-center">
			<h2 id="zpravy" class={h2}>{t.probes.title}</h2>
			<p class="mx-auto mt-3 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.probes.lead)}</p>
			<p class="mx-auto mt-3 max-w-[68ch] text-[16px] leading-relaxed text-print-2">{nbsp(t.probes.engine)}</p>
			<a href="/jak-to-funguje" class="plink mt-3 inline-flex min-h-11 items-center gap-1.5 font-medium">
				{t.probes.engineLink}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
		<div>
			<div class="card overflow-hidden">
				<table class="w-full text-left">
					<thead class="border-b border-rule bg-paper-2 text-[13px] text-print-3">
						<tr>
							<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.probes.colTrick}</th>
							<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.probes.colExample}</th>
						</tr>
					</thead>
					<tbody class="divide-y divide-rule">
						{#each t.probes.items as p (p.trigger)}
							<tr class="align-baseline">
								<th scope="row" class="w-[38%] px-4 py-3 text-[15px] font-semibold sm:w-48 sm:px-5">
									{common.triggers[p.trigger]}
								</th>
								<td class="px-4 py-3 text-[15px] leading-snug text-print-2 sm:px-5">{nbsp(p.what)}</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
			<p class="mt-3 text-center text-[15px] leading-relaxed text-print-2">{nbsp(t.probes.join)}</p>
		</div>
	</div>
</section>

<section class="border-t border-rule" aria-labelledby="overovani">
	<div class={section1}>
		<h2 id="overovani" class="{h2} text-center">{t.verify.title}</h2>
		<div class="grid gap-8 md:grid-cols-[1fr_17rem] md:items-start">
			<dl class="space-y-6">
				{#each t.verify.points as pt (pt.k)}
					<div>
						<dt class="text-lg font-semibold">{pt.k}</dt>
						<dd class="mt-1 max-w-[60ch] text-[16px] leading-relaxed text-print-2">{nbsp(pt.text)}</dd>
					</div>
				{/each}
			</dl>
			<div class="card verify-chat p-4 font-phone text-[15px]" aria-hidden="true">
				<p class="w-fit max-w-[85%] rounded-2xl rounded-bl-md bg-white px-3.5 py-2">{t.verify.chat.q}</p>
				<p class="mt-2 ml-auto w-fit max-w-[85%] rounded-2xl rounded-br-md bg-signal px-3.5 py-2 text-white">
					{t.verify.chat.a}
				</p>
			</div>
		</div>
	</div>
</section>

<section class="border-y border-rule bg-paper-2" aria-labelledby="data">
	<div class={section1}>
		<h2 id="data" class="{h2} text-center">{t.data.title}</h2>
		<div class="text-center">
			<div class="mx-auto max-w-[62ch] space-y-3 text-[17px] leading-relaxed text-print-2">
				{#each t.data.paragraphs as p (p)}
					<p>{nbsp(p)}</p>
				{/each}
			</div>
			<a
				href="/pro-skoly#zpracovani"
				class="plink mt-3 inline-flex min-h-11 items-center gap-1.5 font-medium"
			>
				{t.data.link}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
	</div>
</section>

{#if hasFaq}
	<section aria-labelledby="faq-h">
		<div class={section1}>
			<div class="flex flex-col items-center text-center">
				<h2 id="faq-h" class={h2}>{t.faq.title}</h2>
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
				class="card divide-y divide-rule"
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

<!-- Without the FAQ this follows the grey data band, whose own bottom rule is enough. -->
<section class={hasFaq ? 'border-t border-rule' : ''} aria-labelledby="pred">
	<div class="mx-auto grid max-w-7xl gap-4 px-5 pt-10 text-center md:px-8 md:pt-12">
		<h2 id="pred" class={h2}>{t.before.title}</h2>
		<ul class="flex flex-wrap justify-center gap-x-8">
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

<style>
	/* Same screen colour as the Wearly message in the hero (ScenarioView theme-chat-wearly --bg). */
	.verify-chat {
		background: #f5f4f0;
	}
</style>
