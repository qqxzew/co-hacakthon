<!--
  Leaderboard between rounds: top 10 with rank arrows and counting scores. Team rounds add the team
  bars. After a `flip` round the board turns over: revealed bottom-up, the leader last.
-->
<script lang="ts">
	import type { Leaderboard, TeamColor } from '$lib/api/types';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import CountUp from './CountUp.svelte';
	import TeamBars from './TeamBars.svelte';
	import { vp } from './viewport.svelte';

	interface Props {
		board: Leaderboard;
		prev: Leaderboard | null;
		flip?: boolean;
		eyebrow?: string;
	}
	let { board, prev, flip = false, eyebrow = '' }: Props = $props();

	const entries = $derived(board.entries.slice(0, 10));
	const rows = $derived(flip ? [...entries].reverse() : entries);
	const teams = $derived(board.teams && Object.keys(board.teams).length ? board.teams : null);
	const big = $derived(entries.length <= 5);

	function before(id: string) {
		return prev?.entries.find((e) => e.playerId === id) ?? null;
	}
	const dot: Record<TeamColor, string> = {
		red: 'bg-team-red',
		blue: 'bg-team-blue',
		green: 'bg-team-green',
		yellow: 'bg-team-yellow'
	};
	const rankTone = ['text-lure', 'text-sky', 'text-blaze'];
</script>

<div
	class="grid min-h-0 flex-1 grid-cols-12 gap-[calc(var(--u)*3)] px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.6)] pb-[calc(var(--u)*3)]"
>
	<div class="{teams ? 'col-span-5' : 'col-span-4'} flex flex-col">
		{#if eyebrow}<p class="t-eyebrow text-mute">{eyebrow}</p>{/if}
		{#if flip}
			<h2 class="t-huge mt-[calc(var(--u)*0.6)] font-black wide text-pop host-slam">
				{t.leaderboard.flipTitle}
			</h2>
			<p class="t-md mt-[calc(var(--u)*1)] font-bold text-mute">{t.leaderboard.flipHint}</p>
		{:else}
			<h2 class="t-huge mt-[calc(var(--u)*0.6)] font-black wide">
				{teams ? t.leaderboard.teamsTitle : t.leaderboard.title}
			</h2>
		{/if}
		{#if teams}
			<div class="mt-auto pb-[calc(var(--u)*1)]"><TeamBars values={teams} mode="scores" tall /></div>
		{:else if entries[0]}
			<div class="mt-auto flex items-end gap-[calc(var(--u)*1.6)] pb-[calc(var(--u)*1)]">
				<Avatar
					avatar={entries[0].avatar}
					cosmetics={entries[0].cosmetics}
					size={vp.px(10)}
					title={entries[0].nick}
				/>
				<div class="min-w-0 pb-[calc(var(--u)*0.6)]">
					<Icon name="trophy" size={vp.px(3)} class="text-lure" />
					<p class="t-md mt-[calc(var(--u)*0.4)] font-black semiwide">{entries[0].nick}</p>
				</div>
			</div>
		{/if}
	</div>

	<ol
		class="{teams
			? 'col-span-7'
			: 'col-span-8'} flex min-h-0 flex-col justify-center gap-[calc(var(--u)*0.7)]"
		class:flip
	>
		{#if entries.length === 0}
			<li class="t-md text-mute">{t.leaderboard.empty}</li>
		{/if}
		{#each rows as e, i (e.playerId)}
			{@const p = before(e.playerId)}
			{@const delta = p ? p.rank - e.rank : 0}
			<li
				class="row flex items-center gap-[calc(var(--u)*1.6)] rounded-[calc(var(--u)*1)] px-[calc(var(--u)*1.4)] {big
					? 'py-[calc(var(--u)*1)]'
					: 'py-[calc(var(--u)*0.45)]'}"
				class:lead={e.rank === 1}
				style="animation-delay:{flip ? i * 260 : i * 70}ms"
			>
				<span
					class="t-md num w-[2.2ch] shrink-0 text-right font-black wide {rankTone[e.rank - 1] ?? 'text-mute'}"
				>
					{e.rank}
				</span>
				<Avatar
					avatar={e.avatar}
					cosmetics={e.cosmetics}
					size={vp.px(big ? 5 : 3.5)}
					title={e.nick}
					blink={false}
				/>
				{#if e.team}<span
						class="size-[calc(var(--u)*1.2)] shrink-0 rounded-full {dot[e.team]}"
						aria-label={t.quiz.teams[e.team]}
					></span>{/if}
				<!-- The team board has a narrower list column: normal width keeps nicknames whole at 720p. -->
				<span class="t-md min-w-0 flex-1 truncate font-extrabold" class:semiwide={!teams}>{e.nick}</span>
				{#if delta > 0}
					<span class="t-sm num flex items-center font-black text-lure" aria-label={t.leaderboard.up(delta)}>
						▲{delta}
					</span>
				{:else if delta < 0}
					<span
						class="t-sm num flex items-center font-black text-alarm"
						aria-label={t.leaderboard.down(-delta)}
					>
						▼{-delta}
					</span>
				{/if}
				<span class="t-md shrink-0 text-right font-black semiwide {teams ? 'min-w-[4ch]' : 'w-[5ch]'}">
					<CountUp value={e.score} from={p?.score ?? 0} delay={flip ? i * 260 + 300 : 200 + i * 70} />
				</span>
			</li>
		{/each}
	</ol>
</div>

<style>
	.row {
		background: color-mix(in oklab, var(--color-ink-2) 85%, transparent);
		animation: rise 0.5s var(--ease-out-quint) both;
	}
	.row.lead {
		background: color-mix(in oklab, var(--color-lure) 14%, var(--color-ink-2));
		box-shadow: inset 0 0 0 2px color-mix(in oklab, var(--color-lure) 55%, transparent);
	}
	.flip {
		perspective: 900px;
	}
	.flip .row {
		transform-origin: center top;
		animation: flip-in 0.6s var(--ease-out-quint) both;
	}
	@keyframes flip-in {
		from {
			opacity: 0;
			transform: rotateX(-95deg);
		}
		to {
			opacity: 1;
			transform: none;
		}
	}
</style>
