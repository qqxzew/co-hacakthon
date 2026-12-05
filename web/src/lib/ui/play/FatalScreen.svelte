<!-- Terminal states: wrong code, ended, not accepting, kicked, bad teacher link, connection error. -->
<script lang="ts">
	import type { Fatal } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { glue } from './probes/text';

	let { reason, code }: { reason: Fatal; code: string } = $props();
	const copy = $derived(t.fatal[reason]);
	const canRetry = $derived(reason === 'error' || reason === 'notAccepting');
	const tone = $derived(
		reason === 'kicked' || reason === 'badToken'
			? 'var(--color-alarm)'
			: reason === 'roomEnded'
				? 'var(--color-sky)'
				: 'var(--color-blaze)'
	);
</script>

<section class="flex flex-1 flex-col px-6 pt-[max(1.25rem,env(safe-area-inset-top))]" style="--tone:{tone}">
	<Logo short class="text-xl lg:hidden" />

	<div class="mt-[14vh] animate-rise lg:mt-20">
		<!-- a snapped line: the hook is gone -->
		<svg viewBox="0 0 120 90" class="h-24 w-32" aria-hidden="true">
			<path d="M60 0 V34" stroke="var(--color-mute)" stroke-width="2" />
			<path d="M60 34 l-6 6 l8 4 l-5 7" stroke="var(--color-mute)" stroke-width="2" fill="none" />
			<path
				d="M78 62 v12 a9 9 0 0 1 -18 0 v-4 l5 4"
				stroke="var(--tone)"
				stroke-width="4"
				fill="none"
				stroke-linecap="round"
				stroke-linejoin="round"
				transform="rotate(24 70 70)"
			/>
		</svg>
		<p class="eyebrow mt-6 num text-[var(--tone)]">{code}</p>
		<h1 class="mt-2 text-[2.5rem] leading-[0.98] font-black wide">{copy.title}</h1>
		{#if copy.body}<p class="mt-3 text-lg text-mute">{glue(copy.body)}</p>{/if}
	</div>

	<div class="mt-auto flex flex-col gap-3 pt-8 pb-[max(1.25rem,env(safe-area-inset-bottom))]">
		{#if canRetry}
			<button type="button" class="btn btn-lg w-full" onclick={() => location.reload()}>
				<Icon name="refresh" />{t.fatal.retry}
			</button>
		{/if}
		<a href="/play" class="btn w-full" class:btn-ghost={canRetry} class:btn-lg={!canRetry}>
			{t.fatal.otherCode}
		</a>
	</div>
</section>
