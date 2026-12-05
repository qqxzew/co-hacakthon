<!--
  Live engine simulation in two parts that step together:
  - a large synthetic group (10 000 kids) for the headline curves, on the Rust/WASM build when present;
  - a small class for per-kid views, always on the TypeScript port (the WASM snapshot is aggregate-only).
  Runs on requestAnimationFrame; each frame advances whole events, only the selected kid's curves tween.
-->
<script lang="ts">
	import {
		ARMS,
		loadEngine,
		loadPort,
		OUTCOMES,
		type ClassView,
		type LoadedEngine,
		type Port,
		type SimPolicy,
		type SimSnapshot,
		type SimulatorInstance
	} from '$lib/sim';
	import { common } from '$lib/i18n/cs/common';
	import { sim as copy } from '$lib/i18n/cs/sim';
	import type { Trigger } from '$lib/api/types';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import BetaPanel from './BetaPanel.svelte';
	import ClassGrid from './ClassGrid.svelte';
	import CurveChart, { type ChartSeries } from './CurveChart.svelte';

	type Metric = 'found' | 'hit';
	type ClassPolicy = 'rule' | 'random';
	type ClassSim = ReturnType<Port['Simulator']['new']>;
	interface LogEntry {
		event: number;
		kind: 'quiz' | 'probe';
		arm: number;
		outcome: number;
	}

	const t = copy.lab;
	const CROWD = 10_000;
	const MAX_EVENTS = 40;
	const LESSON = 13;
	const LONG_RUN = 30;
	const POLICIES: readonly SimPolicy[] = ['rule', 'thompson', 'random'];
	const STYLE: Record<SimPolicy, Pick<ChartSeries, 'color' | 'dash' | 'width'>> = {
		random: { color: 'var(--sim-random)', dash: '5 4' },
		thompson: { color: 'var(--sim-thompson)', dash: '1 4', width: 2.25 },
		rule: { color: 'var(--color-signal)', width: 2.5 }
	};

	let engine = $state.raw<LoadedEngine | null>(null);
	let port = $state.raw<Port | null>(null);
	let loadError = $state(false);

	let horizon = $state(LESSON);
	let kids = $state(30);
	let seed = $state(7);
	let speed = $state(2);
	let playing = $state(false);
	let metric = $state<Metric>('found');
	let selected = $state(0);

	let round = $state(0);
	let crowdSnap = $state.raw<Record<SimPolicy, SimSnapshot> | null>(null);
	let view = $state.raw<Record<ClassPolicy, ClassView> | null>(null);

	let crowd: Record<SimPolicy, SimulatorInstance> | null = null;
	let cls: Record<ClassPolicy, ClassSim> | null = null;
	let logs: LogEntry[][] = [];

	$effect(() => {
		let alive = true;
		Promise.all([loadEngine(), loadPort()])
			.then(([e, p]) => {
				if (!alive) return;
				engine = e;
				port = p;
				rebuild();
			})
			.catch(() => (loadError = true));
		return () => {
			alive = false;
			freeAll();
		};
	});

	function freeAll() {
		if (crowd) for (const p of POLICIES) crowd[p].free();
		crowd = null;
	}

	const clampInt = (v: number, lo: number, hi: number, fallback: number) =>
		Math.max(lo, Math.min(hi, Math.round(v) || fallback));

	function rebuild() {
		if (!engine || !port) return;
		playing = false;
		freeAll();
		kids = clampInt(kids, 10, 60, 30);
		seed = clampInt(seed, 0, 99999, 7);
		const base = { seed, eventsPerKid: MAX_EVENTS };
		const E = engine.Simulator;
		crowd = {
			thompson: E.new({ ...base, kids: CROWD, policy: 'thompson' }),
			random: E.new({ ...base, kids: CROWD, policy: 'random' }),
			rule: E.new({ ...base, kids: CROWD, policy: 'rule' })
		};
		cls = {
			rule: port.Simulator.new({ ...base, kids, policy: 'rule' }),
			random: port.Simulator.new({ ...base, kids, policy: 'random' })
		};
		logs = Array.from({ length: kids }, () => []);
		if (selected >= kids) selected = 0;
		round = 0;
		crowdSnap = {
			rule: crowd.rule.snapshot(),
			thompson: crowd.thompson.snapshot(),
			random: crowd.random.snapshot()
		};
		view = { rule: cls.rule.view(), random: cls.random.view() };
	}

	function advance(n: number) {
		if (!crowd || !cls) return;
		const snaps = { ...crowdSnap } as Record<SimPolicy, SimSnapshot>;
		let r = round;
		for (let i = 0; i < n && r < horizon; i++) {
			for (const p of POLICIES) snaps[p] = crowd[p].step(1);
			cls.rule.step(1);
			cls.random.step(1);
			r++;
			const v = cls.rule.view();
			for (let k = 0; k < v.kids; k++)
				logs[k]?.push({
					event: r,
					kind: v.lastProbe[k] ? 'probe' : 'quiz',
					arm: v.lastPick[k],
					outcome: v.lastOutcome[k]
				});
		}
		round = r;
		crowdSnap = snaps;
		view = { rule: cls.rule.view(), random: cls.random.view() };
		if (r >= horizon) playing = false;
	}

	// The loop: whole events per frame, paced by the speed slider.
	$effect(() => {
		if (!playing) return;
		let raf = 0;
		let last = performance.now();
		let acc = 1; // first event right away
		const frame = (now: number) => {
			acc += ((now - last) / 1000) * speed;
			last = now;
			const n = Math.floor(acc);
			if (n > 0) {
				acc -= n;
				advance(Math.min(n, 3));
			}
			if (playing) raf = requestAnimationFrame(frame);
		};
		raf = requestAnimationFrame(frame);
		return () => cancelAnimationFrame(raf);
	});

	const done = $derived(round >= horizon);

	function toggle() {
		if (!crowdSnap) return;
		if (done) rebuild();
		playing = !playing;
	}

	/** A shorter lesson than what already ran cannot be shown, so start over; longer just continues. */
	function setHorizon() {
		if (round > horizon) rebuild();
	}

	function newClass() {
		seed = Math.floor(Math.random() * 99999);
		rebuild();
	}

	const pct = (v: number) => `${Math.round(v * 100)} %`;

	const series = $derived.by((): ChartSeries[] => {
		if (!crowdSnap) return [];
		const shown = [...POLICIES].reverse();
		return shown.map((p) => {
			const h = crowdSnap![p].history.slice(0, round + 1);
			return {
				id: p,
				name: t.policiesShort[p],
				...STYLE[p],
				...(metric === 'found'
					? { values: h.map((r) => r.weakFoundPct / 100), start: 0 }
					: { values: h.slice(1).map((r) => r.hitWeakestPct / 100), start: 1 })
			};
		});
	});

	const tableRows = $derived(crowdSnap ? POLICIES.map((p) => ({ p, s: crowdSnap![p] })) : []);

	const kid = $derived.by(() => {
		if (!view) return null;
		const T = view.rule;
		const R = view.random;
		const A = ARMS.length;
		const k = Math.min(selected, T.kids - 1);
		const slice = (arr: ArrayLike<number>) => Array.from({ length: A }, (_, a) => arr[k * A + a]);
		return {
			k,
			ta: slice(T.alpha),
			tb: slice(T.beta),
			ra: slice(R.alpha),
			rb: slice(R.beta),
			truth: slice(T.truth),
			weakest: T.weakest[k],
			estimate: T.estimate[k],
			lastPick: T.lastPick[k],
			triesT: slice(T.tries),
			triesR: slice(R.tries),
			log: (logs[k] ?? []).slice(-7).reverse()
		};
	});

	function shiftKid(d: number) {
		if (!view) return;
		const n = view.rule.kids;
		selected = (selected + d + n) % n;
	}

	function pickHorizon(target: number) {
		horizon = target;
		setHorizon();
	}
