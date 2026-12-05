<!--
  One kid, six tricks: the Beta posterior of each arm as a small multiple. Solid blue = Thompson,
  dashed grey = random targeting, the dark tick = the hidden true P(fall). Curves morph between
  states (skipped under reduced motion).
-->
<script lang="ts">
	import { betaPdf } from '$lib/sim/core';
	import { common } from '$lib/i18n/cs/common';
	import { sim as copy } from '$lib/i18n/cs/sim';
	import type { Trigger } from '$lib/api/types';
	import { untrack } from 'svelte';

	interface Props {
		arms: readonly string[];
		/** α, β per arm: Thompson then random. */
		ta: number[];
		tb: number[];
		ra: number[];
		rb: number[];
		truth: number[];
		weakest: number;
		estimate: number;
		lastPick: number;
		triesT: number[];
		triesR: number[];
	}
	let { arms, ta, tb, ra, rb, truth, weakest, estimate, lastPick, triesT, triesR }: Props = $props();

	const W = 220;
	const H = 64;
	const YMIN = 2.5;
	const XS = Array.from({ length: 49 }, (_, i) => 0.005 + (i / 48) * 0.99);

	// Displayed (tweened) parameters: [ta, tb, ra, rb] flattened.
	let shown = $state<number[]>([]);
	let raf = 0;

	const reduced = () =>
		typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;

	$effect(() => {
		const target = [...ta, ...tb, ...ra, ...rb];
		const from = untrack(() => (shown.length === target.length ? shown.slice() : target));
		cancelAnimationFrame(raf);
		if (reduced() || from === target) {
			shown = target;
			return;
		}
		const t0 = performance.now();
		const dur = 320;
		const tick = (now: number) => {
			const k = Math.min(1, (now - t0) / dur);
			const e = 1 - Math.pow(1 - k, 3);
			shown = target.map((v, i) => from[i] + (v - from[i]) * e);
			if (k < 1) raf = requestAnimationFrame(tick);
		};
		raf = requestAnimationFrame(tick);
		return () => cancelAnimationFrame(raf);
	});

	/** Density at the mode (α, β ≥ 1 here, so the mode is inside [0, 1]). */
	function peak(a: number, b: number): number {
		const m = a + b > 2 ? (a - 1) / (a + b - 2) : 0.5;
		return betaPdf(Math.min(0.995, Math.max(0.005, m)), a, b);
	}

	function curve(a: number, b: number, yMax: number, close: boolean): string {
		let d = '';
		XS.forEach((xv, i) => {
			const v = Math.min(betaPdf(xv, a, b), yMax);
			d += `${i ? 'L' : 'M'}${(xv * W).toFixed(1)},${(H - (v / yMax) * (H - 4)).toFixed(1)}`;
		});
		return close ? `${d}L${W},${H}L0,${H}Z` : d;
	}

	const n = $derived(arms.length);
	const curves = $derived.by(() => {
		if (shown.length !== n * 4) return [];
		// One shared y-scale for all six, so heights compare; it follows the tallest curve.
		let yMax = YMIN;
		for (let a = 0; a < n; a++)
			yMax = Math.max(yMax, peak(shown[a], shown[n + a]), peak(shown[2 * n + a], shown[3 * n + a]));
		yMax *= 1.05;
		return arms.map((_, a) => ({
			t: curve(shown[a], shown[n + a], yMax, false),
			tFill: curve(shown[a], shown[n + a], yMax, true),
			r: curve(shown[2 * n + a], shown[3 * n + a], yMax, false)
		}));
	});
</script>

<ul class="grid grid-cols-2 gap-x-4 gap-y-5 md:grid-cols-3">
	{#each arms as arm, a (arm)}
		<li class="min-w-0">
			<div class="flex flex-wrap items-center gap-x-1.5 gap-y-1">
				<span class="text-[14px] font-semibold">{common.triggers[arm as Trigger] ?? arm}</span>
				{#if a === weakest}
					<span class="rounded bg-print px-1.5 py-px text-[11px] font-semibold text-paper">
						{copy.lab.kid.weakest}
					</span>
				{/if}
				{#if a === estimate}
					<span class="rounded bg-mark px-1.5 py-px text-[11px] font-semibold text-signal-deep">
						{copy.lab.kid.estimate}
					</span>
				{/if}
				{#if a === lastPick}
					<span class="rounded border border-signal px-1.5 text-[11px] font-semibold text-signal">
						{copy.lab.kid.now}
					</span>
				{/if}
			</div>
			<svg viewBox="0 0 {W} {H + 10}" class="mt-1 block h-auto w-full overflow-visible" aria-hidden="true">
				<line x1="0" x2={W} y1={H} y2={H} class="stroke-rule" stroke-width="1" />
				{#if curves[a]}
					<path d={curves[a].tFill} class="fill-signal/10" />
					<path
						d={curves[a].r}
						fill="none"
						class="stroke-(--sim-random)"
						stroke-width="1.5"
						stroke-dasharray="4 3"
					/>
					<path d={curves[a].t} fill="none" class="stroke-signal" stroke-width="2" stroke-linejoin="round" />
				{/if}
				<line
					x1={truth[a] * W}
					x2={truth[a] * W}
					y1={H - 18}
					y2={H + 6}
					class="stroke-print"
					stroke-width="2"
				/>
				<path
					d="M{truth[a] * W - 4},{H + 10} L{truth[a] * W + 4},{H + 10} L{truth[a] * W},{H + 4}Z"
					class="fill-print"
				/>
			</svg>
			<p class="num mt-0.5 flex items-center gap-3 text-[11px] text-print-3">
				<span class="flex items-center gap-1">
					<span class="h-0.5 w-3 bg-signal"></span>{triesT[a] ?? 0}×
				</span>
				<span class="flex items-center gap-1">
					<span class="w-3 border-t-[1.5px] border-dashed border-(--sim-random)"></span>{triesR[a] ?? 0}×
				</span>
				<span class="ml-auto">{Math.round(truth[a] * 100)} %</span>
			</p>
		</li>
	{/each}
</ul>
