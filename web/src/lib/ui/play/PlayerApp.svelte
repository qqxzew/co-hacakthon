<!--
  The kid's phone for one room: connects, joins, and picks the screen from the game state.
  Overlays (probes, incoming asks, connection, pause, toasts) sit on top of whatever screen is up.
  Late parts (probes, reveal story, warm, help, ended) are split into lazy chunks.
-->
<script lang="ts">
	import { onMount, untrack } from 'svelte';
	import { fly } from 'svelte/transition';
	import { PUBLIC_MOCK } from '$app/env/public';
	import { replaceState } from '$app/navigation';
	import { PlayerGame } from '$lib/game/player.svelte';
	import { teacherToken } from '$lib/game/session';
	import { common } from '$lib/i18n/cs/common';
	import AskSheet from './AskSheet.svelte';
	import FatalScreen from './FatalScreen.svelte';
	import Lobby from './Lobby.svelte';
	import Onboarding from './Onboarding.svelte';
	import ResultScreen from './ResultScreen.svelte';
	import RoundScreen from './RoundScreen.svelte';
	import ShopScreen from './ShopScreen.svelte';
	import StatusLayer from './StatusLayer.svelte';

	let { code }: { code: string } = $props();

	const game = new PlayerGame(untrack(() => code));

	let ProbeLayer = $state<typeof import('./ProbeLayer.svelte').default | null>(null);
	let Wrapped = $state<typeof import('./Wrapped.svelte').default | null>(null);
	let Warm = $state<typeof import('./Warm.svelte').default | null>(null);
	let HelpScreen = $state<typeof import('./HelpScreen.svelte').default | null>(null);
	let Ended = $state<typeof import('./Ended.svelte').default | null>(null);

	let lateLoading = false;
	function loadLate() {
		if (lateLoading) return;
		lateLoading = true;
		void import('./ProbeLayer.svelte').then((m) => (ProbeLayer = m.default));
		void import('./Wrapped.svelte').then((m) => (Wrapped = m.default));
		void import('./Warm.svelte').then((m) => (Warm = m.default));
		void import('./HelpScreen.svelte').then((m) => (HelpScreen = m.default));
		void import('./Ended.svelte').then((m) => (Ended = m.default));
	}

	/**
	 * Teacher link: /play/CODE#t=<token>. Only the fragment is read: it never reaches a server or an
	 * access log (a query string would). Store the token, then drop the fragment and settle on the
	 * upper-case path (/play/k7m2qx#t=… must keep its token, so this isn't a server redirect).
	 */
	function takeTeacherToken(): URLSearchParams {
		const params = new URLSearchParams(location.search);
		const tok = new URLSearchParams(location.hash.replace(/^#/, '')).get('t');
		if (tok) teacherToken.set(game.code, tok);
		const path = `/play/${game.code}`;
		if (tok || location.pathname !== path) replaceState(path + location.search, {});
		return params;
	}

	onMount(() => {
		const params = takeTeacherToken();
		void game.connect().then(() => {
			if (PUBLIC_MOCK && game.joined) void import('./dev').then((m) => m.runDevTriggers(params));
		});
		// Fetch the late chunks while the kid is still in the lobby.
		const idle = setTimeout(loadLate, 1200);
		return () => {
			clearTimeout(idle);
			game.dispose();
		};
	});

	let replay = $state(false);

	type Screen =
		| 'fatal'
		| 'connecting'
		| 'help'
		| 'onboarding'
		| 'lobby'
		| 'video'
		| 'getReady'
		| 'round'
		| 'result'
		| 'shop'
		| 'blackout'
		| 'wrapped'
		| 'warm'
		| 'ended';

	const screen = $derived.by((): Screen => {
		if (game.fatal) return 'fatal';
		if (!game.joined) return 'connecting';
		if (game.showHelp) return 'help';
		const ph = game.phase;
		if ((ph === 'lobby' || ph === 'video') && game.onboarding !== 'done') return 'onboarding';
		if (ph === 'lobby') return 'lobby';
		if (ph === 'video') return 'video';
		if (ph === 'quiz') {
			const r = game.round;
			const res = game.roundResult;
			if (r && res?.roundId !== r.roundId) return 'round';
			if (res && game.chest && !game.chest.item) return 'result';
			if (game.shop) return 'shop';
			if (res) return 'result';
			return 'getReady';
		}
		if (ph === 'reveal') return game.reveal ? 'wrapped' : 'blackout';
		if (replay && game.reveal) return 'wrapped';
		return ph === 'warm' ? 'warm' : 'ended';
	});

	// A late screen or a probe is needed now: don't wait for the idle preload.
	$effect(() => {
		if (game.probes.length || ['help', 'blackout', 'wrapped', 'warm', 'ended'].includes(screen)) loadLate();
	});

	const screenKey = $derived(
		screen === 'round'
			? `round:${game.round?.roundId}`
			: screen === 'result'
				? `result:${game.roundResult?.roundId}`
				: screen
	);

	const reduced = typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;
	const enter = { y: reduced ? 0 : 14, duration: reduced ? 0 : 260, opacity: 0 };
</script>

{#key screenKey}
	<div class="screen" in:fly={enter}>
		{#if screen === 'fatal' && game.fatal}
			<FatalScreen reason={game.fatal} code={game.code} />
		{:else if screen === 'connecting'}
			<div class="grid flex-1 place-items-center" role="status">
				<div class="flex flex-col items-center gap-4">
					<span class="spinner" aria-hidden="true"></span>
					<p class="font-bold text-mute">{common.connection.connecting}</p>
				</div>
			</div>
		{:else if screen === 'help'}
			{#if HelpScreen}<HelpScreen {game} />{/if}
		{:else if screen === 'onboarding'}
			<Onboarding {game} />
		{:else if screen === 'lobby' || screen === 'video' || screen === 'getReady'}
			<Lobby {game} mode={screen} />
		{:else if screen === 'round'}
			<RoundScreen {game} />
		{:else if screen === 'result'}
			<ResultScreen {game} />
		{:else if screen === 'shop'}
			<ShopScreen {game} />
		{:else if screen === 'blackout'}
			<div class="blackout" aria-hidden="true"></div>
		{:else if screen === 'wrapped' && game.reveal}
			{#if Wrapped}
				<Wrapped
					{game}
					reveal={game.reveal}
					onClose={game.phase === 'reveal' ? undefined : () => (replay = false)}
				/>
			{/if}
		{:else if screen === 'warm'}
			{#if Warm}<Warm
					{game}
					onReplay={game.reveal ? () => ((replay = true), game.setWrapped(0)) : undefined}
				/>{/if}
		{:else if screen === 'ended'}
			{#if Ended}<Ended
					{game}
					onReplay={game.reveal ? () => ((replay = true), game.setWrapped(0)) : undefined}
				/>{/if}
		{/if}
	</div>
{/key}

{#if ProbeLayer && game.probes.length && !game.fatal}
	<ProbeLayer {game} />
{/if}
{#if game.asks.length && !game.fatal}
	{#key game.asks[0].askId}
		<AskSheet {game} ask={game.asks[0]} />
	{/key}
{/if}
<StatusLayer {game} />

<style>
	.screen {
		display: flex;
		flex: 1;
		flex-direction: column;
		min-height: 100%;
	}
	.spinner {
		width: 2.6rem;
		height: 2.6rem;
		border-radius: 50%;
		border: 4px solid var(--color-ink-3);
		border-top-color: var(--color-lure);
		animation: spin 0.8s linear infinite;
	}
	.blackout {
		position: fixed;
		inset: 0;
		background: black;
	}
</style>
