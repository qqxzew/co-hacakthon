<!--
  Admin shell ("redakce"). White civic surface. Desktop: a left rail with sections, draft counts,
  session time and logout. Phone: a top bar with a tab strip. The login page renders without the shell.
  Shared form-control styles for every admin page are defined here (:global .ainput etc.).
-->
<script lang="ts">
	import { page } from '$app/state';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { formatTime } from '$lib/admin/format';
	import Logo from '$lib/ui/Logo.svelte';

	let { data, children } = $props();

	const isActive = (href: string) =>
		href === '/admin' ? page.url.pathname === '/admin' : page.url.pathname.startsWith(href);

	function drafts(href: string): number {
		const d = data.drafts;
		if (!d) return 0;
		if (href.endsWith('/scenarios')) return d.scenarios;
		if (href.endsWith('/articles')) return d.articles;
		if (href.endsWith('/stats')) return d.stats;
		return 0;
	}
</script>

<svelte:head>
	<meta name="robots" content="noindex, nofollow" />
</svelte:head>

{#if !data.admin}
	{@render children()}
{:else}
	<div class="paper min-h-screen bg-paper lg:grid lg:grid-cols-[15rem_minmax(0,1fr)]">
		<aside
			class="sticky top-0 hidden h-screen flex-col border-r border-rule bg-paper px-4 pt-5 pb-4 lg:flex"
			aria-label={t.title}
		>
			<a href="/admin" class="block w-fit px-2" aria-label={t.title}>
				<Logo tone="paper" short class="text-[1.45rem]" />
				<span class="mt-0.5 block text-[13.5px] font-medium text-print-3">{t.title}</span>
			</a>

			<nav class="mt-7" aria-label={t.title}>
				<ul class="grid gap-0.5">
					{#each t.nav as l (l.href)}
						{@const n = drafts(l.href)}
						<li>
							<a
								href={l.href}
								class="rail-link flex min-h-11 items-center gap-2 rounded-md px-3 text-[15px]"
								class:is-active={isActive(l.href)}
								aria-current={isActive(l.href) ? 'page' : undefined}
							>
								<span class="min-w-0 flex-1 truncate">{l.label}</span>
								{#if n > 0}
									<span
										class="chip-draft num rounded px-1.5 text-[12px] font-semibold"
										title={t.draftsBadge(n)}
									>
										{n}
									</span>
								{/if}
							</a>
						</li>
					{/each}
				</ul>
			</nav>

			<div class="mt-5 grid gap-2 border-t border-rule pt-5">
				<a href="/admin/scenarios/new" class="pbtn !min-h-10 !py-1.5 text-[14px]">{t.scenarios.new}</a>
				<a href="/admin/articles/new" class="pbtn pbtn-outline !min-h-10 !py-1.5 text-[14px]">
					{t.articles.new}
				</a>
			</div>

			<div class="mt-auto border-t border-rule px-2 pt-3 text-[13px]">
				{#if data.until}<p class="num text-print-3">{t.sessionUntil(formatTime(data.until))}</p>{/if}
				<div class="mt-1 flex items-center justify-between gap-2">
					<a href="/" class="plink">{t.toPortal}</a>
					<form method="post" action="/admin/logout">
						<button class="min-h-10 rounded px-2 font-semibold text-print hover:text-signal" type="submit">
							{t.logout}
						</button>
					</form>
				</div>
			</div>
		</aside>

		<header class="sticky top-0 z-40 border-b border-rule bg-paper lg:hidden">
			<div class="flex h-14 items-center justify-between gap-3 px-4">
				<a href="/admin" class="flex items-baseline gap-2" aria-label={t.title}>
					<Logo tone="paper" short class="text-[1.25rem]" />
					<span class="text-[13.5px] font-medium text-print-3">{t.title}</span>
				</a>
				<form method="post" action="/admin/logout">
					<button class="min-h-11 px-1 text-[15px] font-semibold text-print" type="submit">{t.logout}</button>
				</form>
			</div>
			<nav class="scrollbar-none flex overflow-x-auto px-1.5" aria-label={t.title}>
				{#each t.nav as l (l.href)}
					{@const n = drafts(l.href)}
					<a
						href={l.href}
						class="tab relative flex min-h-11 shrink-0 items-center gap-1 px-2.5 text-[14.5px] whitespace-nowrap text-print-2"
						class:is-active={isActive(l.href)}
						aria-current={isActive(l.href) ? 'page' : undefined}
					>
						{l.label}
						{#if n > 0}<span class="chip-draft num rounded px-1 text-[11px] font-semibold">{n}</span>{/if}
					</a>
				{/each}
			</nav>
		</header>

		<main id="obsah" class="min-w-0">
			{#if data.mock}
				<p class="border-b border-rule bg-paper px-4 py-1.5 text-[12.5px] text-print-3 lg:px-8">
					{t.mockBanner}
				</p>
			{/if}
			{@render children()}
		</main>
	</div>
{/if}

<style>
	.rail-link {
		color: var(--color-print-2);
	}
	.rail-link:hover {
		background: var(--color-paper-2);
		color: var(--color-print);
	}
	.rail-link.is-active {
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 3px 0 0 var(--color-signal);
	}
	.tab.is-active {
		color: var(--color-print);
		font-weight: 600;
	}
	.tab.is-active::after {
		content: '';
		position: absolute;
		inset: auto 0.5rem 0 0.5rem;
		height: 2px;
		border-radius: 2px 2px 0 0;
		background: var(--color-signal);
	}

	/* Shared admin headings, form controls and chips (used by every admin page, login included). */
	:global(.ah1) {
		font-size: 1.75rem;
		line-height: 1.2;
		font-weight: 600;
		letter-spacing: -0.015em;
		color: var(--color-print);
	}
	@media (min-width: 768px) {
		:global(.ah1) {
			font-size: 2rem;
		}
	}
	:global(.ah2) {
		font-size: 1.0625rem;
		line-height: 1.3;
		font-weight: 600;
		color: var(--color-print);
	}
	:global(.chip-draft) {
		border: 1px solid #e3c46f;
		background: #fdf6e0;
		color: #6f5200;
	}
	:global(.chip-ok) {
		border: 1px solid #9ccaa6;
		background: #ebf6ed;
		color: #1d5b2b;
	}
	:global(.ainput) {
		display: block;
		width: 100%;
		min-height: 2.75rem;
		padding: 0.55rem 0.75rem;
		border: 1px solid #c3cbd8;
		border-radius: 0.375rem;
		background: #fff;
		color: var(--color-print);
		font-size: 15px;
		line-height: 1.4;
	}
	:global(textarea.ainput) {
		resize: vertical;
		min-height: 4.5rem;
	}
	:global(.ainput:hover) {
		border-color: #a5b0c2;
	}
	:global(.ainput:focus) {
		border-color: var(--color-signal);
		outline: 2px solid color-mix(in oklab, var(--color-signal) 30%, transparent);
		outline-offset: 0;
	}
	:global(.ainput[aria-invalid='true']) {
		border-color: var(--color-warn);
	}
	:global(.ainput:disabled),
	:global(.ainput[readonly]) {
		background: var(--color-paper-2);
		color: var(--color-print-2);
	}
	:global(.alabel) {
		display: block;
		margin-bottom: 0.3rem;
		font-size: 13.5px;
		font-weight: 600;
		color: var(--color-print);
	}
	:global(.ahint) {
		margin-top: 0.3rem;
		font-size: 13px;
		line-height: 1.45;
		color: var(--color-print-3);
	}
	:global(.aerr) {
		margin-top: 0.3rem;
		font-size: 13px;
		line-height: 1.45;
		color: var(--color-warn);
	}
	:global(.abtn) {
		display: inline-flex;
		align-items: center;
		justify-content: center;
		gap: 0.4rem;
		min-height: 2.5rem;
		padding: 0.4rem 0.8rem;
		border: 1px solid var(--color-rule);
		border-radius: 0.375rem;
		background: #fff;
		color: var(--color-print);
		font-size: 14px;
		font-weight: 600;
	}
	:global(.abtn:hover:not(:disabled)) {
		background: var(--color-paper-2);
		border-color: #b9c2d0;
	}
	:global(.abtn:disabled) {
		opacity: 0.45;
		cursor: not-allowed;
	}
	:global(.aicon) {
		display: inline-flex;
		align-items: center;
		justify-content: center;
		width: 2.25rem;
		height: 2.25rem;
		border-radius: 0.375rem;
		color: var(--color-print-2);
	}
	:global(.aicon:hover:not(:disabled)) {
		background: var(--color-paper-3);
		color: var(--color-print);
	}
	:global(.aicon:disabled) {
		opacity: 0.3;
		cursor: not-allowed;
	}
	@media (pointer: coarse) {
		:global(.aicon) {
			width: 2.75rem;
			height: 2.75rem;
		}
	}
</style>
