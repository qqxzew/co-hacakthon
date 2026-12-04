<!--
  Portal header. Desktop: wordmark, four links, one CTA. Phone: wordmark + "Menu" opens a full-height
  paper sheet with big numbered links. A thin help strip sits on top of every portal page.
-->
<script lang="ts">
	import { page } from '$app/state';
	import { common, portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	let open = $state(false);
	const isActive = (href: string) => page.url.pathname === href || page.url.pathname.startsWith(href + '/');

	$effect(() => {
		// Close the sheet on navigation.
		void page.url.pathname;
		open = false;
	});
	$effect(() => {
		document.documentElement.style.overflow = open ? 'hidden' : '';
		return () => (document.documentElement.style.overflow = '');
	});
</script>

<a
	href="#obsah"
	class="sr-only z-50 rounded bg-print px-4 py-2 text-paper focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
>
	{portal.skip}
</a>

<div class="border-b border-rule bg-paper-2 text-[13px] text-print-2 print:hidden">
	<div class="mx-auto flex max-w-7xl items-center justify-between gap-4 px-5 py-1.5 md:px-8">
		<p class="truncate">
			{portal.helpStrip.lead}
			<a class="plink font-semibold text-print" href="/pomoc">{portal.helpStrip.link}</a>
		</p>
		<p class="num flex shrink-0 gap-4 font-semibold text-print">
			<a href="tel:158" class="hover:text-signal">{common.help.police.number}</a>
			<a href="tel:116111" class="hidden hover:text-signal sm:inline">
				{common.help.linka.number} <span class="font-normal text-print-2">{common.help.linka.label}</span>
			</a>
		</p>
	</div>
</div>

<header class="sticky top-0 z-40 border-b border-print/10 bg-paper/95 backdrop-blur-[2px] print:hidden">
	<div class="mx-auto flex h-16 max-w-7xl items-center justify-between gap-6 px-5 md:h-[4.5rem] md:px-8">
		<a href="/" class="shrink-0" aria-label={common.brand}>
			<Logo tone="paper" class="text-[1.35rem] md:text-[1.6rem]" />
		</a>

		<nav class="hidden items-center gap-7 lg:flex" aria-label="Hlavní">
			{#each portal.nav as l (l.href)}
				<a
					href={l.href}
					class="relative py-1 text-[15px] font-medium text-print-2 transition-colors hover:text-print"
					class:active={isActive(l.href)}
					aria-current={isActive(l.href) ? 'page' : undefined}
				>
					{l.label}
				</a>
			{/each}
			<a href="/start" class="pbtn !min-h-11 !py-2 text-[15px]">{portal.cta}</a>
		</nav>

		<button
			class="-mr-2 flex min-h-11 items-center gap-2 rounded px-2 text-[15px] font-semibold lg:hidden"
			aria-expanded={open}
			aria-controls="site-menu"
			onclick={() => (open = !open)}
		>
			{open ? portal.close : portal.menu}
			<Icon name={open ? 'close' : 'menu'} size={22} />
		</button>
	</div>
</header>

{#if open}
	<div
		id="site-menu"
		class="paper grain fixed inset-x-0 top-[calc(4rem+29px)] bottom-0 z-30 overflow-y-auto px-5 pt-6 pb-10 lg:hidden"
	>
		<nav aria-label="Menu">
			<ol class="divide-y divide-rule border-y border-rule">
				{#each [...portal.nav, ...portal.navMore] as l, i (l.href)}
					<li class="animate-rise" style="animation-delay: {i * 35}ms">
						<a href={l.href} class="flex min-h-14 items-baseline gap-4 py-3">
							<span class="num w-6 font-mono text-xs text-print-3">{String(i + 1).padStart(2, '0')}</span>
							<span class="font-serif text-[1.65rem] leading-tight" class:text-signal={isActive(l.href)}>
								{l.label}
							</span>
						</a>
					</li>
				{/each}
			</ol>
		</nav>
		<a href="/start" class="pbtn mt-8 w-full justify-center">{portal.cta} <Icon name="arrow-right" /></a>
		<div class="mt-10 grid grid-cols-2 gap-3 text-sm">
			{#each [common.help.police, common.help.linka] as h (h.number)}
				<a href="tel:{h.number.replace(/\s/g, '')}" class="rounded-md border border-rule p-3">
					<span class="num block font-mono text-xl font-semibold">{h.number}</span>
					<span class="text-print-2">{h.label}</span>
				</a>
			{/each}
		</div>
	</div>
{/if}

<style>
	.active {
		color: var(--color-print);
	}
	.active::after {
		content: '';
		position: absolute;
		inset: auto -2px -2px -2px;
		height: 0.45em;
		background: var(--color-mark);
		z-index: -1;
		transform: skewX(-12deg);
	}
</style>
