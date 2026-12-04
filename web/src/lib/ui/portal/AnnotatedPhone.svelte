<!--
  A real scam message with the hooks marked by hand: highlighted zones, pen-drawn arrows and margin
  notes in italic serif. Desktop: notes sit left/right of the phone, arrows are measured from the live
  DOM. Narrow screens: numbered pins on the zones, notes listed under the phone.
-->
<script lang="ts">
	import type { Id, Scenario } from '$lib/api/types';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';

	interface Note {
		zone: Id;
		note: string;
	}
	interface Props {
		scenario: Scenario;
		notes: Note[];
		caption?: string;
		class?: string;
	}
	let { scenario, notes, caption, class: klass = '' }: Props = $props();

	let box = $state<HTMLDivElement>();
	let phone = $state<HTMLDivElement>();
	/** both: notes left and right · left: all notes left, phone pushed right · pins: numbered pins + list */
	let layout = $state<'both' | 'left' | 'pins'>('pins');
	const wide = $derived(layout !== 'pins');
	let drawn = $state(false);

	interface Placed {
		n: number;
		note: string;
		side: 'left' | 'right';
		/** Note anchor (where the pen starts) and zone anchor (arrow tip). */
		nx: number;
		ny: number;
		zx: number;
		zy: number;
		top: number;
		pinX: number;
		pinY: number;
	}
	let placed = $state<Placed[]>([]);
	let size = $state({ w: 0, h: 0 });
	let notesBottom = $state(0);

	function measure() {
		if (!box || !phone) return;
		const b = box.getBoundingClientRect();
		const p = phone.getBoundingClientRect();
		const pw = Math.min(p.width, 320);
		const next = b.width >= pw + 2 * 205 ? 'both' : b.width >= pw + 205 ? 'left' : 'pins';
		if (next !== layout) {
			// The phone moves when the layout changes; measure again after the DOM updates.
			layout = next;
			requestAnimationFrame(measure);
			return;
		}
		size = { w: b.width, h: b.height };
		const out: Placed[] = [];
		const used: Record<'left' | 'right', number> = { left: -Infinity, right: -Infinity };
		// Place notes in reading order so the pen strokes never cross.
		const found = notes
			.map((n) => ({ n, el: phone!.querySelector<HTMLElement>(`[data-zone="${n.zone}"]`) }))
			.filter((x): x is { n: Note; el: HTMLElement } => !!x.el)
			.map((x) => ({ n: x.n, r: x.el.getBoundingClientRect() }))
			.sort((a, b) => a.r.top - b.r.top);
		found.forEach(({ n, r }, i) => {
			const side: 'left' | 'right' = layout === 'left' ? 'left' : i % 2 === 0 ? 'right' : 'left';
			const zy = r.top - b.top + Math.min(r.height / 2, 14);
			// Keep notes from overlapping each other on the same side.
			const top = Math.max(zy - 14, used[side] + 64);
			used[side] = top;
			const nx = side === 'right' ? p.right - b.left + 34 : p.left - b.left - 34;
			// The tip lands on the phone's edge level with the zone, like a margin mark: never across the text.
			const zx = side === 'right' ? p.right - b.left - 10 : p.left - b.left + 10;
			out.push({
				n: i + 1,
				note: n.note,
				side,
				nx,
				ny: top + 14,
				zx,
				zy,
				top,
				pinX: Math.min(r.right, p.right - 14) - b.left - 14,
				pinY: r.top - b.top - 10
			});
		});
		placed = out;
		notesBottom = out.length ? Math.max(...out.map((o) => o.top)) + 64 : 0;
	}

	$effect(() => {
		if (!box) return;
		const ro = new ResizeObserver(() => measure());
		ro.observe(box);
		// Fonts change line breaks; measure again once they're in.
		document.fonts?.ready.then(() => measure());
		const t = setTimeout(() => (drawn = true), 250);
		return () => {
			ro.disconnect();
			clearTimeout(t);
		};
	});

	/** A slightly wobbly pen stroke from the note to the zone. */
	function stroke(p: Placed): string {
		const dx = p.zx - p.nx;
		const c1x = p.nx + dx * 0.35;
		const c1y = p.ny + (p.zy - p.ny) * 0.1 - 18;
		const c2x = p.nx + dx * 0.8;
		const c2y = p.zy - 10;
		return `M ${p.nx} ${p.ny} C ${c1x} ${c1y}, ${c2x} ${c2y}, ${p.zx} ${p.zy}`;
	}
	function head(p: Placed): string {
		const dir = p.side === 'right' ? 1 : -1;
		return `M ${p.zx + dir * 9} ${p.zy - 7} L ${p.zx} ${p.zy} L ${p.zx + dir * 10} ${p.zy + 4}`;
	}
