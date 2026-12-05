<!--
  Probe "boost" (urgency): an in-app browser popup on a foreign domain with a few-second countdown.
  Tapping "Aktivovat" = fell. Letting the timer run out = ignored (no call).
-->
<script lang="ts">
	import { fade, scale } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import { glue } from './text';

	type P = Extract<Probe['payload'], { kind: 'boost' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	// svelte-ignore state_referenced_locally
	const start = game.seenAt(probe.probeId);
	// svelte-ignore state_referenced_locally
	const end = Math.min(start + p.seconds * 1000, Date.parse(probe.expiresAt));
	const left = $derived(Math.max(0, end - clock.now));
	const frac = $derived(Math.min(1, left / Math.max(1, end - start)));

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
<div class="wrap">
	<div
		class="win"
		role="dialog"
		aria-modal="true"
		aria-labelledby="boost-title"
		transition:scale={{ start: 0.8, duration: 260 }}
	>
		<div class="bar">
			<span class="dot-i" aria-hidden="true">i</span>
			<span class="min-w-0 flex-1 truncate">{p.domain}</span>
			<button type="button" class="x" aria-label={t.probes.close} onclick={() => send('dismiss')}>
				<Icon name="close" size={18} stroke={2.6} />
			</button>
		</div>
		<div class="body">
			<div class="burst" aria-hidden="true"></div>
			<h2 id="boost-title" class="relative text-center text-[1.9rem] leading-[1.05] font-black wide">
				{glue(p.title)}
			</h2>
			<div class="relative mx-auto mt-5 grid size-24 place-items-center">
				<svg viewBox="0 0 40 40" class="absolute inset-0 -rotate-90" aria-hidden="true">
					<circle
						cx="20"
						cy="20"
						r="17"
						fill="none"
						stroke="currentColor"
						stroke-opacity=".25"
						stroke-width="4"
					/>
					<circle
						cx="20"
						cy="20"
						r="17"
						fill="none"
						stroke="currentColor"
						stroke-width="4"
						stroke-linecap="round"
						pathLength="100"
						stroke-dasharray="100"
						stroke-dashoffset={100 - frac * 100}
					/>
				</svg>
				<span class="text-4xl font-black num">{Math.ceil(left / 1000)}</span>
			</div>
			<button type="button" class="go" onclick={() => send('comply')}>
				<Icon name="bolt" size={22} />{t.probes.boost.activate}
			</button>
		</div>
	</div>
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
	.wrap {
		position: fixed;
		inset: 0;
		z-index: 61;
		display: grid;
		place-items: center;
		padding: 1.25rem;
	}
	.win {
		width: 100%;
		max-width: 22rem;
		border-radius: 1.2rem;
		overflow: hidden;
		background: var(--color-paper);
		box-shadow: 0 24px 60px color-mix(in oklab, black 55%, transparent);
	}
	.bar {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		padding: 0.45rem 0.45rem 0.45rem 0.8rem;
		background: var(--color-paper-3);
		color: var(--color-print-2);
		font-family: var(--font-phone);
		font-size: 14px;
	}
	.dot-i {
		display: grid;
		place-items: center;
		width: 1.1rem;
		height: 1.1rem;
		border-radius: 50%;
		border: 1.5px solid currentColor;
		font-size: 10px;
		font-weight: 700;
	}
	.x {
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 0.6rem;
		color: var(--color-print-2);
	}
	.body {
		position: relative;
		overflow: hidden;
		padding: 1.6rem 1.25rem 1.3rem;
		color: var(--color-paper);
		background: linear-gradient(160deg, var(--color-pop), var(--color-blaze));
	}
	.burst {
		position: absolute;
		left: 50%;
		top: 50%;
		width: 34rem;
		height: 34rem;
		margin: -17rem 0 0 -17rem;
		background: repeating-conic-gradient(
			from 0deg,
			color-mix(in oklab, var(--color-team-yellow) 35%, transparent) 0 8deg,
			transparent 8deg 20deg
		);
		animation: spin 9s linear infinite;
	}
	.go {
		position: relative;
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 0.4rem;
		width: 100%;
		margin-top: 1.4rem;
		min-height: 3.6rem;
		border-radius: 999px;
		background: var(--color-team-yellow);
		color: var(--color-ink);
		font-size: 1.15rem;
		font-weight: 900;
		box-shadow: 0 5px 0 color-mix(in oklab, var(--color-team-yellow) 45%, black);
		animation: throb 0.8s ease-in-out infinite;
	}
	@keyframes throb {
		50% {
			transform: scale(1.04);
		}
	}
	@media (prefers-reduced-motion: reduce) {
		.burst,
		.go {
			animation: none;
		}
	}
</style>
