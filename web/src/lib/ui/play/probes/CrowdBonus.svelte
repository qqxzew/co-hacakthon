<!--
  Probe "crowdBonus" (crowd): "1 284 players from other schools already took it, 0:45 left".
  Taking it = fell. Letting it run out = ignored (no call).
-->
<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import { clock, formatClock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import { glue } from './text';

	type P = Extract<Probe['payload'], { kind: 'crowdBonus' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	// svelte-ignore state_referenced_locally
	const end = Math.min(game.seenAt(probe.probeId) + p.countdownSec * 1000, Date.parse(probe.expiresAt));
	const left = $derived(Math.max(0, end - clock.now));

	let sent = false;
	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'comply') game.toast(t.probes.afterComply);
	}

	$effect(() => {
		if (left <= 0 && !game.paused && !sent) {
			sent = true;
			game.dropProbe(probe.probeId);
		}
	});
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>
<div
	class="sheet"
	role="dialog"
	aria-modal="true"
	aria-labelledby="crowd-text"
	transition:fly={{ y: 380, duration: 320 }}
>
	<button type="button" class="x" aria-label={t.probes.close} onclick={() => send('dismiss')}>
		<Icon name="close" size={18} stroke={2.6} />
	</button>
	<div class="top">
		<span class="live" aria-hidden="true"></span>
		<span class="text-xs font-black tracking-wider uppercase">{t.probes.crowd.left}</span>
		<span class="timer num">{formatClock(left).padStart(4, '0:')}</span>
	</div>
	<p id="crowd-text" class="px-1 pt-4 text-[1.25rem] leading-snug font-bold">{glue(p.text)}</p>
	<button type="button" class="btn btn-lg mt-5 w-full take" onclick={() => send('comply')}>
		{t.probes.crowd.take}
	</button>
</div>

<style>
	.scrim {
		position: fixed;
		inset: 0;
		z-index: 60;
		/* ink, blurred and desaturated: bright lure and yellow behind it turn navy, not olive */
		background: color-mix(in oklab, var(--color-ink) 80%, transparent);
		backdrop-filter: blur(6px) saturate(0.3);
		-webkit-backdrop-filter: blur(6px) saturate(0.3);
	}
	.sheet {
		position: fixed;
		z-index: 61;
		left: 0;
		right: 0;
		bottom: 0;
		padding: 1rem 1.1rem max(1.1rem, env(safe-area-inset-bottom));
		border-radius: 1.8rem 1.8rem 0 0;
		background: var(--color-ink-2);
	}
	.top {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		margin-right: 3rem;
		padding: 0.8rem 1rem;
		border-radius: 1.1rem;
		color: var(--color-ink);
		background: linear-gradient(100deg, var(--color-blaze), var(--color-team-yellow));
	}
	.timer {
		margin-left: auto;
		font-size: 1.6rem;
		line-height: 1;
		font-weight: 900;
	}
	.live {
		width: 0.65rem;
		height: 0.65rem;
		border-radius: 50%;
		background: var(--color-alarm);
		animation: blink 1s steps(2) infinite;
	}
	@keyframes blink {
		50% {
			opacity: 0.25;
		}
	}
	.x {
		position: absolute;
		top: 1.15rem;
		right: 1rem;
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--color-mute);
	}
	.take {
		--btn-bg: var(--color-team-yellow);
		animation: pulse-ring 1.6s ease-out infinite;
	}
</style>
