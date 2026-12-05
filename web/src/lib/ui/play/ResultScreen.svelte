<!--
  Between rounds: result (correct / wrong / timeout, points, streak, rank), where the hook was,
  then the leaderboard as soon as it arrives. A chest offer opens as a sheet after a beat.
-->
<script lang="ts">
	import { onDestroy } from 'svelte';
	import { Tween } from 'svelte/motion';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import ChestSheet from './ChestSheet.svelte';
	import EmojiBar from './EmojiBar.svelte';
	import Leaderboard from './Leaderboard.svelte';
	import OptionList from './OptionList.svelte';
	import TopBar from './TopBar.svelte';
	import { kindColor } from './kinds';

	let { game }: { game: PlayerGame } = $props();

	const res = $derived(game.roundResult!);
	const round = $derived(game.resultRound?.roundId === res.roundId ? game.resultRound : null);
	const c = $derived(round?.content ?? null);
	const mine = $derived(game.resultAnswer);
	const tone = $derived(
		res.result === 'correct'
			? 'var(--color-ok)'
			: res.result === 'wrong'
				? 'var(--color-alarm)'
				: 'var(--color-blaze)'
	);
	const flipped = $derived(!!round?.modifiers.includes('flip'));
	const rankDelta = $derived(game.prevRank && res.rank ? game.prevRank - res.rank : 0);

	const reduced = typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;
	const points = new Tween(0, { duration: reduced ? 0 : 900 });
	$effect(() => {
		void points.set(res.pointsGained);
	});

	// The chest sheet slides in a moment after the result, so the result lands first.
	let chestOpen = $state(false);
	let chestTimer: ReturnType<typeof setTimeout> | null = null;
	$effect(() => {
		if (game.chest && !chestOpen) chestTimer = setTimeout(() => (chestOpen = true), 1300);
		if (!game.chest) chestOpen = false;
	});
	onDestroy(() => chestTimer && clearTimeout(chestTimer));

	const mineZone = $derived(mine?.kind === 'tap' ? mine.zoneId : null);
	const mineOption = $derived(mine?.kind === 'option' || mine?.kind === 'bet' ? mine.optionId : null);
</script>

