<!--
  Portal header: a thin navy help strip, then a white bar with the wordmark, navigation and one CTA.
  Below lg the navigation opens as a plain list under the bar.
-->
<script lang="ts">
	import { page } from '$app/state';
	import { common, portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	let open = $state(false);
	const isActive = (href: string) => page.url.pathname === href || page.url.pathname.startsWith(href + '/');
	const tel = (n: string) => `tel:${n.replace(/\s/g, '')}`;
	// /pomoc lists the numbers itself, in big cards.
	const onHelp = $derived(isActive('/pomoc'));

	$effect(() => {
		// Close the menu on navigation.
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

{#if !onHelp}
	<div class="bg-print text-[13px] text-paper/80 print:hidden">
		<div class="mx-auto flex max-w-7xl items-center justify-between gap-4 px-5 md:px-8">
			<a
				href="/pomoc"
				class="flex min-h-11 items-center underline-offset-2 hover:text-paper hover:underline md:min-h-9"
			>
				<span class="sm:hidden">{portal.helpStrip.short}</span>
				<span class="hidden sm:inline">{portal.helpStrip.link}</span>
			</a>
			<p class="num flex shrink-0 items-center gap-4 sm:gap-5">
				<a
					href={tel(common.help.police.number)}
					class="flex min-h-11 min-w-11 items-center justify-center gap-1.5 hover:text-paper md:min-h-9"
				>
					<span class="sm:hidden">{portal.helpStrip.police}</span>
					<span class="hidden sm:inline">{common.help.police.label}</span>
					<span class="font-semibold text-paper">{common.help.police.number}</span>
				</a>
				<a
					href={tel(common.help.linka.number)}
					class="flex min-h-11 min-w-11 items-center justify-center gap-1.5 hover:text-paper md:min-h-9"
				>
					<span>{common.help.linka.label}</span>
					<span class="font-semibold text-paper">{common.help.linka.number}</span>
				</a>
			</p>
		</div>
	</div>
{/if}

<header class="sticky top-0 z-40 border-b border-rule bg-paper print:hidden">
	<div class="mx-auto flex h-16 max-w-7xl items-center justify-between gap-6 px-5 md:px-8">
		<a href="/" class="flex min-h-11 shrink-0 items-center" aria-label={common.brand}>
			<Logo tone="paper" class="text-[1.2rem] md:text-[1.35rem]" />
		</a>

		<nav class="hidden h-full items-stretch gap-6 lg:flex" aria-label={portal.navLabel}>
			{#each portal.nav as l (l.href)}
				<a
					href={l.href}
					class="navlink flex items-center border-b-2 border-transparent pt-0.5 text-[15px] font-medium text-print-2 transition-colors hover:text-print"
					class:active={isActive(l.href)}
					aria-current={isActive(l.href) ? 'page' : undefined}
				>
					{l.label}
				</a>
			{/each}
			<span class="flex items-center">
				<a href="/start" class="pbtn !min-h-10 !py-2 text-[15px]">{portal.cta}</a>
			</span>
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

	{#if open}
		<div
			id="site-menu"
			class="absolute inset-x-0 top-full h-[calc(100dvh-4rem)] overflow-y-auto border-t border-rule bg-paper px-5 pt-2 pb-10 lg:hidden"
		>
			<nav aria-label={portal.navLabel}>
				<ul class="divide-y divide-rule border-b border-rule">
					{#each [...portal.nav, ...portal.navMore] as l (l.href)}
						<li>
							<a
								href={l.href}
								class="flex min-h-13 items-center justify-between text-[17px] font-medium"
								class:text-signal={isActive(l.href)}
								aria-current={isActive(l.href) ? 'page' : undefined}
							>
								{l.label}
								<Icon name="arrow-right" size={16} class="text-print-3" />
							</a>
						</li>
					{/each}
				</ul>
			</nav>
			<a href="/start" class="pbtn mt-6 w-full">{portal.cta}</a>
		</div>
	{/if}
</header>

<style>
	.navlink.active {
		color: var(--color-print);
		border-bottom-color: var(--color-signal);
	}
</style>
