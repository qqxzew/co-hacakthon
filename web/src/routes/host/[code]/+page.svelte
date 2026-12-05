<!--
  /host/[code]: the teacher's projector. Read by a class from 8 m: the stage is huge, the teacher's
  controls sit small in the bottom-right corner (ControlDock) and on the keyboard (? for the list).
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import '$lib/ui/host/projector.css';
	import type { PlayerPublic } from '$lib/api/types';
	import type { IconName } from '$lib/ui/Icon.svelte';
	import { HostGame, seedMockTokens } from '$lib/game/host.svelte';
	import { teacherToken } from '$lib/game/session';
	import { host as t } from '$lib/i18n/cs/host';
	import Bursts from '$lib/ui/host/Bursts.svelte';
	import ConfirmDialog from '$lib/ui/host/ConfirmDialog.svelte';
	import ControlDock from '$lib/ui/host/ControlDock.svelte';
	import EndedScreen from '$lib/ui/host/EndedScreen.svelte';
	import FatalScreen from '$lib/ui/host/FatalScreen.svelte';
	import Lobby from '$lib/ui/host/Lobby.svelte';
	import PausedOverlay from '$lib/ui/host/PausedOverlay.svelte';
	import QuizStage from '$lib/ui/host/QuizStage.svelte';
	import RevealSequence from '$lib/ui/host/RevealSequence.svelte';
	import ShortcutsOverlay from '$lib/ui/host/ShortcutsOverlay.svelte';
	import VideoPhase from '$lib/ui/host/VideoPhase.svelte';
	import WarmPhase from '$lib/ui/host/WarmPhase.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { vp } from '$lib/ui/host/viewport.svelte';
	import { PUBLIC_MOCK } from '$app/env/public';

	const code = (page.params.code ?? '').toUpperCase();
	const game = new HostGame(code);

	type Confirm =
		{ kind: 'kick'; player: PlayerPublic } | { kind: 'skip' } | { kind: 'reveal' } | { kind: 'end' };

	let origin = $state('');
	let teacherUrl = $state<string | null>(null);
	let confirm = $state<Confirm | null>(null);
	let help = $state(false);
	let fullscreen = $state(false);
	let wake = $state(0);
	/** Mock only: ?speed=N also speeds up the intro, so tests don't sit through 70 s. */
	let introSpeed = $state(1);

	onMount(() => {
		seedMockTokens(code, page.url.searchParams);
		origin = location.origin;
		const tt = teacherToken.get(code);
		// The teacher's phone has its own sessionStorage, so the token rides in the fragment
		// (never sent to a server, never in a log). /play reads #t= and stores it.
		teacherUrl = tt ? `${location.origin}/play/${code}#t=${encodeURIComponent(tt)}` : null;
		if (PUBLIC_MOCK) {
			const s = Number(page.url.searchParams.get('speed') ?? '1');
			introSpeed = Number.isFinite(s) && s > 0 ? s : 1;
		}
		void game.connect();
		const onFs = () => (fullscreen = !!document.fullscreenElement);
		document.addEventListener('fullscreenchange', onFs);
		return () => {
			game.dispose();
			document.removeEventListener('fullscreenchange', onFs);
		};
	});

	const joinUrl = $derived(`${origin}/play/${code}`);
	const displayUrl = $derived(`${origin.replace(/^https?:\/\//, '')}/play`);

	const quizCanAdvance = $derived(
		game.phase === 'quiz' &&
			(game.stage === 'leaderboard' ||
				(game.round !== null &&
					game.roundEnded?.roundId === game.round.roundId &&
					game.stage !== 'shop'))
	);

	const next = $derived.by((): { label: string; icon: IconName; primary?: boolean } | null => {
		switch (game.phase) {
			case 'lobby':
				return { label: t.dock.start, icon: 'play', primary: true };
			case 'video':
				return { label: t.dock.toQuiz, icon: 'skip' };
			case 'quiz':
				return quizCanAdvance ? { label: t.dock.next, icon: 'arrow-right', primary: true } : null;
			case 'reveal': {
				const last = game.reveal !== null && game.revealIndex >= game.steps.length - 1;
				return last
					? { label: t.dock.toWarm, icon: 'arrow-right', primary: true }
					: { label: t.dock.next, icon: 'arrow-right' };
			}
			case 'warm':
				return { label: t.dock.end, icon: 'stop' };
			default:
				return null;
		}
	});
	const stepLabel = $derived(
		game.phase === 'reveal' && game.reveal ? `${game.revealIndex + 1}/${game.steps.length}` : null
	);

	function advance() {
		switch (game.phase) {
			case 'lobby':
				void game.command('StartVideo');
				break;
			case 'video':
				void game.command('StartQuiz');
				break;
			case 'quiz':
				if (game.paused) void game.command('Resume');
				else if (quizCanAdvance) void game.command('SkipRound');
				else game.flash(t.errors.quizIdle, 'hint');
				break;
			case 'reveal':
				if (!game.nextRevealStep()) void game.command('StartWarm');
				break;
			case 'warm':
				confirm = { kind: 'end' };
				break;
		}
	}

	function toggleFullscreen() {
		try {
			if (document.fullscreenElement) void document.exitFullscreen();
			else void document.documentElement.requestFullscreen();
		} catch {
			/* not allowed (iframe, old browser) */
		}
	}

	function runConfirm() {
		const c = confirm;
		confirm = null;
		if (!c) return;
		if (c.kind === 'kick') void game.kick(c.player.playerId);
		else if (c.kind === 'skip') void game.command('SkipRound');
		else if (c.kind === 'reveal') void game.command('RevealNow');
		else void game.command('EndLesson');
	}

	function onKey(e: KeyboardEvent) {
		if (e.ctrlKey || e.metaKey || e.altKey || game.fatal || !game.joined) return;
		wake++;
		if (e.key === 'Escape') {
			if (help) help = false;
			else confirm = null;
			return;
		}
		// Dialogs own the keyboard (their buttons handle Enter/Tab).
		if (confirm) return;
		if (help) {
			if (e.key === '?') help = false;
			return;
		}
		const k = e.key.length === 1 ? e.key.toLowerCase() : e.key;
		switch (k) {
			case 'Enter':
				if (e.target instanceof HTMLButtonElement || e.target instanceof HTMLAnchorElement) return;
				e.preventDefault();
				advance();
				break;
			case ' ':
			case 'ArrowRight':
			case 'PageDown':
				e.preventDefault();
				advance();
				break;
			case 'ArrowLeft':
			case 'PageUp':
				if (game.phase === 'reveal') {
					e.preventDefault();
					game.prevRevealStep();
				}
				break;
			case 'p':
				if (game.phase === 'quiz') void game.togglePause();
				break;
			case 's':
				if (game.phase === 'quiz') confirm = { kind: 'skip' };
				break;
			case 'r':
				if (game.phase === 'quiz') confirm = { kind: 'reveal' };
				break;
			case 'f':
				toggleFullscreen();
				break;
			case 'm':
				game.toggleMute();
				break;
			case '?':
				help = true;
				break;
		}
	}