<section class="flex flex-1 flex-col" style="--tone:{tone}; --k:{round ? kindColor[round.kind] : tone}">
	<TopBar {game} />

	<div class="hero" class:wrong={res.result === 'wrong'}>
		<div class="flex items-center gap-3">
			<span class="badge" aria-hidden="true">
				<Icon
					name={res.result === 'correct' ? 'check' : res.result === 'wrong' ? 'cross' : 'question'}
					size={30}
					stroke={3.2}
				/>
			</span>
			<h1 class="title">{t.result.title[res.result]}</h1>
		</div>
		<div class="mt-4 flex flex-wrap items-end gap-x-5 gap-y-2">
			<p class="pts num" class:zero={res.pointsGained === 0}>
				+{Math.round(points.current).toLocaleString('cs-CZ')}
			</p>
			<div class="pb-2">
				<p class="flex items-center gap-1.5 text-lg font-black semiwide num">
					{t.result.rank(res.rank)}
					{#if rankDelta > 0}<span class="delta up">▲{rankDelta}</span>{/if}
					{#if rankDelta < 0}<span class="delta down">▼{-rankDelta}</span>{/if}
				</p>
			</div>
		</div>
		{#if game.streak >= 2}
			<span class="streak"><Icon name="bolt" size={16} />{t.result.streak(game.streak)}</span>
		{/if}
	</div>

	<div class="flex flex-1 flex-col gap-6 px-4 pb-6">
		{#if game.leaderboard && game.leaderboardFresh}
			<div class="animate-rise">
				<Leaderboard board={game.leaderboard} meId={game.me?.playerId ?? null} myRank={res.rank} {flipped} />
			</div>
		{/if}

		{#if c}
			<div>
				<h2 class="eyebrow mb-3 text-mute">{t.result.where}</h2>
				{#if c.kind === 'domain'}
					<OptionList options={c.options} variant="url" correctId={res.correctOptionId} mineId={mineOption} />
				{:else if c.kind === 'blitz'}
					<ul class="flex flex-col gap-2">
						{#each c.cards as card (card.cardId)}
							{@const fake = res.fakeCardIds?.includes(card.cardId)}
							{@const right = res.cardResults?.[card.cardId]}
							<li class="blitz-row">
								<span class="min-w-0 flex-1 truncate font-semibold">{card.scenario.sender.name}</span>
								<span class="tag" class:fake>{fake ? t.result.fake : t.result.legit}</span>
								{#if right !== undefined}
									<span class="res-mark" class:ok={right}>
										<Icon name={right ? 'check' : 'cross'} size={18} stroke={3} />
									</span>
								{/if}
							</li>
						{/each}
					</ul>
				{:else}
					<ScenarioView
						scenario={c.scenario}
						mode="reveal"
						size="compact"
						flagZoneIds={res.flagZoneIds}
						selected={mineZone ? [mineZone] : []}
						correctItemId={res.correctItemId}
					/>
					{#if c.kind === 'liveChat' || c.kind === 'team' || c.kind === 'bet'}
						<div class="mt-3">
							<OptionList
								options={c.kind === 'liveChat' ? c.replies : c.options}
								variant={c.kind === 'liveChat' ? 'chat' : 'card'}
								correctId={res.correctOptionId}
								mineId={mineOption}
							/>
						</div>
					{/if}
				{/if}
			</div>
		{/if}

		{#if game.leaderboard && !game.leaderboardFresh && !c}
			<Leaderboard board={game.leaderboard} meId={game.me?.playerId ?? null} myRank={res.rank} />
		{/if}
	</div>

	<!-- The chest CTA sticks to the thumb. The reactions sit after the content, so they never cover it. -->
	{#if game.chest && !game.chest.item && !chestOpen}
		<div class="sticky bottom-0 px-4 pt-3 pb-[max(1rem,env(safe-area-inset-bottom))] bar">
			<button type="button" class="btn btn-lg w-full chest-cta" onclick={() => (chestOpen = true)}>
				<Icon name="chest" />{t.result.chestCta}
			</button>
		</div>
	{:else}
		<div class="px-4 pt-2 pb-[max(1rem,env(safe-area-inset-bottom))]">
			<EmojiBar {game} label={false} />
		</div>
	{/if}
</section>

{#if game.chest && chestOpen}
	<ChestSheet {game} />
{/if}

<style>
	.hero {
		padding: 1rem 1.25rem 1.5rem;
		animation: rise 0.45s var(--ease-out-quint) both;
	}
	.hero.wrong .title {
		animation: wobble 0.5s var(--ease-out-quint) 0.2s;
	}
	.badge {
		display: grid;
		place-items: center;
		width: 3.2rem;
		height: 3.2rem;
		border-radius: 1rem;
		background: var(--tone);
		color: var(--color-ink);
		box-shadow: 0 4px 0 0 color-mix(in oklab, var(--tone) 50%, black);
		animation: stamp 0.45s var(--ease-spring) both;
	}
	@keyframes stamp {
		from {
			transform: scale(1.8) rotate(-20deg);
			opacity: 0;
		}
	}
	.title {
		font-size: clamp(2.8rem, 14vw, 3.6rem);
		line-height: 0.9;
		font-weight: 900;
		font-stretch: 125%;
		color: var(--tone);
	}
	.pts {
		font-size: 3rem;
		line-height: 1;
		font-weight: 900;
		font-stretch: 125%;
		color: var(--color-team-yellow);
	}
	.pts.zero {
		color: var(--color-mute);
		opacity: 0.6;
	}
	.delta {
		font-size: 0.8rem;
		padding: 0.05rem 0.35rem;
		border-radius: 0.35rem;
	}
	.delta.up {
		background: var(--color-ok);
		color: var(--color-ink);
	}
	.delta.down {
		background: var(--color-alarm);
		color: var(--color-ink);
	}
	.streak {
		display: inline-flex;
		align-items: center;
		gap: 0.35rem;
		margin-top: 0.9rem;
		padding: 0.35rem 0.75rem;
		border-radius: 999px;
		background: var(--color-pop);
		color: var(--color-ink);
		font-weight: 900;
		font-size: 0.9rem;
		transform: rotate(-2deg);
		animation: drop 0.55s var(--ease-spring) 0.3s both;
	}
	@keyframes drop {
		from {
			transform: translateY(-14px) rotate(-12deg) scale(1.3);
			opacity: 0;
		}
	}
	.blitz-row {
		display: flex;
		align-items: center;
		gap: 0.6rem;
		min-height: 3rem;
		padding: 0.5rem 0.75rem;
		border-radius: 0.9rem;
		background: var(--color-ink-2);
	}
	.tag {
		padding: 0.15rem 0.5rem;
		border-radius: 0.4rem;
		font-size: 0.72rem;
		font-weight: 900;
		text-transform: uppercase;
		letter-spacing: 0.08em;
		background: var(--color-ok);
		color: var(--color-ink);
	}
	.tag.fake {
		background: var(--color-alarm);
		color: var(--color-ink);
	}
	.res-mark {
		display: grid;
		place-items: center;
		width: 1.8rem;
		height: 1.8rem;
		border-radius: 50%;
		background: var(--color-alarm);
		color: var(--color-ink);
	}
	.res-mark.ok {
		background: var(--color-ok);
		color: var(--color-ink);
	}
	.bar {
		background: linear-gradient(to top, var(--color-ink) 75%, transparent);
	}
	.chest-cta {
		animation: pulse-ring 1.6s ease-out infinite;
	}
</style>
