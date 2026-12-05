<!-- Four reactions for the projector. One per 10 s (the server drops extras); a ring shows the cooldown. -->
<script lang="ts" module>
	let lastSent = 0;
</script>

<script lang="ts">
	import { onDestroy } from 'svelte';
	import type { Emoji } from '$lib/api/types';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { sound } from '$lib/game/sound';
	import { play as t } from '$lib/i18n/cs/play';

	let { game, label = true }: { game: PlayerGame; label?: boolean } = $props();
	const COOLDOWN = 10_000;

	let now = $state(Date.now());
	let lastEmoji = $state<Emoji | null>(null);
	let floats = $state<{ id: number; emoji: Emoji; x: number }[]>([]);
	let seq = 0;
	const timer = setInterval(() => (now = Date.now()), 100);
	onDestroy(() => clearInterval(timer));

	const left = $derived(Math.max(0, lastSent + COOLDOWN - now));
	const frac = $derived(left / COOLDOWN);

	function send(e: Emoji, i: number) {
		if (left > 0) return;
		lastSent = Date.now();
		now = lastSent;
		lastEmoji = e;
		void game.react(e);
		sound.play('tap');
		const id = ++seq;
		floats = [...floats, { id, emoji: e, x: i }];
		setTimeout(() => (floats = floats.filter((f) => f.id !== id)), 1400);
	}
</script>

<div class="wrap">
	{#if label}<p class="eyebrow mb-2.5 text-center text-mute">{t.lobby.react}</p>{/if}
	<div class="bar" role="group" aria-label={t.lobby.react}>
		{#each t.emoji as e, i (e)}
			<button
				type="button"
				class="emo"
				class:cool={left > 0}
				class:last={left > 0 && lastEmoji === e}
				style="--frac:{lastEmoji === e ? frac : 0}"
				disabled={left > 0}
				aria-label={t.emojiLabels[e]}
				onclick={() => send(e, i)}
			>
				<span aria-hidden="true">{e}</span>
				{#if left > 0 && lastEmoji === e}
					<span class="secs num" aria-hidden="true">{Math.ceil(left / 1000)}</span>
				{/if}
			</button>
		{/each}
		{#each floats as f (f.id)}
			<span class="float" style="--x:{f.x}" aria-hidden="true">{f.emoji}</span>
		{/each}
	</div>
</div>

<style>
	.wrap {
		width: 100%;
	}
	.bar {
		position: relative;
		display: grid;
		grid-template-columns: repeat(4, 1fr);
		gap: 0.6rem;
	}
	.emo {
		position: relative;
		display: grid;
		place-items: center;
		height: 4rem;
		border-radius: 1.2rem;
		background: var(--color-ink-2);
		box-shadow:
			inset 0 0 0 2px var(--color-line),
			0 4px 0 0 color-mix(in oklab, var(--color-ink) 60%, black);
		font-size: 1.9rem;
		transition: transform 0.1s;
		-webkit-tap-highlight-color: transparent;
	}
	.emo:active:not(:disabled) {
		transform: translateY(3px);
	}
	.emo.cool {
		opacity: 0.4;
		filter: grayscale(0.7);
	}
	.emo.last {
		opacity: 1;
		filter: none;
	}
	.emo.last::before {
		content: '';
		position: absolute;
		inset: 0;
		padding: 3px;
		border-radius: inherit;
		background: conic-gradient(var(--color-lure) calc(var(--frac) * 360deg), transparent 0);
		-webkit-mask:
			linear-gradient(#000 0 0) content-box,
			linear-gradient(#000 0 0);
		mask:
			linear-gradient(#000 0 0) content-box,
			linear-gradient(#000 0 0);
		-webkit-mask-composite: xor;
		mask-composite: exclude;
	}
	.emo.last > span:first-child {
		opacity: 0.35;
	}
	.secs {
		position: absolute;
		font-size: 1.1rem;
		font-weight: 900;
		color: var(--color-bone);
	}
	.float {
		position: absolute;
		bottom: 3rem;
		left: calc((var(--x) + 0.5) * 25%);
		font-size: 2.2rem;
		transform: translateX(-50%);
		animation: float-up 1.4s var(--ease-out-quint) forwards;
		pointer-events: none;
	}
	@keyframes float-up {
		0% {
			opacity: 0;
			transform: translate(-50%, 10px) scale(0.6);
		}
		20% {
			opacity: 1;
		}
		100% {
			opacity: 0;
			transform: translate(-50%, -120px) scale(1.3) rotate(-12deg);
		}
	}
</style>
