<!--
  Line chart of policies over events. Hand-built SVG: hairline grid, 2px lines told apart by colour and
  dash pattern, a legend plus direct end labels (values only when narrow), an optional lesson-end marker and cap line, crosshair
  tooltip on hover and a table view for every value.
-->
<script lang="ts" module>
	export interface ChartSeries {
		id: string;
		name: string;
		/** values[i] belongs to event `start + i`. */
		values: number[];
		start: number;
		/** CSS colour, e.g. var(--color-signal). */
		color: string;
		dash?: string;
		width?: number;
	}
</script>

<script lang="ts">
	interface Props {
		series: ChartSeries[];
		horizon: number;
		yMax: number;
		format: (v: number) => string;
		label: string;
		eventLabel: string;
		tableLabel: string;
		marker?: { at: number; label: string } | null;
		cap?: number | null;
		capLabel?: string;
	}
	let {
		series,
		horizon,
		yMax,
		format,
		label,
		eventLabel,
		tableLabel,
		marker = null,
		cap = null,
		capLabel = ''
	}: Props = $props();

	let width = $state(640);
	const narrow = $derived(width < 520);
	const height = $derived(narrow ? 220 : 270);
	const pad = $derived({ l: 44, r: narrow ? 66 : 112, t: 22, b: 30 });
	const iw = $derived(Math.max(10, width - pad.l - pad.r));
	const ih = $derived(height - pad.t - pad.b);

	const x = (e: number) => pad.l + (e / horizon) * iw;
	const y = (v: number) => pad.t + ih - (Math.min(v, yMax) / yMax) * ih;

	const yTicks = $derived([0, 0.25, 0.5, 0.75, 1].map((f) => f * yMax));
	const xTicks = $derived.by(() => {
		const step = horizon <= 15 ? (iw < 320 ? 2 : 1) : horizon <= 26 ? (iw < 320 ? 5 : 2) : 5;
		const out: number[] = [];
		for (let e = 0; e <= horizon; e += step) out.push(e);
		return out;
	});

	function path(s: ChartSeries): string {
		let d = '';
		s.values.forEach((v, i) => {
			d += `${i ? 'L' : 'M'}${x(s.start + i).toFixed(1)},${y(v).toFixed(1)}`;
		});
		return d;
	}

	const valueAt = (s: ChartSeries, e: number): number | undefined => s.values[e - s.start];
	const lastEvent = $derived(Math.max(0, ...series.map((s) => s.start + s.values.length - 1)));

	/** End labels, pushed apart top to bottom so they never overlap. */
	const ends = $derived.by(() => {
		// A 0 % end sits on the axis, which already reads 0 %: no label, so they don't pile up there.
		const items = series
			.filter((s) => s.values.length && s.values[s.values.length - 1] > 0)
			.map((s) => {
				const v = s.values[s.values.length - 1];
				return { s, v, cx: x(s.start + s.values.length - 1), cy: y(v), ly: y(v) };
			})
			.sort((a, b) => a.cy - b.cy);
		const gap = 16;
		for (let i = 1; i < items.length; i++)
			if (items[i].ly - items[i - 1].ly < gap) items[i].ly = items[i - 1].ly + gap;
		const overflow = items.length ? items[items.length - 1].ly - (pad.t + ih + 6) : 0;
		if (overflow > 0) for (const it of items) it.ly -= overflow;
		return items;
	});

	let hover = $state<number | null>(null);
	function onMove(e: PointerEvent) {
		const svg = e.currentTarget as SVGSVGElement;
		const rect = svg.getBoundingClientRect();
		const px = ((e.clientX - rect.left) / rect.width) * width;
		const ev = Math.round(((px - pad.l) / iw) * horizon);
		hover = lastEvent >= 1 && ev >= 0 ? Math.min(ev, lastEvent) : null;
	}
	const tip = $derived.by(() => {
		if (hover === null) return null;
		const left = x(hover);
		return { left, flip: left > pad.l + iw * 0.6 };
	});

	const rows = $derived(Array.from({ length: lastEvent + 1 }, (_, e) => e));
</script>

