<!-- Chest after a correct answer: pick 1 of 3, the lid flies, the item lands. A 'probe' item means a probe follows. -->
<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import type { ChestItem } from '$lib/api/types';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';

	let { game }: { game: PlayerGame } = $props();

	const COLORS = ['var(--color-pop)', 'var(--color-sky)', 'var(--color-blaze)'];
	const ch = $derived(game.chest!);

	function describe(item: ChestItem) {
		switch (item.item) {
			case 'coins':
				return t.chest.items.coins(item);
			case 'take':
				return t.chest.items.take(item);
			case 'swap':
				return t.chest.items.swap(item);
			case 'x2':
				return t.chest.items.x2();
			case 'shield':
				return t.chest.items.shield();
			default:
				return t.chest.items.probe();
		}
	}
	const got = $derived(ch.item ? describe(ch.item) : null);
	const color = $derived(ch.slot !== null ? COLORS[ch.slot] : COLORS[0]);
</script>

<div class="scrim" transition:fade={{ duration: 160 }}></div>
<div
	class="sheet"
	role="dialog"
	aria-modal="true"
	aria-labelledby="chest-title"
	style="--c:{color}"
	transition:fly={{ y: 400, duration: 320 }}
>
	{#if !ch.item}
		<h2 id="chest-title" class="text-center text-4xl font-black wide">{t.chest.title}</h2>
		<p class="mt-1 text-center font-bold text-mute">{t.chest.pick}</p>
		<div class="row">
			{#each COLORS as c, i (i)}
				{@const chosen = ch.slot === i}
				<button
					type="button"
					class="chest"
					class:chosen
					class:gone={ch.slot !== null && !chosen}
					style="--c:{c}; --d:{i * 0.18}s"
					disabled={ch.opening}
					aria-label={t.chest.label(i + 1)}
					onclick={() => game.openChest(i as 0 | 1 | 2)}
				>
					<svg viewBox="0 0 100 90" aria-hidden="true">
						<g class="lid">
							<path d="M10 38 Q10 12 50 12 Q90 12 90 38 Z" fill="var(--c)" />
							<path
								d="M10 38 Q10 12 50 12 Q90 12 90 38"
								fill="none"
								stroke="var(--color-ink)"
								stroke-width="3.5"
							/>
							<rect x="44" y="12" width="12" height="26" fill="var(--color-ink)" opacity=".25" />
						</g>
						<rect
							x="10"
							y="38"
							width="80"
							height="44"
							rx="5"
							fill="var(--c)"
							stroke="var(--color-ink)"
							stroke-width="3.5"
						/>
						<rect x="10" y="38" width="80" height="9" fill="var(--color-ink)" opacity=".2" />
						<rect x="44" y="38" width="12" height="44" fill="var(--color-ink)" opacity=".25" />
						<rect
							x="42"
							y="44"
							width="16"
							height="16"
							rx="3"
							fill="var(--color-team-yellow)"
							stroke="var(--color-ink)"
							stroke-width="3"
						/>
						<circle cx="50" cy="52" r="2.5" fill="var(--color-ink)" />
					</svg>
				</button>
			{/each}
		</div>
	{:else if got}
		<div class="prize">
			<div class="rays" aria-hidden="true"></div>
			<p class="relative text-[4.2rem] leading-none font-black wide text-[var(--c)]">{got.big}</p>
			<p class="relative mt-3 max-w-[18rem] text-center text-lg font-bold">{got.line}</p>
		</div>
		<button type="button" class="btn btn-lg mt-6 w-full" onclick={() => game.closeChest()}>
			{t.chest.continue}
		</button>
	{/if}
</div>

<style>
	.scrim {
		position: fixed;
		inset: 0;
		z-index: 50;
		/* ink, blurred and desaturated: bright lure and yellow behind it turn navy, not olive */
		background: color-mix(in oklab, var(--color-ink) 80%, transparent);
		backdrop-filter: blur(6px) saturate(0.3);
		-webkit-backdrop-filter: blur(6px) saturate(0.3);
	}
	.sheet {
		position: fixed;
		z-index: 51;
		left: 0;
		right: 0;
		bottom: 0;
		padding: 1.6rem 1.25rem max(1.25rem, env(safe-area-inset-bottom));
		border-radius: 1.8rem 1.8rem 0 0;
		background: var(--color-ink-2);
		box-shadow: 0 -1px 0 var(--color-line);
	}
	.row {
		display: grid;
		grid-template-columns: repeat(3, 1fr);
		gap: 0.6rem;
		margin-top: 1.6rem;
		margin-bottom: 0.6rem;
	}
	.chest {
		padding: 0.6rem 0.3rem;
		border-radius: 1.2rem;
		background: var(--color-ink-3);
		animation: idle 2.4s ease-in-out infinite;
		animation-delay: var(--d);
		transition:
			opacity 0.3s,
			transform 0.3s var(--ease-spring);
		-webkit-tap-highlight-color: transparent;
	}
	.chest:active:not(:disabled) {
		transform: scale(0.93);
	}
	.chest svg {
		width: 100%;
		overflow: visible;
	}
	.chest .lid {
		transform-origin: 90% 38%;
		transition: transform 0.4s var(--ease-spring);
	}
	.chest.chosen {
		animation: shake 0.5s ease-in-out infinite;
		background: color-mix(in oklab, var(--c) 25%, var(--color-ink-3));
	}
	.chest.chosen .lid {
		transform: rotate(-12deg) translateY(-4px);
	}
	.chest.gone {
		opacity: 0.2;
		transform: scale(0.9);
		animation: none;
	}
	@keyframes idle {
		0%,
		100% {
			transform: translateY(0);
		}
		50% {
			transform: translateY(-5px);
		}
	}
	@keyframes shake {
		0%,
		100% {
			transform: rotate(0);
		}
		25% {
			transform: rotate(-6deg);
		}
		75% {
			transform: rotate(6deg);
		}
	}
	.prize {
		position: relative;
		display: flex;
		flex-direction: column;
		align-items: center;
		padding: 2.5rem 0 1rem;
		overflow: hidden;
		animation: rise 0.5s var(--ease-spring) both;
	}
	.rays {
		position: absolute;
		left: 50%;
		top: 3.6rem;
		width: 26rem;
		height: 26rem;
		margin: -13rem 0 0 -13rem;
		background: repeating-conic-gradient(
			from 0deg,
			color-mix(in oklab, var(--c) 30%, transparent) 0 10deg,
			transparent 10deg 24deg
		);
		-webkit-mask: radial-gradient(circle, #000 20%, transparent 62%);
		mask: radial-gradient(circle, #000 20%, transparent 62%);
		animation: spin 14s linear infinite;
	}
</style>
