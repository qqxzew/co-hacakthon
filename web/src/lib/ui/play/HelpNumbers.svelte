<!-- Help lines as tap-to-call links. Only the verified numbers from common.help. -->
<script lang="ts">
	import { common } from '$lib/i18n/cs/common';
	import Icon from '$lib/ui/Icon.svelte';
	import { glue } from './probes/text';

	let { kidsFirst = false }: { kidsFirst?: boolean } = $props();

	const h = common.help;
	const all = [
		{ ...h.police, note: null, c: 'var(--color-sky)' },
		{ ...h.emergency, note: null, c: 'var(--color-alarm)' },
		{ ...h.linka, c: 'var(--color-lure)' },
		{ ...h.bilyKruh, c: 'var(--color-pop)' }
	];
	const list = $derived(kidsFirst ? [all[2], all[0], all[1], all[3]] : all);
</script>

<ul class="flex flex-col gap-2">
	{#each list as n, i (n.number)}
		<li>
			<a
				class="row"
				class:first={kidsFirst && i === 0}
				href="tel:{n.number.replace(/\s/g, '')}"
				style="--c:{n.c}"
			>
				<span class="num-tag num">{n.number}</span>
				<span class="min-w-0 flex-1">
					<span class="block leading-tight font-bold">{n.label}</span>
					{#if n.note}<span class="block text-sm leading-snug text-mute">{glue(n.note)}</span>{/if}
				</span>
				<span class="call" aria-hidden="true"><Icon name="phone" size={18} /></span>
			</a>
		</li>
	{/each}
</ul>

<style>
	.row {
		display: flex;
		align-items: center;
		gap: 0.8rem;
		min-height: 3.6rem;
		padding: 0.6rem 0.7rem 0.6rem 0.6rem;
		border-radius: 1.1rem;
		background: var(--color-ink-2);
		color: var(--color-bone);
		text-decoration: none;
	}
	.row.first {
		background: color-mix(in oklab, var(--c) 16%, var(--color-ink-2));
		box-shadow: inset 0 0 0 2px var(--c);
	}
	.num-tag {
		flex-shrink: 0;
		min-width: 5.4rem;
		padding: 0.4rem 0.55rem;
		border-radius: 0.7rem;
		background: var(--c);
		color: var(--color-ink);
		font-size: 1.15rem;
		font-weight: 900;
		text-align: center;
	}
	.call {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 2.4rem;
		height: 2.4rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--c);
	}
</style>
