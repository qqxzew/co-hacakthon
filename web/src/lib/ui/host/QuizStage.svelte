<!-- Quiz phase on the projector: round → results → leaderboard → (shop) → next round. -->
<script lang="ts">
	import { fade } from 'svelte/transition';
	import type { HostGame } from '$lib/game/host.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import LeaderboardView from './LeaderboardView.svelte';
	import PersonalRound from './PersonalRound.svelte';
	import RoundHeader from './RoundHeader.svelte';
	import RoundLive from './RoundLive.svelte';
	import RoundResults from './RoundResults.svelte';
	import ShopBreak from './ShopBreak.svelte';

	let { game }: { game: HostGame } = $props();

	const round = $derived(game.round);
	const ended = $derived(round && game.roundEnded?.roundId === round.roundId ? game.roundEnded : null);
	const view = $derived.by(() => {
		if (game.stage === 'shop' && game.shopEndsAt) return 'shop';
		if (game.stage === 'leaderboard' && game.leaderboard) return 'leaderboard';
		if (round && ended) return 'results';
		if (round) return 'round';
		return 'idle';
	});
	const key = $derived(`${view}:${round?.roundId ?? ''}`);
	const answered = $derived(game.answerCount?.answered ?? 0);
	const players = $derived(game.answerCount?.players ?? game.players.length);
	const lbEyebrow = $derived(round ? `${t.quiz.round} ${round.index} ${t.quiz.of} ${round.total}` : '');
</script>

{#key key}
	<div
		class="absolute inset-0 flex flex-col"
		in:fade={{ duration: 320, delay: 120 }}
		out:fade={{ duration: 160 }}
	>
		{#if view === 'round' && round}
			<RoundHeader {round} {answered} {players} live paused={game.paused} />
			{#if round.mode === 'common' && round.content}
				<RoundLive {round} />
			{:else}
				<PersonalRound {answered} {players} ended={false} seed={round.roundId} />
			{/if}
		{:else if view === 'results' && round && ended}
			<RoundHeader
				{round}
				answered={ended.answered}
				players={ended.players}
				live={false}
				paused={game.paused}
			/>
			{#if round.mode === 'common' && round.content}
				<RoundResults {round} {ended} />
			{:else}
				<PersonalRound answered={ended.answered} players={ended.players} ended seed={round.roundId} />
			{/if}
		{:else if view === 'leaderboard' && game.leaderboard}
			<LeaderboardView
				board={game.leaderboard}
				prev={game.prevLeaderboard}
				flip={game.leaderboardModifiers.includes('flip')}
				eyebrow={lbEyebrow}
			/>
		{:else if view === 'shop' && game.shopEndsAt}
			<ShopBreak endsAt={game.shopEndsAt} board={game.leaderboard} paused={game.paused} />
		{:else}
			<div class="grid flex-1 place-items-center">
				<div class="flex flex-col items-center gap-[calc(var(--u)*2)]">
					<Logo class="t-md" />
					<p class="t-huge font-black wide host-pop">{round ? t.quiz.between : t.quiz.starting}</p>
				</div>
			</div>
		{/if}
	</div>
{/key}