</script>

<figure class={klass}>
	<div bind:this={box} class="relative" style:min-height={wide ? `${notesBottom}px` : undefined}>
		<div
			bind:this={phone}
			class="relative w-full max-w-[320px] {layout === 'left' ? 'mr-0 ml-auto' : 'mx-auto'}"
		>
			<ScenarioView {scenario} mode="reveal" flagZoneIds={notes.map((n) => n.zone)} />
		</div>

		{#if wide}
			<svg
				class="pointer-events-none absolute inset-0 overflow-visible"
				width={size.w}
				height={size.h}
				aria-hidden="true"
			>
				{#each placed as p (p.n)}
					<path class="pen" class:drawn d={stroke(p)} style="animation-delay: {p.n * 220}ms" pathLength="1" />
					<path
						class="pen"
						class:drawn
						d={head(p)}
						style="animation-delay: {p.n * 220 + 380}ms"
						pathLength="1"
					/>
				{/each}
			</svg>
			{#each placed as p (p.n)}
				<p
					class="note absolute w-[160px] font-serif text-[1.15rem] leading-snug text-print italic"
					class:text-right={p.side === 'left'}
					style="top: {p.top}px; {p.side === 'right'
						? `left: ${p.nx + 8}px`
						: `right: ${size.w - p.nx + 8}px`}"
				>
					{p.note}
				</p>
			{/each}
		{:else}
			{#each placed as p (p.n)}
				<span
					class="pin num absolute grid size-6 place-items-center rounded-full bg-signal font-mono text-xs font-bold text-paper"
					style="left: {Math.max(0, p.pinX)}px; top: {p.pinY}px"
					aria-hidden="true"
				>
					{p.n}
				</span>
			{/each}
		{/if}
	</div>

	{#if !wide}
		<ol class="mx-auto mt-5 max-w-[320px] space-y-2">
			{#each placed.length ? placed.map( (p) => ({ zone: String(p.n), note: p.note }) ) : notes as n, i (n.zone)}
				<li class="flex items-baseline gap-3 font-serif text-[1.1rem] italic">
					<span
						class="num grid size-6 shrink-0 translate-y-0.5 place-items-center rounded-full bg-signal font-sans text-xs font-bold text-paper not-italic"
					>
						{i + 1}
					</span>
					{n.note}
				</li>
			{/each}
		</ol>
	{/if}

	{#if caption}
		<figcaption
			class="mt-4 max-w-[320px] text-[13px] text-print-3 {layout === 'left'
				? 'mr-0 ml-auto'
				: 'mx-auto text-center'}"
		>
			{caption}
		</figcaption>
	{/if}
</figure>

<style>
	.pen {
		fill: none;
		stroke: var(--color-signal);
		stroke-width: 2;
		stroke-linecap: round;
		stroke-linejoin: round;
		stroke-dasharray: 1;
		stroke-dashoffset: 1;
	}
	.pen.drawn {
		animation: draw 0.7s var(--ease-out-quint) forwards;
	}
	@keyframes draw {
		to {
			stroke-dashoffset: 0;
		}
	}
	.note {
		animation: rise 0.5s var(--ease-out-quint) both;
	}
	@media (prefers-reduced-motion: reduce) {
		.pen {
			stroke-dashoffset: 0;
		}
	}
</style>
