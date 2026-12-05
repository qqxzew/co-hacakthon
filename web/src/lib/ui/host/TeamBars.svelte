<!-- Team round: member counts while it runs, score chips after, tall bars on the team leaderboard. -->
<script lang="ts">
	import type { TeamColor } from '$lib/api/types';
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import CountUp from './CountUp.svelte';
	import { vp } from './viewport.svelte';

	interface Props {
		values: Partial<Record<TeamColor, number>>;
		mode: 'members' | 'row' | 'scores';
		tall?: boolean;
	}
	let { values, mode, tall = false }: Props = $props();

	const order: TeamColor[] = ['red', 'blue', 'green', 'yellow'];
	const teams = $derived(order.filter((c) => values[c] !== undefined));
	const max = $derived(Math.max(1, ...teams.map((c) => values[c] ?? 0)));
	const best = $derived(
		teams.reduce<TeamColor | null>((b, c) => (b && (values[b] ?? 0) >= (values[c] ?? 0) ? b : c), null)
	);
	const bg: Record<TeamColor, string> = {
		red: 'bg-team-red',
		blue: 'bg-team-blue',
		green: 'bg-team-green',
		yellow: 'bg-team-yellow'
	};
</script>

{#if mode === 'members'}
	<ul class="flex flex-wrap gap-[calc(var(--u)*1)]">
		{#each teams as c (c)}
			<li
				class="flex items-center gap-[calc(var(--u)*0.8)] rounded-full bg-ink-2 py-[calc(var(--u)*0.5)] pr-[calc(var(--u)*1.4)] pl-[calc(var(--u)*0.6)]"
			>
				<span class="size-[calc(var(--u)*2)] rounded-full {bg[c]}"></span>
				<span class="t-sm font-bold">{t.quiz.teams[c]}</span>
				<span class="t-sm num text-mute">{values[c]}</span>
			</li>
		{/each}
	</ul>
{:else if mode === 'row'}
	<ul class="grid shrink-0 grid-cols-4 gap-[calc(var(--u)*1)]">
		{#each teams as c, i (c)}
			{@const v = values[c] ?? 0}
			<li
				class="flex items-center gap-[calc(var(--u)*0.8)] rounded-[calc(var(--u)*1)] border-2 bg-ink-2 px-[calc(var(--u)*1)] py-[calc(var(--u)*0.6)] animate-rise {c ===
				best
					? 'border-lure'
					: 'border-transparent'}"
				style="animation-delay:{i * 120}ms"
			>
				<span class="size-[calc(var(--u)*1.6)] shrink-0 rounded-full {bg[c]}"></span>
				<!-- Name over score: four chips are too narrow for both on one line, so both lines run tight. -->
				<span class="min-w-0 flex-1">
					<span class="t-xs flex items-center gap-[calc(var(--u)*0.4)] leading-none font-bold text-mute">
						<span class="truncate">{t.quiz.teams[c]}</span>
						{#if c === best}
							<span class="shrink-0 text-lure">
								<Icon name="trophy" size={vp.px(1.2)} stroke={2.4} label={t.quiz.leads} />
							</span>
						{/if}
					</span>
					<span class="t-md num block leading-none font-black whitespace-nowrap semiwide">
						<CountUp value={v} delay={200 + i * 120} />
					</span>
				</span>
			</li>
		{/each}
	</ul>
{:else}
	<div
		class="flex shrink-0 items-end gap-[calc(var(--u)*1.6)]"
		style="height:calc(var(--u) * {tall ? 30 : 15})"
	>
		{#each teams as c, i (c)}
			{@const v = values[c] ?? 0}
			<div class="flex h-full flex-1 flex-col justify-end">
				<p class="t-sm num mb-[calc(var(--u)*0.4)] text-center font-black wide">
					<CountUp value={v} delay={200 + i * 120} />
				</p>
				<div
					class="host-up relative rounded-t-[calc(var(--u)*0.9)] {bg[c]}"
					style="height:{Math.max(6, (v / max) * 100)}%; animation-delay:{i * 120}ms"
				>
					{#if c === best}
						<span class="absolute top-[calc(var(--u)*0.6)] left-1/2 -translate-x-1/2 text-ink">
							<Icon name="trophy" size={vp.px(2.4)} stroke={2.4} label={t.quiz.leads} />
						</span>
					{/if}
				</div>
				<p class="t-xs mt-[calc(var(--u)*0.4)] text-center font-bold text-mute">{t.quiz.teams[c]}</p>
			</div>
		{/each}
	</div>
{/if}
