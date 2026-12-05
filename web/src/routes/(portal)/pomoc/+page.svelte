<!--
  /pomoc: opened from the reveal QR, often right after something went wrong. Phone numbers first,
  then numbered steps. Every fact comes from $lib/content/real; the sources are listed at the bottom.
-->
<script lang="ts">
	import {
		alreadyHappened,
		helplines,
		parentTips,
		redFlags,
		reportChannels,
		type Helpline,
		type Source
	} from '$lib/content/real';
	import { portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';

	const t = portal.pomoc;
	const digits = (n: string) => n.replace(/\s/g, '');
	const tel = (n: string) => `tel:${digits(n)}`;
	const byNumber = (n: string) => helplines.find((h) => digits(h.number) === n);

	// Only the allowlisted lines: 158 and 116 111 as big cards, 112 and 116 006 below them.
	const primary = ['158', '116111'].map(byNumber).filter((h): h is Helpline => !!h);
	const others = ['112', '116006'].map(byNumber).filter((h): h is Helpline => !!h);

	const isThreat = (title: string) => /vyhrožuje|vydírá/i.test(title);
	const steps = alreadyHappened.filter((s) => !isThreat(s.title));
	const threat = alreadyHappened.find((s) => isThreat(s.title));

	// Police and bank are covered by the cards and the steps; 7726 is not on the facts allowlist.
	const report = reportChannels.filter((r) => !/^Policie ČR|^Banka, hned|7726/.test(r.where));
	const flags = redFlags.filter((f) => f.term);
	const parentKeys = ['Dítě, které se nebojí', 'Když je dítě vydíráno', 'Intimní materiály', 'U operátora'];
	const parents = parentTips.filter((p) => parentKeys.some((k) => p.text.startsWith(k)));

	interface Row {
		dt: string;
		dd: string;
	}
	/**
	 * "Telefon nonstop; chat denně 9–13 a 15–19 h; …" as rows, each with the address of that channel
	 * from `how` ("Chat na linkabezpeci.cz/chat (…)") put in front of its hours.
	 */
	function hours(h: Helpline): Row[] {
		if (!h.when.includes(';')) return [];
		return h.when
			.replace(/\.$/, '')
			.split(/;\s*/)
			.map((part) => {
				const [word, ...rest] = part.split(' ');
				const dt = word[0].toUpperCase() + word.slice(1);
				const how = h.how.find((x) => x.toLowerCase().startsWith(word.toLowerCase()));
				const addr = how?.match(/[\w.+-]+@[\w-]+\.[a-z]{2,}|(?:[a-z0-9-]+\.)+cz(?:\/[\w/-]*)?/)?.[0];
				return { dt, dd: addr ? `${addr}, ${rest.join(' ')}` : rest.join(' ') };
			});
	}
	/** "how" items other than the phone call, without the hours already given in "when". */
	function channels(h: Helpline): string[] {
		return h.how
			.filter((x) => !/^Telefon\b/.test(x))
			.map((x) => x.replace(/\s*\([^)]*\)\s*$/, ''))
			.filter((x) => x.includes(' '));
	}

	interface Part {
		text: string;
		href?: string;
	}
	/** Turns e-mail addresses and bare .cz addresses into links. */
	function linkify(text: string): Part[] {
		const re = /([\w.+-]+@[\w-]+\.[a-z]{2,})|((?:[a-z0-9-]+\.)+cz(?:\/[\w/-]*)?)/g;
		const out: Part[] = [];
		let last = 0;
		for (const m of text.matchAll(re)) {
			if (m.index > last) out.push({ text: text.slice(last, m.index) });
			out.push({ text: m[0], href: m[1] ? `mailto:${m[1]}` : `https://${m[0]}` });
			last = m.index + m[0].length;
		}
		if (last < text.length) out.push({ text: text.slice(last) });
		return out;
	}

	const used: Source[] = [
		...[...primary, ...others].flatMap((h) => [h.source, ...(h.extraSources ?? [])]),
		...alreadyHappened.flatMap((s) => [s.source, ...(s.extraSources ?? [])]),
		...[...report, ...flags, ...parents].flatMap((x) => [x.source, ...(x.extraSources ?? [])])
	];
	const sources = [...new Map(used.map((s) => [s.url, s])).values()].sort((a, b) =>
		a.name.localeCompare(b.name, 'cs')
	);

	const fmtDate = (iso: string) =>
		new Date(iso)
			.toLocaleDateString('cs-CZ', { day: 'numeric', month: 'numeric', year: 'numeric' })
			.replace(/ /g, ' ');
	// Every source was read on the same day in practice: say the date once.
	const sameDate = new Set(sources.map((s) => s.retrievedAt)).size === 1 ? sources[0]?.retrievedAt : null;

	const sectionH = 'text-2xl font-semibold tracking-[-0.01em] md:text-[1.75rem]';
	const section = 'mx-auto grid max-w-7xl gap-8 px-5 py-12 md:px-8 md:py-16 lg:grid-cols-12 lg:gap-10';
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="description" content={t.description} />
</svelte:head>

