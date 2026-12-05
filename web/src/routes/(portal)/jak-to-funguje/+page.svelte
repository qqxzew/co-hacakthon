<!--
  /jak-to-funguje: lesson flow, hidden probes, the engine, a live simulation of it, data and the AI Act.
  For teachers and the jury.
-->
<script lang="ts">
	import { sim as t } from '$lib/i18n/cs/sim';
	import Icon from '$lib/ui/Icon.svelte';
	import SimLab from '$lib/ui/sim/SimLab.svelte';
</script>

<svelte:head>
	<title>{t.meta.title}</title>
	<meta name="description" content={t.meta.description} />
</svelte:head>

<div class="mx-auto max-w-7xl px-5 md:px-8">
	<header class="pt-8 pb-8 md:pt-12">
		<h1 class="text-[2.1rem] leading-tight font-semibold tracking-[-0.01em] md:text-[2.75rem]">
			{t.hero.title}
		</h1>
		<p class="mt-3 max-w-[68ch] text-[17px] leading-relaxed text-print-2">{t.hero.lead}</p>
		<nav class="mt-6 flex flex-wrap items-center gap-x-1 gap-y-2" aria-label={t.tocLabel}>
			{#each t.toc as item, i (item.id)}
				<a
					href="#{item.id}"
					class="rounded-md px-3 py-2 text-[15px] font-medium text-signal hover:bg-mark/60 {i === 0
						? '-ml-3'
						: ''}"
				>
					{item.label}
				</a>
			{/each}
		</nav>
	</header>

	<!-- 1 · lesson -->
	<section id="hodina" class="scroll-mt-24 border-t border-rule py-12" aria-labelledby="h-hodina">
		<h2 id="h-hodina" class="text-2xl font-semibold md:text-[1.75rem]">{t.lesson.title}</h2>
		<p class="mt-2 max-w-[68ch] text-[17px] leading-relaxed text-print-2">{t.lesson.lead}</p>

		<div class="card mt-6 overflow-hidden">
			<table class="hidden w-full text-left text-[15px] md:table">
				<thead class="bg-paper-2 text-[13px] text-print-2">
					<tr>
						<th class="w-36 px-5 py-3 font-semibold">{t.lesson.head.time}</th>
						<th class="w-32 px-5 py-3 font-semibold">{t.lesson.head.phase}</th>
						<th class="px-5 py-3 font-semibold">{t.lesson.head.projector}</th>
						<th class="px-5 py-3 font-semibold">{t.lesson.head.phones}</th>
					</tr>
				</thead>
				<tbody>
					{#each t.lesson.rows as r (r.phase)}
						<tr class="border-t border-rule align-top">
							<td class="num px-5 py-3.5 text-print-2">{r.time}</td>
							<td class="px-5 py-3.5 font-semibold">{r.phase}</td>
							<td class="px-5 py-3.5 leading-snug">{r.projector}</td>
							<td class="px-5 py-3.5 leading-snug">{r.phones}</td>
						</tr>
					{/each}
				</tbody>
			</table>
			<ol class="divide-y divide-rule md:hidden">
				{#each t.lesson.rows as r (r.phase)}
					<li class="px-4 py-4">
						<p class="flex items-baseline justify-between gap-3">
							<span class="font-semibold">{r.phase}</span>
							<span class="num text-[13px] text-print-3">{r.time}. min</span>
						</p>
						<dl class="mt-2 grid gap-1.5 text-[15px] leading-snug">
							<div>
								<dt class="text-[12px] font-semibold text-print-3">{t.lesson.head.projector}</dt>
								<dd>{r.projector}</dd>
							</div>
							<div>
								<dt class="text-[12px] font-semibold text-print-3">{t.lesson.head.phones}</dt>
								<dd>{r.phones}</dd>
							</div>
						</dl>
					</li>
				{/each}
			</ol>
		</div>

		<div class="mt-8 grid gap-8 lg:grid-cols-12">
			<figure class="rounded-lg border-l-4 border-signal bg-paper-2 px-5 py-4 lg:col-span-5">
				<figcaption class="text-[13px] font-semibold text-print-2">{t.lesson.rule.label}</figcaption>
				<blockquote class="mt-2 font-phone text-lg leading-snug">„{t.lesson.rule.text}“</blockquote>
			</figure>
			<ul class="space-y-3 text-[16px] leading-relaxed text-print-2 lg:col-span-7">
				{#each t.lesson.notes as note (note)}
					<li class="flex gap-3">
						<span class="mt-2.5 size-1.5 shrink-0 rounded-full bg-print-3"></span>{note}
					</li>
				{/each}
			</ul>
		</div>
	</section>

	<!-- 2 · probes -->
	<section id="podrazy" class="scroll-mt-24 border-t border-rule py-12" aria-labelledby="h-podrazy">
		<h2 id="h-podrazy" class="text-2xl font-semibold md:text-[1.75rem]">{t.probes.title}</h2>
		<p class="mt-2 max-w-[68ch] text-[17px] leading-relaxed text-print-2">{t.probes.lead}</p>

		<div class="mt-6 grid gap-8 lg:grid-cols-12">
			<div class="card overflow-hidden lg:col-span-8">
				<table class="w-full text-left text-[15px]">
					<thead class="bg-paper-2 text-[13px] text-print-2">
						<tr>
							<th class="w-40 px-4 py-3 font-semibold md:px-5">{t.probes.head.trick}</th>
							<th class="px-4 py-3 font-semibold md:px-5">{t.probes.head.probe}</th>
							<th class="hidden px-5 py-3 font-semibold sm:table-cell">{t.probes.head.fell}</th>
						</tr>
					</thead>
					<tbody>
						{#each t.probes.rows as r (r.trick)}
							<tr class="border-t border-rule align-top">
								<td class="px-4 py-3.5 md:px-5">
									<span class="font-semibold">{r.trick}</span>
									{#if 'when' in r}<span class="block text-[13px] text-print-3">{r.when}</span>{/if}
								</td>
								<td class="px-4 py-3.5 leading-snug md:px-5">
									{r.probe}
									<span class="mt-1 block text-[14px] text-print-2 sm:hidden">
										{t.probes.head.fell}
										{r.fell}
									</span>
								</td>
								<td class="hidden px-5 py-3.5 leading-snug text-print-2 sm:table-cell">{r.fell}</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>

			<div class="space-y-6 lg:col-span-4">
				<dl class="grid grid-cols-3 gap-3 lg:grid-cols-1">
					{#each t.probes.rules as rule (rule.n)}
						<div class="card px-4 py-3">
							<dt class="text-2xl font-semibold text-print md:text-3xl">{rule.n}</dt>
							<dd class="mt-0.5 text-[13px] leading-snug text-print-2 md:text-[14px]">{rule.text}</dd>
						</div>
					{/each}
				</dl>
				<div>
					<h3 class="text-[15px] font-semibold">{t.probes.lag.title}</h3>
					<p class="mt-1 text-[15px] leading-relaxed text-print-2">{t.probes.lag.text}</p>
				</div>
				<p class="flex gap-2.5 text-[15px] leading-relaxed text-print-2">
					<Icon name="lock" size={18} class="mt-0.5 text-print-3" />{t.probes.keypad}
				</p>
			</div>
		</div>
	</section>

	<!-- 3 · engine -->
	<section id="engine" class="scroll-mt-24 border-t border-rule py-12" aria-labelledby="h-engine">
		<h2 id="h-engine" class="text-2xl font-semibold md:text-[1.75rem]">{t.engine.title}</h2>
		<p class="mt-2 max-w-[68ch] text-[17px] leading-relaxed text-print-2">{t.engine.lead}</p>

		<div class="mt-8 grid gap-10 lg:grid-cols-12">
			<ol class="space-y-5 lg:col-span-7">
				{#each t.engine.steps as step, i (i)}
					<li class="flex gap-4">
						<span
							class="num flex size-8 shrink-0 items-center justify-center rounded-full border border-rule bg-paper-2 text-[15px] font-semibold"
						>
							{i + 1}
						</span>
						<p class="pt-1 text-[16px] leading-relaxed">{step}</p>
					</li>
				{/each}
			</ol>
			<div class="space-y-6 lg:col-span-5">
				<div class="card p-5">
					<p class="text-[13px] font-semibold text-print-2">{t.engine.formula.label}</p>
					<p class="mt-3 font-mono text-xl leading-relaxed md:text-2xl">
						α ← α + w·s<br />β ← β + w·(1 − s)
					</p>
					<p class="mt-3 text-[13px] leading-relaxed text-print-2">
						{t.engine.formula.legendS}<br />{t.engine.formula.legendW}
					</p>
				</div>
				<div>
					<h3 class="text-[15px] font-semibold">{t.engine.why.title}</h3>
					<p class="mt-1 text-[15px] leading-relaxed text-print-2">{t.engine.why.text}</p>
				</div>
			</div>
		</div>
		<div class="mt-8 grid gap-6 text-[15px] leading-relaxed text-print-2 md:grid-cols-2">
			<p>{t.engine.stealth}</p>
			<p>{t.engine.rust}</p>
		</div>
	</section>

	<!-- 4 · simulation -->
	<section id="simulace" class="scroll-mt-24 border-t border-rule py-12" aria-labelledby="h-simulace">
		<h2 id="h-simulace" class="text-2xl font-semibold md:text-[1.75rem]">{t.lab.title}</h2>
		<p class="mt-2 max-w-[72ch] text-[17px] leading-relaxed text-print-2">{t.lab.lead}</p>
		<div class="mt-6">
			<SimLab />
		</div>
		<p class="mt-3 max-w-[90ch] text-[13px] leading-relaxed text-print-3">{t.lab.footnote}</p>
	</section>

	<!-- 5 · data + AI Act -->
	<section id="data" class="scroll-mt-24 border-t border-rule py-12" aria-labelledby="h-data">
		<h2 id="h-data" class="text-2xl font-semibold md:text-[1.75rem]">{t.data.title}</h2>
		<p class="mt-2 max-w-[68ch] text-[17px] leading-relaxed text-print-2">{t.data.lead}</p>

		<div class="mt-6 grid gap-4 md:grid-cols-2">
			<div class="card p-5">
				<h3 class="flex items-center gap-2 text-[15px] font-semibold">
					<Icon name="check" size={18} class="text-signal" />{t.data.allowed}
				</h3>
				<ul class="mt-3 flex flex-wrap gap-2">
					{#each t.data.allowedItems as item (item)}
						<li class="rounded-md bg-mark px-2.5 py-1 font-mono text-[14px] text-signal-deep">{item}</li>
					{/each}
				</ul>
			</div>
			<div class="card p-5">
				<h3 class="flex items-center gap-2 text-[15px] font-semibold">
					<Icon name="cross" size={18} class="text-warn" />{t.data.denied}
				</h3>
				<ul class="mt-3 flex flex-wrap gap-2">
					{#each t.data.deniedItems as item (item)}
						<li
							class="rounded-md border border-rule px-2.5 py-1 text-[14px] text-print-2 line-through decoration-print-3"
						>
							{item}
						</li>
					{/each}
				</ul>
			</div>
		</div>
		<ul class="mt-6 max-w-[72ch] space-y-3 text-[16px] leading-relaxed text-print-2">
			{#each t.data.points as point (point)}
				<li class="flex gap-3">
					<span class="mt-2.5 size-1.5 shrink-0 rounded-full bg-print-3"></span>{point}
				</li>
			{/each}
		</ul>
		<a
			href="/pro-skoly#zpracovani"
			class="plink mt-5 inline-flex items-center gap-1.5 text-[15px] font-medium"
		>
			{t.data.more}
			<Icon name="arrow-right" size={16} />
		</a>
	</section>

	<div class="flex flex-wrap gap-3 border-t border-rule pt-10">
		<a href="/start" class="pbtn">{t.closing.cta} <Icon name="arrow-right" size={18} /></a>
		<a href="/kontrola" class="pbtn pbtn-outline">{t.closing.secondary}</a>
	</div>
</div>
