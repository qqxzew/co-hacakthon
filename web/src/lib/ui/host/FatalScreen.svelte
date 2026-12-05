<!-- Teacher-facing dead ends (no token, bad token, room gone, offline). Portal surface: an adult
     reading a short notice, not the game. -->
<script lang="ts">
	import Logo from '$lib/ui/Logo.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import type { HostFatal } from '$lib/game/host.svelte';
	import { host as t } from '$lib/i18n/cs/host';

	interface Props {
		kind: HostFatal;
		code: string;
		onRetry?: () => void;
	}
	let { kind, code, onRetry }: Props = $props();
	const c = $derived(t.fatal[kind]);
</script>

<main class="paper flex min-h-dvh flex-col bg-paper-2">
	<header class="border-b border-rule bg-paper">
		<div class="mx-auto flex w-full max-w-5xl items-center justify-between px-6 py-4">
			<a href="/" class="text-xl" aria-label="Hodina s háčkem"><Logo tone="paper" /></a>
			<span class="font-mono text-sm tracking-widest text-print-3">{code}</span>
		</div>
	</header>
	<section class="mx-auto w-full max-w-5xl flex-1 px-6 py-12 md:py-20">
		<div class="card max-w-2xl p-6 md:p-10">
			<p class="eyebrow text-signal">{c.eyebrow}</p>
			<h1 class="mt-3 text-[clamp(1.6rem,3.4vw,2.4rem)] leading-tight font-bold text-balance">{c.title}</h1>
			<p class="mt-4 max-w-[60ch] text-[17px]/[1.6] text-print-2">{c.body}</p>
			<div class="mt-8 flex flex-wrap gap-3">
				{#if kind === 'error'}
					<button type="button" class="pbtn" onclick={onRetry}>
						<Icon name="refresh" size={20} />{t.fatal.error.cta}
					</button>
				{:else if kind === 'roomEnded'}
					<a class="pbtn" href="/host/{code}/report">
						<Icon name="printer" size={20} />{t.fatal.roomEnded.cta}
					</a>
					<a class="pbtn pbtn-outline" href="/start">{t.fatal.roomEnded.secondary}</a>
				{:else}
					<a class="pbtn" href="/start">{c.cta}<Icon name="arrow-right" size={20} /></a>
				{/if}
			</div>
		</div>
	</section>
</main>
