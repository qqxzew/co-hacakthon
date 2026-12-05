<!--
  Teacher report after the lesson. Portal surface (white leaflet), print-first: one A4 page.
  Class aggregates only: shares rounded to 10 %, no numbers under 10 players, never a name.
  The host token lives in this tab's sessionStorage, so the projector links here in the same tab.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import { PUBLIC_API_URL } from '$app/env/public';
	import { RestError } from '$lib/api/errors';
	import { getRestClient } from '$lib/api/rest-client';
	import type { Report } from '$lib/api/types';
	import { seedMockTokens } from '$lib/game/host.svelte';
	import { hostToken } from '$lib/game/session';
	import { common } from '$lib/i18n/cs/common';
	import { host } from '$lib/i18n/cs/host';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	const t = host.report;
	const code = $derived(page.params.code!.toUpperCase());

	type State =
		| { kind: 'loading' }
		| { kind: 'ready'; report: Report }
		| { kind: 'badToken' | 'notFound' | 'notFinished' | 'error' };
	let st = $state<State>({ kind: 'loading' });
	let today = $state('');

	async function load() {
		st = { kind: 'loading' };
		const token = hostToken.get(code);
		if (!token) {
			st = { kind: 'badToken' };
			return;
		}
		try {
			const rest = await getRestClient(fetch, PUBLIC_API_URL);
			st = { kind: 'ready', report: await rest.getReport(code, token) };
		} catch (err) {
			if (err instanceof RestError) {
				if (err.status === 401 || err.status === 403) st = { kind: 'badToken' };
				else if (err.status === 404) st = { kind: 'notFound' };
				else if (err.status === 409) st = { kind: 'notFinished' };
				else st = { kind: 'error' };
			} else st = { kind: 'error' };
		}
	}

	onMount(() => {
		seedMockTokens(code, page.url.searchParams);
		today = new Date().toLocaleDateString('cs-CZ', { day: 'numeric', month: 'long', year: 'numeric' });
		load();
	});

	/** Shares arrive rounded to 0.1; round again so a stray 0.33 never prints as 33 %. */
	const pct = (share: number) => `${Math.round(share * 10) * 10} %`;
	const numbers = [common.help.police, common.help.emergency, common.help.linka, common.help.bilyKruh];
	const sectionH = 'text-[1.15rem] font-semibold tracking-[-0.01em]';
</script>

<svelte:head>
	<title>{t.pageTitle} · {code}</title>
	<meta name="robots" content="noindex" />
</svelte:head>

