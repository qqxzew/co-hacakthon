<!-- Top 10 (same list for everyone). Nick, avatar, cosmetics and score only. `flipped` = the flip modifier. -->
<script lang="ts">
	import { flip as animateFlip } from 'svelte/animate';
	import type { Leaderboard, TeamColor } from '$lib/api/types';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import { teamColor } from './kinds';

	interface Props {
		board: Leaderboard;
		meId: string | null;
		myRank: number | null;
		flipped?: boolean;
	}
	let { board, meId, myRank, flipped = false }: Props = $props();

	const entries = $derived(flipped ? [...board.entries].reverse() : board.entries);
	const inTop = $derived(board.entries.some((e) => e.playerId === meId));
	const teams = $derived(
		board.teams ? (Object.entries(board.teams) as [TeamColor, number][]).sort((a, b) => b[1] - a[1]) : null
	);
	const teamMax = $derived(teams ? Math.max(1, ...teams.map(([, v]) => v)) : 1);
</script>

<div class="board" class:flipped>
	<div class="flex items-baseline justify-between">
		<h2 class="eyebrow" class:text-pop={flipped} class:text-mute={!flipped}>
			{flipped ? t.result.flipped : t.result.leaderboard}
		</h2>
		{#if myRank && !inTop}
			<span class="text-sm font-bold text-mute num">{t.result.rank(myRank)}</span>
		{/if}
	</div>

	{#if teams}
		<div class="mt-3 flex flex-col gap-1.5">
			{#each teams as [color, score] (color)}
				<div class="team-row" style="--c:{teamColor[color]}">
					<span class="bar" style="width:{(score / teamMax) * 100}%"></span>
					<span class="relative font-bold">{t.round.team[color]}</span>
					<span class="relative ml-auto font-black num">{score.toLocaleString('cs-CZ')}</span>
				</div>
			{/each}
		</div>
	{/if}

	<ol class="mt-3 flex flex-col gap-1.5">
		{#each entries as e (e.playerId)}
			<li
				class="row"
				class:me={e.playerId === meId}
				class:top={e.rank <= 3}
				animate:animateFlip={{ duration: 400 }}
			>
				<span class="rank num rank-{e.rank}">{e.rank}</span>
				<Avatar avatar={e.avatar} cosmetics={e.cosmetics} size={34} blink={false} title={e.nick} />
				<span class="min-w-0 flex-1 truncate font-bold">
					{e.nick}{#if e.playerId === meId}<span class="you">{t.result.you}</span>{/if}
				</span>
				<span class="font-black num">{e.score.toLocaleString('cs-CZ')}</span>
			</li>
		{/each}
	</ol>
</div>

<style>
	.board.flipped ol {
		animation: flip-in 0.6s var(--ease-spring);
	}
	@keyframes flip-in {
		from {
			transform: rotateX(160deg);
			opacity: 0;
		}
	}
	.row {
		display: flex;
		align-items: center;
		gap: 0.7rem;
		min-height: 3.1rem;
		padding: 0.4rem 0.8rem 0.4rem 0.5rem;
		border-radius: 1rem;
		background: var(--color-ink-2);
	}
	.row.me {
		background: color-mix(in oklab, var(--color-lure) 20%, var(--color-ink-2));
		box-shadow: inset 0 0 0 2px var(--color-lure);
	}
	.rank {
		display: grid;
		place-items: center;
		width: 1.8rem;
		height: 1.8rem;
		border-radius: 0.55rem;
		font-weight: 900;
		font-size: 0.9rem;
		color: var(--color-mute);
	}
	.rank-1 {
		background: var(--color-team-yellow);
		color: var(--color-ink);
	}
	.rank-2 {
		background: var(--color-sky);
		color: var(--color-ink);
	}
	.rank-3 {
		background: var(--color-blaze);
		color: var(--color-ink);
	}
	.you {
		margin-left: 0.45rem;
		padding: 0.05rem 0.4rem;
		border-radius: 0.35rem;
		background: var(--color-lure);
		color: var(--color-ink);
		font-size: 0.68rem;
		font-weight: 900;
		text-transform: uppercase;
		letter-spacing: 0.08em;
		vertical-align: 0.15em;
	}
	.team-row {
		position: relative;
		display: flex;
		align-items: center;
		min-height: 2.5rem;
		padding: 0 0.8rem;
		border-radius: 0.8rem;
		background: var(--color-ink-2);
		overflow: hidden;
	}
	.team-row .bar {
		position: absolute;
		inset: 0 auto 0 0;
		background: color-mix(in oklab, var(--c) 40%, transparent);
		box-shadow: inset -3px 0 0 var(--c);
		animation: grow 0.8s var(--ease-out-quint) both;
	}
	@keyframes grow {
		from {
			width: 0 !important;
		}
	}
</style>