</script>

<div class="card overflow-hidden" style="--sim-random: #858fa0; --sim-thompson: #c2410c">
	<!-- controls: one row above everything they drive -->
	<div
		class="border-b border-rule bg-paper-2/70 px-4 py-4 md:px-6"
		role="group"
		aria-label={t.controls.label}
	>
		<div class="flex flex-wrap items-end gap-x-6 gap-y-4">
			<div class="flex flex-wrap items-center gap-2">
				<button
					type="button"
					class="pbtn max-sm:basis-full sm:min-w-40"
					disabled={!crowdSnap}
					onclick={toggle}
				>
					<Icon name={playing ? 'pause' : done ? 'refresh' : 'play'} size={18} />
					{playing
						? t.controls.pause
						: done
							? t.controls.again
							: round > 0
								? t.controls.resume
								: t.controls.play}
				</button>
				<button
					type="button"
					class="pbtn pbtn-outline max-sm:flex-1"
					disabled={!crowdSnap || playing || done}
					onclick={() => advance(1)}
				>
					{t.controls.step}
				</button>
				<button type="button" class="pbtn pbtn-outline" disabled={!crowdSnap} onclick={rebuild}>
					<Icon name="refresh" size={18} />
					<span class="max-sm:sr-only">{t.controls.reset}</span>
				</button>
			</div>

			<div class="slider">
				<label class="flex flex-col gap-1">
					<span class="flex justify-between gap-2">
						{t.controls.events}
						<span class="num font-normal">
							{horizon}{horizon === LESSON ? ` · ${t.controls.lesson}` : ''}
						</span>
					</span>
					<input
						type="range"
						min={LESSON}
						max={MAX_EVENTS}
						step="1"
						bind:value={horizon}
						onchange={setHorizon}
						class="range"
					/>
				</label>
				<div class="flex gap-1.5">
					{#each [{ n: LESSON, label: t.controls.preset13 }, { n: LONG_RUN, label: t.controls.preset30 }] as p (p.n)}
						<button
							type="button"
							aria-pressed={horizon === p.n}
							class="rounded border px-2 py-0.5 text-[12px] font-medium transition-colors {horizon === p.n
								? 'border-signal bg-signal text-white'
								: 'border-rule bg-paper text-print-2 hover:border-signal hover:text-print'}"
							onclick={() => pickHorizon(p.n)}
						>
							{p.label}
						</button>
					{/each}
				</div>
			</div>
			<label class="slider">
				<span class="flex justify-between gap-2">
					{t.controls.speed}<span class="num font-normal">{speed} {t.controls.speedUnit}</span>
				</span>
				<input type="range" min="1" max="8" step="1" bind:value={speed} class="range" />
			</label>
			<label class="slider">
				<span class="flex justify-between gap-2">
					{t.controls.kids}<span class="num font-normal">{kids}</span>
				</span>
				<input type="range" min="10" max="60" step="1" bind:value={kids} onchange={rebuild} class="range" />
			</label>
			<div class="flex items-end gap-2">
				<label class="flex flex-col gap-1 text-[13px] font-semibold text-print-2">
					{t.controls.seed}
					<input
						type="number"
						min="0"
						max="99999"
						bind:value={seed}
						onchange={rebuild}
						class="num h-11 w-24 rounded-md border border-rule bg-paper px-2.5 text-[15px] font-normal text-print"
					/>
				</label>
				<button type="button" class="pbtn pbtn-outline" disabled={!engine} onclick={newClass}>
					{t.controls.newClass}
				</button>
			</div>
		</div>
		<div class="mt-3 flex flex-wrap items-center justify-between gap-x-4 gap-y-1 text-[13px]">
			<p class="num font-semibold text-print" aria-live="polite">
				{crowdSnap ? t.status(round, horizon) : ''}
			</p>
			<p class="flex items-center gap-1.5 text-print-3" title={engine?.version || undefined}>
				<span class="size-2 rounded-full {engine ? 'bg-ok-deep' : 'bg-print-3'}" aria-hidden="true"></span>
				{loadError ? t.loadError : engine ? t.badge[engine.backend] : t.badge.loading}
			</p>
		</div>
	</div>

	{#if crowdSnap && view && engine}
		<!-- large group: headline curves -->
		<section class="grid gap-x-8 gap-y-6 px-4 py-6 md:px-6 lg:grid-cols-12" aria-labelledby="sim-crowd">
			<div class="min-w-0 lg:col-span-8">
				<div class="flex flex-wrap gap-1 rounded-md border border-rule bg-paper-2 p-1">
					{#each ['found', 'hit'] as const as m (m)}
						<button
							type="button"
							aria-pressed={metric === m}
							class="min-h-10 flex-1 rounded px-3 text-[14px] font-medium whitespace-nowrap transition-colors {metric ===
							m
								? 'bg-paper text-print shadow-sm'
								: 'text-print-2 hover:text-print'}"
							onclick={() => (metric = m)}
						>
							{t.metrics[m].label}
						</button>
					{/each}
				</div>
				<p class="mt-4 mb-2 text-[15px] font-semibold">{t.metrics[metric].title}</p>
				<CurveChart
					{series}
					{horizon}
					yMax={1}
					format={pct}
					label={t.metrics[metric].title}
					eventLabel={t.chart.event}
					tableLabel={t.chart.table}
					marker={{ at: LESSON, label: t.chart.lessonEnd }}
					cap={metric === 'hit' ? 2 / 3 : null}
					capLabel={t.chart.cap}
				/>
				<p class="mt-1 max-w-[70ch] text-[13px] leading-relaxed text-print-3">
					{nbsp(t.metrics[metric].note)}
				</p>
			</div>

			<div class="min-w-0 space-y-4 lg:col-span-4">
				<div>
					<h3 id="sim-crowd" class="flex flex-wrap items-baseline gap-x-2 text-lg font-semibold">
						{t.crowd.title}
						<span class="text-[14px] font-normal text-print-2">
							{t.crowd.size(CROWD)} · {t.engineTag[engine.backend]}
						</span>
					</h3>
					<p class="mt-1 text-[14px] leading-relaxed text-print-2">{nbsp(t.crowd.lead)}</p>
				</div>
				<table class="w-full text-left text-[14px]">
					<caption class="pb-1.5 text-left text-[13px] font-semibold text-print-2">
						{t.crowd.after(round)}
					</caption>
					<thead class="text-[12px] text-print-3">
						<tr class="border-b border-rule">
							<th class="py-1.5 pr-2 font-semibold"><span class="sr-only">{t.crowd.policy}</span></th>
							<th class="py-1.5 pr-2 text-right font-semibold">{t.crowd.found}</th>
							<th class="py-1.5 text-right font-semibold">{t.crowd.hits}</th>
						</tr>
					</thead>
					<tbody>
						{#each tableRows as { p, s } (p)}
							<tr class="border-b border-rule">
								<th class="py-2 pr-2 font-medium">
									<span class="flex items-center gap-2">
										<svg width="18" height="6" aria-hidden="true" class="shrink-0">
											<line
												x1="1"
												x2="17"
												y1="3"
												y2="3"
												style="stroke: {STYLE[p].color}"
												stroke-width={STYLE[p].width ?? 2}
												stroke-dasharray={STYLE[p].dash}
												stroke-linecap="round"
											/>
										</svg>
										{t.policies[p]}
									</span>
								</th>
								<td class="num py-2 pr-2 text-right font-semibold">{Math.round(s.weakFoundPct)} %</td>
								<td class="num py-2 text-right">{Math.round(s.hitWeakestCumPct)} %</td>
							</tr>
						{/each}
					</tbody>
				</table>
				<p class="border-l-2 border-signal pl-3 text-[14px] leading-relaxed text-print-2">
					{nbsp(t.rule.text)}
				</p>
			</div>
		</section>

		<!-- small class: per-kid state from the TS port -->
		<section class="border-t border-rule px-4 py-6 md:px-6" aria-labelledby="sim-class">
			<h3 id="sim-class" class="flex flex-wrap items-baseline gap-x-2 text-lg font-semibold">
				{t.class.title}
				<span class="text-[14px] font-normal text-print-2">
					{t.class.size(view.rule.kids)} · {t.engineTag.ts}
				</span>
			</h3>
			{#if engine.backend === 'wasm'}
				<p class="mt-1 max-w-[80ch] text-[14px] leading-relaxed text-print-2">{nbsp(t.class.note)}</p>
			{/if}

			<div class="mt-5 grid gap-x-8 gap-y-6 md:grid-cols-2">
				<ClassGrid
					title={t.policies.rule}
					kids={view.rule.kids}
					weakest={view.rule.weakest}
					estimate={view.rule.estimate}
					lastPick={view.rule.lastPick}
					selected={kid?.k ?? 0}
					onselect={(k) => (selected = k)}
				/>
				<ClassGrid
					title={t.policies.random}
					kids={view.random.kids}
					weakest={view.random.weakest}
					estimate={view.random.estimate}
					lastPick={view.random.lastPick}
					selected={kid?.k ?? 0}
					onselect={(k) => (selected = k)}
					dashed
				/>
			</div>
			<ul class="mt-4 flex flex-wrap gap-x-4 gap-y-1.5 text-[12px] text-print-2">
				<li class="flex items-center gap-1.5">
					<span class="size-2.5 rounded-full bg-signal"></span>{t.grid.found}
				</li>
				<li class="flex items-center gap-1.5">
					<span class="size-2.5 rounded-full bg-paper-3 shadow-[inset_0_0_0_1.5px_var(--color-print-3)]"
					></span>{t.grid.wrong}
				</li>
				<li class="flex items-center gap-1.5">
					<span class="size-2.5 rounded-full border-[1.5px] border-dashed border-print-3"></span>{t.grid.none}
				</li>
				<li class="flex items-center gap-1.5">
					<span
						class="size-2.5 rounded-full bg-signal shadow-[0_0_0_3px_color-mix(in_oklab,var(--color-signal)_28%,transparent)]"
					></span>{t.grid.hit}
				</li>
				<li class="text-print-3">{t.grid.hint}</li>
			</ul>

			{#if kid}
				<div class="mt-6 grid gap-x-8 gap-y-6 border-t border-rule pt-6 lg:grid-cols-12">
					<div class="min-w-0 lg:col-span-8">
						<div class="flex items-center justify-between gap-3">
							<h4 class="text-lg font-semibold">{t.kid.title(kid.k + 1)}</h4>
							<div class="flex gap-1">
								<button
									type="button"
									class="pbtn pbtn-outline !px-3"
									aria-label={t.kid.prev}
									onclick={() => shiftKid(-1)}
								>
									<Icon name="arrow-left" size={18} />
								</button>
								<button
									type="button"
									class="pbtn pbtn-outline !px-3"
									aria-label={t.kid.next}
									onclick={() => shiftKid(1)}
								>
									<Icon name="arrow-right" size={18} />
								</button>
							</div>
						</div>
						<p class="mt-1 mb-4 flex flex-wrap items-center gap-x-4 gap-y-1 text-[12px] text-print-2">
							<span class="flex items-center gap-1.5">
								<span class="h-0.5 w-4 bg-signal"></span>{t.policiesShort.rule}
							</span>
							<span class="flex items-center gap-1.5">
								<span class="w-4 border-t-[1.5px] border-dashed border-(--sim-random)"></span>{t.policiesShort
									.random}
							</span>
							<span class="flex items-center gap-1.5">
								<span class="h-3 w-0.5 bg-print"></span>{t.kid.truth}
							</span>
							<span class="text-print-3">x: {t.kid.axis}</span>
						</p>
						<BetaPanel
							arms={ARMS}
							ta={kid.ta}
							tb={kid.tb}
							ra={kid.ra}
							rb={kid.rb}
							truth={kid.truth}
							weakest={kid.weakest}
							estimate={kid.estimate}
							lastPick={kid.lastPick}
							triesT={kid.triesT}
							triesR={kid.triesR}
						/>
					</div>
					<div class="min-w-0 lg:col-span-4">
						<h4 class="text-[15px] font-semibold">{t.kid.log}</h4>
						{#if kid.log.length}
							<ol class="mt-3 divide-y divide-rule rounded-md border border-rule text-[13px]">
								{#each kid.log as e (e.event)}
									<li class="flex items-center gap-3 px-3 py-2">
										<span class="num w-6 text-right text-print-3">{e.event}</span>
										<span class="w-14 text-print-2">{t.kid.kinds[e.kind]}</span>
										<span class="min-w-0 flex-1 leading-snug font-medium">
											{common.triggers[ARMS[e.arm] as Trigger] ?? ARMS[e.arm]}
										</span>
										<span
											class="max-w-[45%] text-right leading-snug {OUTCOMES[e.outcome] === 'fell'
												? 'font-semibold text-print'
												: OUTCOMES[e.outcome] === 'timeout'
													? 'text-print-3'
													: 'text-print-2'}"
										>
											{t.kid.outcomes[OUTCOMES[e.outcome]]}
										</span>
									</li>
								{/each}
							</ol>
						{:else}
							<p class="mt-3 rounded-md border border-dashed border-rule px-3 py-4 text-[14px] text-print-3">
								{t.kid.logEmpty}
							</p>
						{/if}
					</div>
				</div>
			{/if}
		</section>
	{:else}
		<p class="px-6 py-16 text-center text-print-2" role={loadError ? 'alert' : undefined}>
			{loadError ? t.loadError : t.badge.loading}
		</p>
	{/if}
</div>

<style>
	.slider {
		display: flex;
		min-width: 11rem;
		flex: 1 1 0%;
		flex-direction: column;
		gap: 0.25rem;
		font-size: 13px;
		font-weight: 600;
		color: var(--color-print-2);
	}
	@media (min-width: 640px) {
		.slider {
			max-width: 15rem;
		}
	}
	.range {
		accent-color: var(--color-signal);
		height: 2.75rem;
	}
	.pbtn:disabled {
		box-shadow: none;
	}
</style>