<main class="paper min-h-dvh bg-paper-2 print:bg-paper">
	<header class="border-b border-rule bg-paper print:hidden">
		<div class="mx-auto flex w-full max-w-[52rem] flex-wrap items-center justify-between gap-3 px-5 py-3">
			<a
				href="/host/{code}"
				class="inline-flex min-h-11 items-center gap-2 text-[15px] font-medium text-print-2 hover:text-print"
			>
				<Icon name="arrow-left" size={18} />{t.back}
			</a>
			{#if st.kind === 'ready'}
				<button type="button" class="pbtn" onclick={() => window.print()}>
					<Icon name="printer" size={18} />{t.print}
				</button>
			{/if}
		</div>
	</header>

	<div class="mx-auto w-full max-w-[52rem] px-4 py-6 sm:px-5 md:py-10 print:max-w-none print:p-0">
		{#if st.kind === 'loading'}
			<div class="card p-6 md:p-10" aria-busy="true">
				<p class="text-[15px] text-print-3">{t.loading}</p>
				<div class="mt-6 space-y-3" aria-hidden="true">
					<div class="h-7 w-2/3 rounded bg-paper-3"></div>
					<div class="h-4 w-full rounded bg-paper-2"></div>
					<div class="h-4 w-5/6 rounded bg-paper-2"></div>
				</div>
			</div>
		{:else if st.kind === 'ready'}
			{@const r = st.report}
			<article class="report card p-5 sm:p-8 md:p-10 print:border-0 print:p-0 print:shadow-none">
				<header class="flex flex-wrap items-start justify-between gap-x-6 gap-y-3 border-b border-rule pb-5">
					<div>
						<span class="text-[1.35rem]"><Logo tone="paper" /></span>
						<h1 class="mt-3 text-[1.75rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2rem]">
							{t.title}
						</h1>
					</div>
					<dl class="grid grid-cols-[auto_auto] gap-x-4 gap-y-1 text-[14px] text-print-2">
						<dt class="text-print-3">{t.lessonCode}</dt>
						<dd class="font-mono font-semibold tracking-widest text-print">{code}</dd>
						<dt class="text-print-3">{t.playersLabel}</dt>
						<dd class="num font-semibold text-print">{r.playerCount}</dd>
						{#if today}
							<dt class="text-print-3">{t.date}</dt>
							<dd class="text-print">{today}</dd>
						{/if}
					</dl>
				</header>

				{#if !r.numbersShown}
					<p
						class="mt-5 border-l-4 border-signal bg-paper-2 px-4 py-3 text-[15px] leading-relaxed text-print-2"
					>
						{t.smallClass}
					</p>
				{/if}

				<section class="mt-7 break-inside-avoid" aria-labelledby="r-triggers">
					<h2 id="r-triggers" class={sectionH}>{t.triggersTitle}</h2>
					{#if r.numbersShown}<p class="mt-1 text-[14px] text-print-3">{t.triggersHint}</p>{/if}
					<ol class="mt-4 space-y-2.5">
						{#each r.triggers as tr (tr.trigger)}
							<li
								class="grid grid-cols-[1.5rem_8rem_1fr_auto] items-center sm:grid-cols-[1.5rem_11rem_1fr_auto] gap-x-3 text-[15px]"
							>
								<span class="num text-right font-semibold text-print-3">{tr.rank}.</span>
								<span class="font-medium">{tr.label}</span>
								{#if tr.share !== null}
									<span class="h-2.5 overflow-hidden rounded-full bg-paper-3" aria-hidden="true">
										<span class="block h-full rounded-full bg-signal" style="width:{tr.share * 100}%"></span>
									</span>
									<span class="num w-[4.5ch] text-right font-semibold">{pct(tr.share)}</span>
								{:else}
									<span class="h-px bg-rule" aria-hidden="true"></span>
									<span class="text-[13px] text-print-3">{t.noData}</span>
								{/if}
							</li>
						{/each}
					</ol>
				</section>

				<section class="mt-8 break-inside-avoid" aria-labelledby="r-actions">
					<h2 id="r-actions" class={sectionH}>{t.actionsTitle}</h2>
					<ol class="mt-3 divide-y divide-rule border-y border-rule">
						{#each r.topActions as a (a.rank)}
							<li class="flex items-baseline gap-3 py-2.5 text-[15px]">
								<span class="num w-6 shrink-0 text-right font-semibold text-print-3">{a.rank}.</span>
								<span class="min-w-0 flex-1">{a.action}</span>
								<span class="num shrink-0 {a.share === null ? 'text-[13px] text-print-3' : 'font-semibold'}">
									{a.share === null ? t.noData : pct(a.share)}
								</span>
							</li>
						{/each}
					</ol>
				</section>

				<section class="mt-8 break-inside-avoid" aria-labelledby="r-rec">
					<h2 id="r-rec" class={sectionH}>{t.recommendation}</h2>
					<p class="mt-2 max-w-[68ch] text-[16px]/[1.6] text-print-2">{r.recommendation}</p>
				</section>

				<section
					class="mt-8 grid gap-6 break-inside-avoid sm:grid-cols-2"
					aria-label="{t.helpTitle}, {t.numbersTitle}"
				>
					<div>
						<h2 class={sectionH}>{t.helpTitle}</h2>
						<p class="mt-2 flex items-start gap-2 text-[15px] leading-relaxed">
							<span class="mt-0.5 shrink-0 {r.helpRequested ? 'text-warn' : 'text-print-3'}">
								<Icon name={r.helpRequested ? 'hand' : 'check'} size={18} />
							</span>
							<span class={r.helpRequested ? 'font-semibold text-print' : 'text-print-2'}>
								{r.helpRequested ? t.helpYes : t.helpNo}
							</span>
						</p>
						{#if r.helpRequested}
							<p class="mt-2 pl-[26px] text-[14px] leading-relaxed text-print-2">{t.helpYesHint}</p>
						{/if}
					</div>
					<div>
						<h2 class={sectionH}>{t.numbersTitle}</h2>
						<dl class="mt-2 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 text-[14px]">
							{#each numbers as n (n.number)}
								<dt class="num text-[15px] font-semibold whitespace-nowrap">{n.number}</dt>
								<dd class="text-print-2">
									{n.label}{#if 'note' in n}<span class="text-print-3">, {n.note}</span>{/if}
								</dd>
							{/each}
						</dl>
					</div>
				</section>

				<footer
					class="mt-8 flex flex-wrap items-end justify-between gap-3 border-t border-rule pt-4 text-[13px] text-print-3"
				>
					<p class="max-w-[52ch]">{t.keep}</p>
					<p class="font-semibold tracking-[0.08em] uppercase">{host.reveal.brandLine}</p>
				</footer>
			</article>

			<div class="mt-5 flex flex-wrap gap-3 print:hidden">
				<button type="button" class="pbtn" onclick={() => window.print()}>
					<Icon name="printer" size={18} />{t.print}
				</button>
				<a class="pbtn pbtn-outline" href="/host/{code}">{t.back}</a>
			</div>
		{:else}
			{@const c =
				st.kind === 'badToken'
					? t.badToken
					: st.kind === 'notFound'
						? t.notFound
						: st.kind === 'notFinished'
							? t.notFinished
							: t.error}
			<div class="card max-w-2xl p-6 md:p-10">
				<p class="eyebrow text-signal">{t.title} · <span class="font-mono tracking-widest">{code}</span></p>
				<h1 class="mt-3 text-[clamp(1.5rem,3.2vw,2.1rem)] leading-tight font-bold text-balance">{c.title}</h1>
				<p class="mt-3 max-w-[60ch] text-[17px]/[1.6] text-print-2">{c.body}</p>
				<div class="mt-7 flex flex-wrap gap-3">
					{#if st.kind === 'notFinished' || st.kind === 'error'}
						<button type="button" class="pbtn" onclick={load}>
							<Icon name="refresh" size={18} />{st.kind === 'notFinished'
								? t.notFinished.retry
								: t.error.retry}
						</button>
						<a class="pbtn pbtn-outline" href="/host/{code}">{t.back}</a>
					{:else}
						<a class="pbtn" href="/start">{host.fatal.noToken.cta}<Icon name="arrow-right" size={18} /></a>
					{/if}
				</div>
			</div>
		{/if}
	</div>
</main>

<style>
	@media print {
		@page {
			size: A4;
			margin: 14mm 15mm;
		}
		:global(html),
		:global(body) {
			background: var(--color-paper) !important;
		}
		.report :global(*) {
			print-color-adjust: exact;
			-webkit-print-color-adjust: exact;
		}
	}
</style>
