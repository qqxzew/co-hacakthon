<!-- Waiting screens: lobby (before start), video (eyes on the projector), getReady (quiz, before round 1). -->
<script lang="ts">
	import { onDestroy } from 'svelte';
	import { PUBLIC_API_URL } from '$app/env/public';
	import { getRestClient } from '$lib/api/rest-client';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { sound } from '$lib/game/sound';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import EmojiBar from './EmojiBar.svelte';
	import TopBar from './TopBar.svelte';

	let { game, mode }: { game: PlayerGame; mode: 'lobby' | 'video' | 'getReady' } = $props();

	let players = $state<number | null>(null);
	let wiggle = $state(false);
	let timer: ReturnType<typeof setInterval> | null = null;

	async function poll() {
		try {
			const rest = await getRestClient(fetch, PUBLIC_API_URL);
			players = (await rest.getRoom(game.code)).playerCount;
		} catch {
			/* the count is a nice-to-have */
		}
	}
	$effect(() => {
		if (mode !== 'lobby') return;
		void poll();
		timer = setInterval(poll, 5000);
		return () => {
			if (timer) clearInterval(timer);
		};
	});
	onDestroy(() => timer && clearInterval(timer));

	function poke() {
		wiggle = false;
		requestAnimationFrame(() => (wiggle = true));
		sound.play('tap');
	}
</script>

<section class="flex flex-1 flex-col">
	<TopBar {game} score={false} identity={mode === 'video'} />

	{#if mode === 'video'}
		<div class="flex flex-1 flex-col items-center justify-center px-8 text-center">
			<div class="screen" aria-hidden="true">
				<span class="beam"></span>
				<span class="play"></span>
			</div>
			<h1 class="mt-10 text-[2.4rem] leading-none font-black wide">{t.lobby.video}</h1>
		</div>
	{:else}
		<div class="flex flex-1 flex-col items-center justify-center px-6 text-center">
			<button
				type="button"
				class="me"
				class:wiggle
				onanimationend={() => (wiggle = false)}
				onclick={poke}
				aria-label={game.me?.nick}
			>
				<span class="ripple-ring" aria-hidden="true"></span>
				<span class="ripple-ring r2" aria-hidden="true"></span>
				{#if game.me}
					<Avatar avatar={game.me.avatar} cosmetics={game.me.cosmetics} size={148} title={game.me.nick} />
				{/if}
			</button>
			{#if mode === 'lobby'}
				<p class="eyebrow mt-9 text-lure">{t.lobby.ready}</p>
			{/if}
			<h1
				class="text-[2.3rem] leading-[0.95] font-black wide"
				class:mt-2={mode === 'lobby'}
				class:mt-9={mode !== 'lobby'}
			>
				{mode === 'lobby' ? game.me?.nick : t.lobby.getReady}
			</h1>
			<p class="mt-4 flex items-center gap-2 text-mute">
				{#if mode === 'lobby'}
					{t.lobby.waiting}<span class="dots" aria-hidden="true"><i></i><i></i><i></i></span>
				{/if}
			</p>
			{#if mode === 'lobby' && players !== null}
				<p class="count mt-4 num">
					<span class="pulse-dot" aria-hidden="true"></span>{t.lobby.players(players)}
				</p>
			{/if}
			{#if mode === 'lobby'}
				<p class="mt-5 max-w-[34ch] rounded-2xl border border-line bg-ink-2/70 px-4 py-3 text-xs leading-relaxed text-mute">
					{t.lobby.fictionalNote}
				</p>
			{/if}
		</div>
		<div class="sticky bottom-0 px-5 pt-4 pb-[max(1.25rem,env(safe-area-inset-bottom))]">
			<EmojiBar {game} />
		</div>
	{/if}
</section>

<style>
	.me {
		position: relative;
		display: grid;
		place-items: center;
		border-radius: 50%;
		animation: bob 3.4s ease-in-out infinite;
		-webkit-tap-highlight-color: transparent;
	}
	.me.wiggle {
		animation: wiggle 0.6s var(--ease-spring);
	}
	@keyframes bob {
		50% {
			transform: translateY(-10px);
		}
	}
	@keyframes wiggle {
		25% {
			transform: rotate(-12deg) scale(1.06);
		}
		55% {
			transform: rotate(9deg) scale(1.04);
		}
		80% {
			transform: rotate(-4deg);
		}
	}
	.ripple-ring {
		position: absolute;
		inset: -10px;
		border-radius: 50%;
		border: 2px solid var(--color-sky);
		opacity: 0;
		animation: ring 3s ease-out infinite;
	}
	.ripple-ring.r2 {
		animation-delay: 1.5s;
		border-color: var(--color-pop);
	}
	@keyframes ring {
		0% {
			transform: scale(0.9);
			opacity: 0.7;
		}
		100% {
			transform: scale(1.6);
			opacity: 0;
		}
	}
	.dots {
		display: inline-flex;
		gap: 3px;
	}
	.dots i {
		width: 5px;
		height: 5px;
		border-radius: 50%;
		background: currentColor;
		animation: blink 1.2s infinite;
	}
	.dots i:nth-child(2) {
		animation-delay: 0.2s;
	}
	.dots i:nth-child(3) {
		animation-delay: 0.4s;
	}
	@keyframes blink {
		50% {
			opacity: 0.2;
		}
	}
	.count {
		display: inline-flex;
		align-items: center;
		gap: 0.5rem;
		padding: 0.45rem 0.9rem;
		border-radius: 999px;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 1.5px var(--color-line);
		font-weight: 700;
		font-size: 0.95rem;
	}
	.pulse-dot {
		width: 0.55rem;
		height: 0.55rem;
		border-radius: 50%;
		background: var(--color-ok);
		animation: pulse-ring 1.6s ease-out infinite;
	}
	.screen {
		position: relative;
		width: 13rem;
		aspect-ratio: 16 / 10;
		border-radius: 0.9rem;
		background: var(--color-ink-2);
		box-shadow:
			inset 0 0 0 3px var(--color-line),
			0 0 0 8px color-mix(in oklab, var(--color-sky) 10%, transparent);
		overflow: hidden;
	}
	.beam {
		position: absolute;
		inset: 0;
		background: linear-gradient(
			100deg,
			transparent 30%,
			color-mix(in oklab, var(--color-sky) 30%, transparent) 50%,
			transparent 70%
		);
		animation: sweep 2.6s ease-in-out infinite;
	}
	@keyframes sweep {
		from {
			transform: translateX(-100%);
		}
		to {
			transform: translateX(100%);
		}
	}
	.play {
		position: absolute;
		left: 50%;
		top: 50%;
		width: 0;
		height: 0;
		border-left: 1.6rem solid var(--color-bone);
		border-top: 1rem solid transparent;
		border-bottom: 1rem solid transparent;
		transform: translate(-35%, -50%);
	}
</style>