{#snippet swatch(s: ChartSeries)}
	<svg width="18" height="6" aria-hidden="true" class="shrink-0">
		<line
			x1="1"
			x2="17"
			y1="3"
			y2="3"
			style="stroke: {s.color}"
			stroke-width={s.width ?? 2}
			stroke-dasharray={s.dash}
			stroke-linecap="round"
		/>
	</svg>
{/snippet}

<ul class="mb-1 flex flex-wrap gap-x-4 gap-y-1 text-[12px] text-print-2">
	{#each series as s (s.id)}
		<li class="flex items-center gap-1.5">{@render swatch(s)}{s.name}</li>
	{/each}
</ul>

<div class="relative" bind:clientWidth={width}>
	<svg
		{width}
		{height}
		viewBox="0 0 {width} {height}"
		role="img"
		aria-label={label}
		class="block touch-pan-y select-none"
		onpointermove={onMove}
		onpointerleave={() => (hover = null)}
	>
		<!-- grid -->
		{#each yTicks as t (t)}
			<line x1={pad.l} x2={pad.l + iw} y1={y(t)} y2={y(t)} class="stroke-paper-3" stroke-width="1" />
			<text x={pad.l - 8} y={y(t)} dy="0.32em" text-anchor="end" class="num fill-print-3 text-[11px]">
				{format(t)}
			</text>
		{/each}
		{#each xTicks as e (e)}
			<text x={x(e)} y={height - 8} text-anchor="middle" class="num fill-print-3 text-[11px]">{e}</text>
		{/each}
		<text x={pad.l + iw} y={height - 8} dx="14" class="fill-print-3 text-[11px]">{eventLabel}</text>

		{#if marker && marker.at < horizon}
			<line
				x1={x(marker.at)}
				x2={x(marker.at)}
				y1={pad.t - 14}
				y2={pad.t + ih}
				class="stroke-print-3"
				stroke-width="1"
				stroke-dasharray="3 4"
			/>
			<text x={x(marker.at)} y={pad.t - 8} dx="-4" text-anchor="end" class="fill-print-3 text-[11px]">
				{marker.label}
			</text>
		{/if}

		{#if cap !== null}
			<line
				x1={pad.l}
				x2={pad.l + iw}
				y1={y(cap)}
				y2={y(cap)}
				class="stroke-print-2"
				stroke-width="1"
				stroke-dasharray="6 4"
			/>
			<text x={pad.l + 6} y={y(cap)} dy="-5" class="fill-print-2 text-[11px] font-semibold">{capLabel}</text>
		{/if}

		<line
			x1={pad.l}
			x2={pad.l + iw}
			y1={pad.t + ih}
			y2={pad.t + ih}
			class="stroke-print-3"
			stroke-width="1"
		/>

		<!-- series, first drawn at the bottom -->
		{#each series as s (s.id)}
			{#if s.values.length}
				<path
					d={path(s)}
					fill="none"
					style="stroke: {s.color}"
					stroke-width={s.width ?? 2}
					stroke-dasharray={s.dash}
					stroke-linejoin="round"
					stroke-linecap="round"
				/>
			{/if}
		{/each}

		{#each series as s (s.id)}
			{#if s.values.length && s.values[s.values.length - 1] <= 0}
				<circle
					cx={x(s.start + s.values.length - 1)}
					cy={y(0)}
					r="4"
					style="fill: {s.color}"
					class="stroke-paper"
					stroke-width="2"
				/>
			{/if}
		{/each}
		{#each ends as it (it.s.id)}
			<circle cx={it.cx} cy={it.cy} r="4" style="fill: {it.s.color}" class="stroke-paper" stroke-width="2" />
			{#if narrow}
				<!-- no room for names: a line swatch says which series the value belongs to -->
				<line
					x1={it.cx + 9}
					x2={it.cx + 21}
					y1={it.ly}
					y2={it.ly}
					style="stroke: {it.s.color}"
					stroke-width={it.s.width ?? 2}
					stroke-dasharray={it.s.dash ? '3 2' : undefined}
				/>
			{/if}
			<text x={it.cx + (narrow ? 25 : 9)} y={it.ly} dy="0.32em" class="fill-print text-[12px] font-semibold">
				<tspan class="num">{format(it.v)}</tspan>
				{#if !narrow}<tspan dx="4" class="fill-print-2 font-normal">{it.s.name}</tspan>{/if}
			</text>
		{/each}

		{#if tip}
			<line x1={tip.left} x2={tip.left} y1={pad.t} y2={pad.t + ih} class="stroke-print" stroke-width="1" />
		{/if}
	</svg>

	{#if tip && hover !== null}
		<div
			class="pointer-events-none absolute top-3 z-10 min-w-36 rounded-md border border-rule bg-paper px-3 py-2 text-[13px] shadow-md"
			style="left: {tip.flip ? tip.left - 12 : tip.left + 12}px; transform: translateX({tip.flip
				? '-100%'
				: '0'})"
		>
			<p class="text-print-3">{eventLabel} {hover}</p>
			{#each series as s (s.id)}
				{@const v = valueAt(s, hover)}
				{#if v !== undefined}
					<p class="mt-0.5 flex items-center gap-2">
						{@render swatch(s)}<strong class="num">{format(v)}</strong>
						<span class="text-print-2">{s.name}</span>
					</p>
				{/if}
			{/each}
		</div>
	{/if}
</div>

<details class="mt-2 text-[13px]">
	<summary class="min-h-11 cursor-pointer py-2 text-signal">{tableLabel}</summary>
	<div class="max-h-64 overflow-auto rounded-md border border-rule">
		<table class="num w-full text-left">
			<thead class="sticky top-0 bg-paper-2">
				<tr>
					<th class="px-3 py-1.5 font-semibold">{eventLabel}</th>
					{#each series as s (s.id)}
						<th class="px-3 py-1.5 font-semibold">{s.name}</th>
					{/each}
				</tr>
			</thead>
			<tbody>
				{#each rows as e (e)}
					<tr class="border-t border-rule">
						<td class="px-3 py-1">{e}</td>
						{#each series as s (s.id)}
							{@const v = valueAt(s, e)}
							<td class="px-3 py-1">{v === undefined ? '–' : format(v)}</td>
						{/each}
					</tr>
				{/each}
			</tbody>
		</table>
	</div>
</details>
