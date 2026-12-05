<!--
  /jak-to-funguje: lesson flow, hidden probes, the engine, a live simulation of it, data and the AI Act.
  For teachers and the jury. Sections follow the portal pattern: heading in 4 columns, content in 8.
-->
<script lang="ts">
	import { sim as t } from '$lib/i18n/cs/sim';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import SimLab from '$lib/ui/sim/SimLab.svelte';

	const sectionH = 'text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]';
	const section = 'scroll-mt-24 border-t border-rule py-12 md:py-16';
	const grid = 'grid gap-8 lg:grid-cols-12 lg:gap-10';
	const lead = 'mt-2 max-w-[60ch] text-[16px] leading-relaxed text-print-2';
</script>

<svelte:head>
	<title>{t.meta.title}</title>
	<meta name="description" content={t.meta.description} />
</svelte:head>

<div class="mx-auto max-w-7xl px-5 md:px-8">
	<header class="pt-8 pb-10 md:pt-10">
		<h1 class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">
			{t.hero.title}
		</h1>
		<p class="mt-3 max-w-[64ch] text-[17px] leading-relaxed text-print-2">{nbsp(t.hero.lead)}</p>
		<nav class="mt-5 -ml-3 flex flex-wrap" aria-label={t.tocLabel}>
			{#each t.toc as item (item.id)}
				<a
					href="#{item.id}"
					class="flex min-h-11 items-center rounded-md px-3 text-[15px] font-medium text-signal underline-offset-4 hover:underline"
				>
					{item.label}
				</a>
			{/each}
		</nav>
	</header>

	<!-- lesson -->
	<section id="hodina" class={section} aria-labelledby="h-hodina">
		<div class={grid}>
			<div class="lg:col-span-4">
				<h2 id="h-hodina" class={sectionH}>{t.lesson.title}</h2>
				<p class={lead}>{nbsp(t.lesson.lead)}</p>
			</div>
			<div class="min-w-0 space-y-8 lg:col-span-8">
				<div class="card overflow-hidden">
					<table class="hidden w-full text-left text-[15px] md:table">
						<thead class="bg-paper-2 text-[13px] text-print-2">
							<tr>
								<th class="w-24 px-4 py-3 font-semibold">{t.lesson.head.time}</th>
								<th class="w-28 px-4 py-3 font-semibold">{t.lesson.head.phase}</th>
								<th class="px-4 py-3 font-semibold">{t.lesson.head.projector}</th>
								<th class="px-4 py-3 font-semibold">{t.lesson.head.phones}</th>
							</tr>
						</thead>
						<tbody>
							{#each t.lesson.rows as r (r.phase)}
								<tr class="border-t border-rule align-top">
									<td class="num px-4 py-3.5 whitespace-nowrap text-print-2">{r.time}</td>
									<td class="px-4 py-3.5 font-semibold">{r.phase}</td>
									<td class="px-4 py-3.5 leading-snug">{nbsp(r.projector)}</td>
									<td class="px-4 py-3.5 leading-snug">{r.phones ? nbsp(r.phones) : '–'}</td>
								</tr>
							{/each}
						</tbody>
					</table>
					<ol class="divide-y divide-rule md:hidden">
						{#each t.lesson.rows as r (r.phase)}
							<li class="px-4 py-4">
								<p class="flex items-baseline justify-between gap-3">
									<span class="font-semibold">{r.phase}</span>
									<span class="num text-[13px] whitespace-nowrap text-print-3">
										{t.lesson.minute(r.time)}
									</span>
								</p>
								<dl class="mt-2 grid gap-1.5 text-[15px] leading-snug">
									<div>
										<dt class="text-[13px] font-semibold text-print-3">{t.lesson.head.projector}</dt>
										<dd>{nbsp(r.projector)}</dd>
									</div>
									{#if r.phones}
										<div>
											<dt class="text-[13px] font-semibold text-print-3">{t.lesson.head.phones}</dt>
											<dd>{nbsp(r.phones)}</dd>
										</div>
									{/if}
								</dl>
							</li>
						{/each}
					</ol>
				</div>

				<ul class="max-w-[68ch] space-y-3 text-[16px] leading-relaxed text-print-2">
					{#each t.lesson.notes as note (note)}
						<li class="grid grid-cols-[1rem_1fr]">
							<span class="mt-2.5 size-1.5 rounded-full bg-print-3" aria-hidden="true"></span>{nbsp(note)}
						</li>
					{/each}
				</ul>
			</div>
		</div>
	</section>

	<!-- probes -->
	<section id="podrazy" class={section} aria-labelledby="h-podrazy">
		<div class={grid}>
			<div class="lg:col-span-4">
				<h2 id="h-podrazy" class={sectionH}>{t.probes.title}</h2>
				<p class={lead}>{nbsp(t.probes.lead)}</p>
			</div>
			<div class="min-w-0 space-y-8 lg:col-span-8">
				<div class="card overflow-hidden">
					<table class="w-full text-left text-[15px]">
						<thead class="bg-paper-2 text-[13px] text-print-2">
							<tr>
								<th class="w-[34%] px-4 py-3 font-semibold sm:w-40">{t.probes.head.trick}</th>
								<th class="px-4 py-3 font-semibold">{t.probes.head.probe}</th>
								<th class="hidden px-4 py-3 font-semibold sm:table-cell">{t.probes.head.fell}</th>
							</tr>
						</thead>
						<tbody>
							{#each t.probes.rows as r (r.trick)}
								<tr class="border-t border-rule align-top">
									<td class="px-4 py-3.5">
										<span class="font-semibold">{r.trick}</span>
										{#if 'when' in r}<span class="block text-[13px] text-print-3">{r.when}</span>{/if}
									</td>
									<td class="px-4 py-3.5 leading-snug">
										{nbsp(r.probe)}
										<span class="mt-1 block text-[14px] text-print-2 sm:hidden">
											{t.probes.head.fell}
											{nbsp(r.fell)}
										</span>
									</td>
									<td class="hidden px-4 py-3.5 leading-snug text-print-2 sm:table-cell">{nbsp(r.fell)}</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>

				<div class="grid gap-8 md:grid-cols-2">
					<div>
						<h3 class="text-lg font-semibold">{t.probes.limits.title}</h3>
						<dl class="card mt-3 divide-y divide-rule text-[15px]">
							{#each t.probes.limits.rows as row (row.k)}
								<div class="flex items-baseline justify-between gap-4 px-4 py-3">
									<dt class="text-print-2">{row.k}</dt>
									<dd class="num text-right font-semibold whitespace-nowrap">{row.v}</dd>
								</div>
							{/each}
						</dl>
					</div>
					<div>
						<h3 class="text-lg font-semibold">{t.probes.lag.title}</h3>
						<p class="mt-3 text-[15.5px] leading-relaxed text-print-2">{nbsp(t.probes.lag.text)}</p>
					</div>
				</div>
			</div>
		</div>
	</section>

	<!-- engine -->
	<section id="engine" class={section} aria-labelledby="h-engine">
		<div class={grid}>
			<div class="lg:col-span-4">
				<h2 id="h-engine" class={sectionH}>{t.engine.title}</h2>
				<p class={lead}>{nbsp(t.engine.lead)}</p>
			</div>
			<div class="min-w-0 space-y-8 lg:col-span-8">
				<ol class="card divide-y divide-rule">
					{#each t.engine.steps as step, i (i)}
						<li class="grid grid-cols-[2rem_1fr] gap-x-2 px-5 py-4">
							<span class="num pt-px font-semibold text-signal">{i + 1}.</span>
							<p class="text-[15.5px] leading-relaxed">{nbsp(step)}</p>
						</li>
					{/each}
				</ol>

				<div class="grid gap-8 md:grid-cols-2">
					<div class="card p-5">
						<p class="text-[13px] font-semibold text-print-2">{t.engine.formula.label}</p>
						<p class="num mt-3 text-xl leading-relaxed md:text-[1.375rem]">
							α ← α + w·s<br />β ← β + w·(1 − s)
						</p>
						<p class="mt-3 text-[13px] leading-relaxed text-print-2">
							{t.engine.formula.legendS}<br />{t.engine.formula.legendW}
						</p>
					</div>
					<div>
						<h3 class="text-lg font-semibold">{t.engine.why.title}</h3>
						<p class="mt-2 text-[15.5px] leading-relaxed text-print-2">{nbsp(t.engine.why.text)}</p>
					</div>
				</div>

				<div class="max-w-[68ch] space-y-3 text-[15.5px] leading-relaxed text-print-2">
					<p>{nbsp(t.engine.stealth)}</p>
					<p>{nbsp(t.engine.rust)}</p>
				</div>
			</div>
		</div>
	</section>

	<!-- simulation: full width, the lab needs the room -->
	<section id="simulace" class={section} aria-labelledby="h-simulace">
		<div class="grid gap-y-2 lg:grid-cols-12 lg:gap-10">
			<h2 id="h-simulace" class="{sectionH} lg:col-span-4">{t.lab.title}</h2>
			<p class="max-w-[68ch] text-[16px] leading-relaxed text-print-2 lg:col-span-8">{nbsp(t.lab.lead)}</p>
		</div>
		<div class="mt-8">
			<SimLab />
		</div>
		<p class="mt-3 max-w-[90ch] text-[13px] leading-relaxed text-print-3">{nbsp(t.lab.footnote)}</p>
	</section>

	<!-- data + AI Act -->
	<section id="data" class={section} aria-labelledby="h-data">
		<div class={grid}>
			<div class="lg:col-span-4">
				<h2 id="h-data" class={sectionH}>{t.data.title}</h2>
				<p class={lead}>{nbsp(t.data.lead)}</p>
			</div>
			<div class="min-w-0 space-y-6 lg:col-span-8">
				<dl class="card divide-y divide-rule">
					{#each t.data.rows as row (row.k)}
						<div class="grid gap-1 px-5 py-4 sm:grid-cols-[11rem_1fr] sm:gap-6">
							<dt class="font-semibold">{row.k}</dt>
							<dd class="text-[15.5px] leading-relaxed text-print-2">{row.v}</dd>
						</div>
					{/each}
				</dl>
				<ul class="max-w-[68ch] space-y-3 text-[16px] leading-relaxed text-print-2">
					{#each t.data.points as point (point)}
						<li class="grid grid-cols-[1rem_1fr]">
							<span class="mt-2.5 size-1.5 rounded-full bg-print-3" aria-hidden="true"></span>{nbsp(point)}
						</li>
					{/each}
				</ul>
				<a
					href="/pro-skoly#zpracovani"
					class="plink inline-flex items-center gap-1.5 text-[15px] font-medium"
				>
					{t.data.more}
					<Icon name="arrow-right" size={16} />
				</a>
			</div>
		</div>
	</section>

	<div class="flex flex-wrap gap-3 border-t border-rule pt-10">
		<a href="/start" class="pbtn">{t.closing.cta} <Icon name="arrow-right" size={18} /></a>
		<a href="/kontrola" class="pbtn pbtn-outline">{t.closing.secondary}</a>
	</div>
</div>
