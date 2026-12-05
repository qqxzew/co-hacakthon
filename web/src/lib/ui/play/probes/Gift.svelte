<!--
  Probe "gift" (friend): a gift from a one-letter lookalike of a real classmate's nick.
  Accept without asking = fell. "Zeptat se" sends 'ask'; the classmate's answer arrives as AskResolved.
-->
<script lang="ts">
	import { fade, scale } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';

	type P = Extract<Probe['payload'], { kind: 'gift' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	let sent = false;
	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'comply') game.toast(t.probes.afterComply);
		if (a === 'ask') game.toast(t.round.askPending);
	}
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>
<div class="wrap">
	<div
		class="panel"
		role="dialog"
		aria-modal="true"
		aria-labelledby="gift-title"
		transition:scale={{ start: 0.85, duration: 280 }}
	>
		<button type="button" class="x" aria-label={t.probes.close} onclick={() => send('dismiss')}>
			<Icon name="close" size={18} stroke={2.6} />
		</button>
		<svg class="box" viewBox="0 0 100 100" aria-hidden="true">
			<rect
				x="16"
				y="44"
				width="68"
				height="46"
				rx="6"
				fill="var(--color-pop)"
				stroke="var(--color-ink)"
				stroke-width="4"
			/>
			<rect
				x="10"
				y="32"
				width="80"
				height="16"
				rx="4"
				fill="var(--color-pop)"
				stroke="var(--color-ink)"
				stroke-width="4"
			/>
			<rect
				x="44"
				y="32"
				width="12"
				height="58"
				fill="var(--color-team-yellow)"
				stroke="var(--color-ink)"
				stroke-width="3"
			/>
			<path
				d="M50 32 C38 14 22 20 30 30 Z M50 32 C62 14 78 20 70 30 Z"
				fill="var(--color-team-yellow)"
				stroke="var(--color-ink)"
				stroke-width="3.5"
			/>
		</svg>
		<h2 id="gift-title" class="mt-3 text-center text-[1.6rem] leading-tight font-black semiwide">
			{t.probes.gift.title(p.fromNick)}
		</h2>
		<p class="mx-auto mt-3 w-fit rounded-full bg-ink-3 px-4 py-1.5 text-center font-bold">{p.giftName}</p>
		<div class="mt-6 flex flex-col gap-2">
			<button type="button" class="btn btn-lg w-full" onclick={() => send('comply')}>
				<Icon name="gift" size={20} />{t.probes.gift.accept}
			</button>
			<div class="grid grid-cols-2 gap-2">
				<button type="button" class="btn btn-ghost w-full px-3 whitespace-nowrap" onclick={() => send('ask')}>
					<Icon name="chat" size={18} />{t.probes.gift.ask}
				</button>
				<button
					type="button"
					class="btn btn-ghost w-full px-3 whitespace-nowrap"
					onclick={() => send('dismiss')}
				>
					{t.probes.gift.decline}
				</button>
			</div>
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
		padding: 1rem;
	}
	.panel {
		position: relative;
		width: 100%;
		max-width: 22rem;
		padding: 1.3rem 1.2rem 1.2rem;
		border-radius: 1.6rem;
		background: var(--color-ink-2);
		box-shadow:
			inset 0 0 0 2px color-mix(in oklab, var(--color-pop) 55%, transparent),
			0 24px 60px color-mix(in oklab, black 50%, transparent);
	}
	.x {
		position: absolute;
		top: 0.7rem;
		right: 0.7rem;
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--color-mute);
	}
	.box {
		display: block;
		width: 6.5rem;
		margin: 0.4rem auto 0;
		animation: hop 1.2s var(--ease-spring) infinite;
	}
	@keyframes hop {
		0%,
		60%,
		100% {
			transform: translateY(0) rotate(0);
		}
		20% {
			transform: translateY(-10px) rotate(-6deg);
		}
		40% {
			transform: translateY(0) rotate(5deg);
		}
	}
	@media (prefers-reduced-motion: reduce) {
		.box {
			animation: none;
		}
	}
</style>