{#snippet rich(text: string)}
	{#each linkify(nbsp(text)) as part, i (i)}
		{#if part.href}<a
				class="plink"
				href={part.href}
				target={part.href.startsWith('http') ? '_blank' : undefined}
				rel={part.href.startsWith('http') ? 'noopener noreferrer' : undefined}
			>
				{part.text}
			</a>{:else}{part.text}{/if}
	{/each}
{/snippet}

<section class="mx-auto max-w-7xl px-5 pt-8 pb-12 md:px-8 md:pt-10 md:pb-16" aria-labelledby="pomoc-h">
	<h1 id="pomoc-h" class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">
		{t.h1}
	</h1>

	<div class="mt-6 grid gap-4 md:grid-cols-2">
		{#each primary as h (h.number)}
			{@const rows = hours(h)}
			<article class="card flex flex-col overflow-hidden">
				<a
					href={tel(h.number)}
					class="flex items-center justify-between gap-4 p-5 transition-colors hover:bg-paper-2"
					aria-label="{t.call} {h.number}, {h.name}"
				>
					<span class="min-w-0">
						<span class="block font-semibold">{h.name}</span>
						<span class="num mt-1 block text-[2.5rem] leading-none font-semibold tracking-[-0.02em]">
							{h.number}
						</span>
					</span>
					<span class="pbtn pointer-events-none shrink-0" aria-hidden="true">
						<Icon name="phone" size={18} />{t.call}
					</span>
				</a>
				<div class="flex-1 border-t border-rule px-5 py-4 text-[15px] leading-relaxed text-print-2">
					<p>{nbsp(h.who)}</p>
					{#if rows.length}
						<dl class="mt-2 grid grid-cols-[4.5rem_1fr] gap-x-3 gap-y-1">
							{#each rows as r (r.dt)}
								<dt class="font-medium text-print">{r.dt}</dt>
								<dd>{@render rich(r.dd)}</dd>
							{/each}
						</dl>
					{:else}
						<p class="mt-1 font-medium text-print">{nbsp(h.when)}</p>
						{#each channels(h) as c (c)}
							<p class="mt-1">{@render rich(c)}</p>
						{/each}
					{/if}
					{#if h.note}<p class="mt-2 text-[14px] text-print-3">{nbsp(h.note)}</p>{/if}
				</div>
			</article>
		{/each}
	</div>

	<h2 class="mt-10 text-xl font-semibold md:text-2xl">{t.otherLines}</h2>
	<ul class="card mt-4 divide-y divide-rule">
		{#each others as h (h.number)}
			<li class="grid gap-x-6 gap-y-1 px-5 py-4 sm:grid-cols-[10rem_1fr]">
				<a
					href={tel(h.number)}
					class="num inline-flex min-h-11 items-center gap-2 self-start text-xl font-semibold text-signal hover:text-signal-deep sm:min-h-0"
				>
					<Icon name="phone" size={16} />{h.number}
				</a>
				<div class="text-[15px] leading-relaxed text-print-2">
					<p class="font-semibold text-print">{h.name}</p>
					<p>{nbsp(h.who)} {h.when}.</p>
					{#if h.note}<p class="mt-1 text-[14px] text-print-3">{nbsp(h.note)}</p>{/if}
				</div>
			</li>
		{/each}
	</ul>
</section>

<section class="border-t border-rule" aria-labelledby="kroky-h">
	<div class={section}>
		<h2 id="kroky-h" class="{sectionH} lg:col-span-4">{t.steps.title}</h2>
		<div class="space-y-6 lg:col-span-8">
			<ol class="card divide-y divide-rule">
				{#each steps as s, i (s.title)}
					<li class="grid grid-cols-[2rem_1fr] gap-x-2 px-5 py-4">
						<span class="num pt-px font-semibold text-signal">{i + 1}.</span>
						<div>
							<h3 class="font-semibold">{s.title}</h3>
							<p class="mt-1 text-[15.5px] leading-relaxed text-print-2">{nbsp(s.body)}</p>
						</div>
					</li>
				{/each}
			</ol>
			{#if threat}
				<div class="card border-l-4 border-l-warn p-5" id="vyhruzky">
					<h3 class="font-semibold">{t.threat.title}</h3>
					<p class="mt-1 text-[15.5px] leading-relaxed text-print-2">{nbsp(threat.body)}</p>
				</div>
			{/if}
		</div>
	</div>
</section>

<section class="border-t border-rule" aria-labelledby="nahlasit-h">
	<div class={section}>
		<h2 id="nahlasit-h" class="{sectionH} lg:col-span-4">{t.report.title}</h2>
		<div class="card overflow-hidden lg:col-span-8">
			<table class="w-full text-left text-[15px] leading-snug">
				<thead class="border-b border-rule bg-paper-2 text-[13px] text-print-3">
					<tr>
						<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.report.colWhat}</th>
						<th scope="col" class="px-4 py-2.5 font-medium sm:px-5">{t.report.colWhere}</th>
					</tr>
				</thead>
				<tbody class="divide-y divide-rule">
					{#each report as r (r.what)}
						<tr class="align-baseline">
							<th scope="row" class="w-[42%] px-4 py-3 font-semibold sm:w-[38%] sm:px-5">{nbsp(r.what)}</th>
							<td class="px-4 py-3 text-print-2 sm:px-5">{@render rich(r.where)}</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>
	</div>
</section>

<section class="border-t border-rule" aria-labelledby="znaky-h">
	<div class={section}>
		<div class="lg:col-span-4">
			<h2 id="znaky-h" class={sectionH}>{t.flags.title}</h2>
			<a href="/kontrola" class="plink mt-3 inline-flex min-h-11 items-center gap-1.5 font-medium">
				{t.flags.check}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
		<dl class="divide-y divide-rule border-y border-rule lg:col-span-8">
			{#each flags as f (f.text)}
				<div class="grid gap-1 py-3.5 sm:grid-cols-[11rem_1fr] sm:gap-6">
					<dt class="font-semibold">{f.term}</dt>
					<dd class="text-[15.5px] leading-relaxed text-print-2">{nbsp(f.text)}</dd>
				</div>
			{/each}
		</dl>
	</div>
</section>

<section class="border-y border-rule bg-paper-2" aria-labelledby="rodice-h">
	<div class={section}>
		<h2 id="rodice-h" class="{sectionH} lg:col-span-4">{t.parents.title}</h2>
		<div class="max-w-[65ch] space-y-3 text-[16px] leading-relaxed text-print-2 lg:col-span-8">
			{#each parents as p (p.text)}
				<p>{nbsp(p.text)}</p>
			{/each}
		</div>
	</div>
</section>

<section class="mx-auto max-w-7xl px-5 pt-12 md:px-8" aria-labelledby="zdroje-h">
	<h2 id="zdroje-h" class="text-base font-semibold">
		{t.sources.title}
		{#if sameDate}<span class="font-normal text-print-3">
				({t.sources.retrieved}
				{fmtDate(sameDate)})
			</span>{/if}
	</h2>
	<ul class="mt-3 gap-x-10 text-sm sm:columns-2">
		{#each sources as s (s.url)}
			<li class="mb-1.5 break-inside-avoid leading-snug">
				<a class="plink" href={s.url} target="_blank" rel="noopener noreferrer">
					{s.name}
				</a>{#if !sameDate}<span class="text-print-3">
						, {t.sources.retrieved}
						{fmtDate(s.retrievedAt)}
					</span>{/if}
			</li>
		{/each}
	</ul>
</section>