</script>

<svelte:head><title>{t.pageTitle} · {code}</title></svelte:head>
<svelte:window onkeydown={onKey} bind:innerWidth={vp.w} bind:innerHeight={vp.h} />

{#if game.fatal}
	<FatalScreen kind={game.fatal} {code} onRetry={() => void game.retry()} />
{:else if !game.joined}
	<main class="lake ripple projector grid h-dvh place-items-center" aria-busy="true">
		<div class="flex flex-col items-center gap-6">
			<Logo class="t-lg" />
			<p class="t-sm text-mute" role="status">{t.loading}</p>
		</div>
	</main>
{:else}
	<main class="lake ripple projector relative h-dvh w-full overflow-hidden" data-phase={game.phase}>
		{#if game.phase === 'lobby'}
			<Lobby
				{game}
				{joinUrl}
				{displayUrl}
				{teacherUrl}
				onKick={(p) => (confirm = { kind: 'kick', player: p })}
			/>
		{:else if game.phase === 'video'}
			<VideoPhase
				videoUrl={game.videoUrl}
				speed={introSpeed}
				muted={game.muted}
				onDone={() => void game.command('StartQuiz')}
			/>
		{:else if game.phase === 'quiz'}
			<QuizStage {game} />
		{:else if game.phase === 'reveal'}
			<RevealSequence {game} onAutoNext={() => game.nextRevealStep()} />
		{:else if game.phase === 'warm'}
			<WarmPhase {origin} />
		{:else}
			<EndedScreen {code} />
		{/if}

		{#if game.paused && game.phase === 'quiz'}<PausedOverlay />{/if}
		<Bursts bursts={game.bursts} />
	</main>

	<ControlDock
		{game}
		{next}
		{stepLabel}
		{fullscreen}
		{wake}
		onNext={advance}
		onPause={() => void game.togglePause()}
		onSkip={() => (confirm = { kind: 'skip' })}
		onRevealNow={() => (confirm = { kind: 'reveal' })}
		onEnd={() => (confirm = { kind: 'end' })}
		onFullscreen={toggleFullscreen}
		onMute={() => game.toggleMute()}
		onHelp={() => (help = true)}
	/>

	{#if confirm}
		{#if confirm.kind === 'kick'}
			<ConfirmDialog
				title={t.lobby.kickTitle(confirm.player.nick)}
				body={t.lobby.kickBody}
				confirmLabel={t.lobby.kickConfirm}
				cancelLabel={t.lobby.cancel}
				onConfirm={runConfirm}
				onCancel={() => (confirm = null)}
			/>
		{:else if confirm.kind === 'skip'}
			<ConfirmDialog
				title={t.confirm.skipTitle}
				confirmLabel={t.confirm.skip}
				cancelLabel={t.confirm.cancel}
				tone="lure"
				onConfirm={runConfirm}
				onCancel={() => (confirm = null)}
			/>
		{:else if confirm.kind === 'reveal'}
			<ConfirmDialog
				title={t.confirm.revealTitle}
				body={t.confirm.revealBody}
				confirmLabel={t.confirm.reveal}
				cancelLabel={t.confirm.cancel}
				tone="lure"
				onConfirm={runConfirm}
				onCancel={() => (confirm = null)}
			/>
		{:else}
			<ConfirmDialog
				title={t.confirm.endTitle}
				body={t.confirm.endBody}
				confirmLabel={t.confirm.end}
				cancelLabel={t.confirm.cancel}
				onConfirm={runConfirm}
				onCancel={() => (confirm = null)}
			/>
		{/if}
	{/if}
	{#if help}<ShortcutsOverlay onClose={() => (help = false)} />{/if}
{/if}
