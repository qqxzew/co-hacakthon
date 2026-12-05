<!--
  The teacher's controls: one quiet strip in the bottom-right corner. It fades back after a few
  seconds without the mouse and wakes on hover, focus or any shortcut.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import Icon, { type IconName } from '$lib/ui/Icon.svelte';
	import { clock, formatClock } from '$lib/game/clock.svelte';
	import type { HostGame } from '$lib/game/host.svelte';
	import { host as t } from '$lib/i18n/cs/host';

	interface Props {
		game: HostGame;
		next: { label: string; icon: IconName; primary?: boolean } | null;
		stepLabel?: string | null;
		fullscreen: boolean;
		wake: number;
		onNext: () => void;
		onPause: () => void;
		onSkip: () => void;
		onRevealNow: () => void;
		onEnd: () => void;
		onFullscreen: () => void;
		onMute: () => void;
		onHelp: () => void;
	}
	let {
		game,
		next,
		stepLabel = null,
		fullscreen,
		wake,
		onNext,
		onPause,
		onSkip,
		onRevealNow,
		onEnd,
		onFullscreen,
		onMute,
		onHelp
	}: Props = $props();

	let awake = $state(true);
	let hovering = $state(false);
	let timer: ReturnType<typeof setTimeout> | null = null;

	function poke() {
		awake = true;
		if (timer) clearTimeout(timer);
		timer = setTimeout(() => (awake = false), 3500);
	}
	onMount(() => {
		poke();
		window.addEventListener('pointermove', poke, { passive: true });
		return () => {
			window.removeEventListener('pointermove', poke);
			if (timer) clearTimeout(timer);
		};
	});
	$effect(() => {
		void wake;
		poke();
	});

	const quiz = $derived(game.phase === 'quiz');
	const statusTone = $derived(
		game.status === 'connected' ? 'bg-ok' : game.status === 'disconnected' ? 'bg-alarm' : 'bg-blaze'
	);
	const quizLeft = $derived(quiz && game.phaseEndsAt ? clock.until(game.phaseEndsAt) : null);
	const dim = $derived(!awake && !hovering && !game.error && game.status === 'connected');
</script>

{#snippet tool(
	icon: IconName,
	label: string,
	onclick: () => void,
	opts: { active?: boolean; danger?: boolean } = {}
)}
	<button
		type="button"
		class="tool"
		class:active={opts.active}
		class:danger={opts.danger}
		aria-label={label}
		title={label}
		disabled={game.busy}
		{onclick}
	>
		<Icon name={icon} size={20} />
	</button>
{/snippet}

<div
	class="dock fixed right-4 bottom-4 z-50 flex flex-col items-end gap-2"
	class:dim
	role="toolbar"
	aria-label={t.dock.label}
	tabindex="-1"
	onpointerenter={() => (hovering = true)}
	onpointerleave={() => (hovering = false)}
	onfocusin={() => (hovering = true)}
	onfocusout={() => (hovering = false)}
>
	{#if game.error}
		<p
			class="max-w-sm rounded-xl border px-4 py-2.5 text-sm font-semibold {game.errorTone === 'hint'
				? 'border-line bg-ink-2 text-bone'
				: 'border-alarm/40 bg-alarm-deep/90 text-white'}"
			role={game.errorTone === 'hint' ? 'status' : 'alert'}
		>
			{game.error}
		</p>
	{/if}
	{#if game.status !== 'connected'}
		<p class="flex items-center gap-2 rounded-xl bg-ink-2/95 px-3 py-2 text-sm text-bone" role="status">
			<span class="size-2.5 rounded-full {statusTone} animate-pulse"></span>{t.dock.status[game.status]}
		</p>
	{/if}

	<div class="bar flex items-center gap-1 rounded-2xl border p-1.5">
		<span
			class="dot mx-1.5 size-2.5 shrink-0 rounded-full {statusTone}"
			title={t.dock.status[game.status]}
			aria-label={t.dock.status[game.status]}
			role="img"
		></span>
		{#if quizLeft !== null && Number.isFinite(quizLeft)}
			<span class="num mr-1 hidden text-xs text-bone sm:inline" title={t.dock.quizLeft}>
				{formatClock(quizLeft)} <span class="text-mute">{t.dock.quizLeft}</span>
			</span>
		{/if}
		{#if stepLabel}
			<span class="num mr-1 text-xs font-bold text-mute">{stepLabel}</span>
		{/if}

		{#if quiz}
			{@render tool(game.paused ? 'play' : 'pause', game.paused ? t.dock.resume : t.dock.pause, onPause, {
				active: game.paused
			})}
			{@render tool('skip', t.dock.skip, onSkip)}
			{@render tool('eye', t.dock.revealNow, onRevealNow)}
		{/if}
		{@render tool(fullscreen ? 'shrink' : 'expand', t.dock.fullscreen, onFullscreen, { active: fullscreen })}
		{@render tool(game.muted ? 'volume-off' : 'volume', game.muted ? t.dock.unmute : t.dock.mute, onMute, {
			active: game.muted
		})}
		{@render tool('question', t.dock.help, onHelp)}
		{#if game.phase !== 'ended'}
			{@render tool('stop', t.dock.end, onEnd, { danger: true })}
		{/if}

		{#if next}
			<button
				type="button"
				class="btn btn-sm ml-1 {next.primary ? '' : 'btn-bone'}"
				disabled={game.busy}
				onclick={onNext}
			>
				{next.label}<Icon name={next.icon} size={18} />
			</button>
		{/if}
	</div>
</div>

<style>
	/* Idle: the strip's background and the secondary tools fade back; the clock and the primary
	   button stay at full strength so the teacher can still read and hit them. */
	.bar {
		border-color: color-mix(in oklab, var(--color-line) 70%, transparent);
		background: color-mix(in oklab, var(--color-ink-2) 92%, transparent);
		box-shadow: 0 10px 40px -12px rgb(0 0 0 / 0.8);
		backdrop-filter: blur(4px);
		transition:
			background 0.6s ease,
			border-color 0.6s ease,
			box-shadow 0.6s ease;
	}
	.dim .bar {
		border-color: transparent;
		background: color-mix(in oklab, var(--color-ink-2) 35%, transparent);
		box-shadow: none;
	}
	.tool,
	.dot {
		transition:
			opacity 0.6s ease,
			background 0.15s,
			color 0.15s;
	}
	.dim .tool,
	.dim .dot {
		opacity: 0.5;
	}
	.tool {
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 0.8rem;
		color: var(--color-mute);
	}
	.tool:hover:not(:disabled) {
		background: var(--color-ink-3);
		color: var(--color-bone);
	}
	.tool.active {
		color: var(--color-lure);
		background: color-mix(in oklab, var(--color-lure) 12%, transparent);
	}
	.tool.danger:hover:not(:disabled) {
		color: var(--color-alarm);
	}
	.tool:disabled {
		opacity: 0.4;
	}
</style>
