<!--
  The synthetic class as dots, for one policy. Filled = the engine names the kid's weakest trick
  correctly, grey = wrong guess, dashed ring = no guess yet; a halo = targeted at the weakest trick in
  the event that just ran. Dots are pointer shortcuts for picking a kid (keyboard: prev/next buttons).
-->
<script lang="ts">
	import { sim as copy } from '$lib/i18n/cs/sim';

	interface Props {
		title: string;
		kids: number;
		weakest: ArrayLike<number>;
		estimate: ArrayLike<number>;
		lastPick: ArrayLike<number>;
		selected: number;
		onselect: (kid: number) => void;
		dashed?: boolean;
	}
	let { title, kids, weakest, estimate, lastPick, selected, onselect, dashed = false }: Props = $props();

	const found = $derived.by(() => {
		let n = 0;
		for (let k = 0; k < kids; k++) if (estimate[k] === weakest[k]) n++;
		return n;
	});
	const idx = $derived(Array.from({ length: kids }, (_, k) => k));
</script>

<div>
	<div class="flex items-baseline justify-between gap-3">
		<p class="flex items-center gap-2 text-[14px] font-semibold">
			<span
				class="w-5 {dashed ? 'border-t-2 border-dashed border-(--sim-random)' : 'h-0.5 bg-signal'}"
				aria-hidden="true"
			></span>
			{title}
		</p>
		<p class="text-[13px] text-print-2">
			<strong class="text-lg font-semibold text-print">{found}</strong>
			<span class="num">/ {kids}</span>
			{copy.lab.grid.count}
		</p>
	</div>
	<!-- 6 columns on phones keep every dot a 44 px target; 10 per row once there is room -->
	<div class="mt-2 grid max-w-80 grid-cols-6 gap-1 sm:max-w-none sm:grid-cols-10">
		{#each idx as k (k)}
			{@const state = estimate[k] < 0 ? 'none' : estimate[k] === weakest[k] ? 'found' : 'wrong'}
			<button
				type="button"
				tabindex="-1"
				class="cell flex aspect-square items-center justify-center rounded"
				class:sel={k === selected}
				aria-label={copy.lab.grid.kid(k + 1)}
				onclick={() => onselect(k)}
			>
				<span class="dot {state}" class:hit={lastPick[k] === weakest[k]}></span>
			</button>
		{/each}
	</div>
</div>

<style>
	.cell:hover {
		background: var(--color-paper-2);
	}
	.cell.sel {
		box-shadow: inset 0 0 0 2px var(--color-print);
	}
	.dot {
		width: 58%;
		height: 58%;
		border-radius: 999px;
		transition:
			background-color 0.25s,
			box-shadow 0.25s;
	}
	.dot.found {
		background: var(--color-signal);
	}
	.dot.wrong {
		background: var(--color-paper-3);
		box-shadow: inset 0 0 0 1.5px var(--color-print-3);
	}
	.dot.none {
		border: 1.5px dashed var(--color-print-3);
	}
	.dot.hit {
		box-shadow: 0 0 0 3px color-mix(in oklab, var(--color-signal) 28%, transparent);
	}
	.dot.wrong.hit {
		box-shadow:
			inset 0 0 0 1.5px var(--color-print-3),
			0 0 0 3px color-mix(in oklab, var(--color-signal) 28%, transparent);
	}
</style>
