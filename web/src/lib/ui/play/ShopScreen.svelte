<!-- 30 s shop break: spend points on power-ups. Cosmetics are never sold (they come at the reveal). -->
<script lang="ts">
	import type { ShopItemId } from '$lib/api/types';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Countdown from '$lib/ui/Countdown.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import TopBar from './TopBar.svelte';

	let { game }: { game: PlayerGame } = $props();

	const shop = $derived(game.shop!);
	let buying = $state<ShopItemId | null>(null);
	let bought = $state<ShopItemId | null>(null);

	const style: Record<ShopItemId, { color: string; icon: 'eye' | 'shield' | 'bolt' }> = {
		cheapVerify: { color: 'var(--color-sky)', icon: 'eye' },
		shield: { color: 'var(--color-ok)', icon: 'shield' },
		x2: { color: 'var(--color-pop)', icon: 'bolt' }
	};

	const MAX_STACK = 2;

	function owned(id: ShopItemId): number | boolean {
		if (id === 'cheapVerify') return game.inventory.cheapVerify;
		return id === 'shield' ? game.inventory.shields : game.inventory.x2;
	}

	function isSoldOut(id: ShopItemId, have: number | boolean): boolean {
		if (id === 'cheapVerify') return have === true;
		return typeof have === 'number' && have >= MAX_STACK;
	}

	async function buy(id: ShopItemId) {
		if (buying) return;
		buying = id;
		const ok = await game.buy(id);
		buying = null;
		if (ok) {
			bought = id;
			setTimeout(() => bought === id && (bought = null), 900);
		}
	}
</script>

<section class="flex flex-1 flex-col">
	<TopBar {game} />

	<div class="flex items-end justify-between gap-4 px-5 pt-3">
		<div>
			<p class="eyebrow text-team-yellow">{t.shop.eyebrow}</p>
			<h1 class="mt-1 text-[2.8rem] leading-none font-black wide">{t.shop.title}</h1>
		</div>
		<div class="flex flex-col items-center gap-1">
			<Countdown endsAt={shop.endsAt} size={56} paused={game.paused} label={t.shop.closes} />
		</div>
	</div>

	<ul class="flex flex-1 flex-col gap-3 px-5 pt-5 pb-6">
		{#each shop.items as item, i (item.itemId)}
			{@const s = style[item.itemId]}
			{@const have = owned(item.itemId)}
			{@const soldOut = isSoldOut(item.itemId, have)}
			{@const tooPoor = game.score < item.price}
			<li class="item" class:pulse={bought === item.itemId} style="--c:{s.color}; --i:{i}">
				<span class="ico"><Icon name={s.icon} size={26} stroke={2.4} /></span>
				<div class="min-w-0 flex-1">
					<p class="text-lg leading-tight font-black semiwide">{item.name}</p>
					<p class="mt-0.5 text-sm leading-snug text-mute">{t.shop.desc[item.itemId]}</p>
					{#if have}
						<p class="mt-1.5 text-xs font-black tracking-wider text-[var(--c)] uppercase">
							{t.shop.bought}{typeof have === 'number' ? ` ${have}/${MAX_STACK}` : ''}
						</p>
					{/if}
				</div>
				<button
					type="button"
					class="buy num"
					disabled={soldOut || tooPoor || !!buying || game.paused}
					onclick={() => buy(item.itemId)}
				>
					{#if buying === item.itemId}
						<span class="spin" aria-hidden="true"></span>
					{:else if soldOut}
						<Icon name="check" stroke={3} />
					{:else}
						<Icon name="coin" size={16} />{item.price}
					{/if}
					<span class="sr-only">{t.shop.buy}</span>
				</button>
			</li>
		{/each}
	</ul>
</section>

<style>
	.item {
		display: flex;
		align-items: center;
		gap: 0.85rem;
		padding: 0.95rem;
		border-radius: 1.3rem;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px color-mix(in oklab, var(--c) 35%, var(--color-line));
		animation: rise 0.45s var(--ease-out-quint) both;
		animation-delay: calc(var(--i) * 0.07s);
	}
	.item.pulse {
		animation: bump 0.5s var(--ease-spring);
	}
	@keyframes bump {
		40% {
			transform: scale(1.04);
		}
	}
	.ico {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 3.2rem;
		height: 3.2rem;
		border-radius: 1rem;
		background: var(--c);
		color: var(--color-ink);
		transform: rotate(-4deg);
	}
	.buy {
		display: inline-flex;
		align-items: center;
		justify-content: center;
		gap: 0.3rem;
		flex-shrink: 0;
		min-width: 4.8rem;
		height: 3rem;
		padding: 0 0.8rem;
		border-radius: 0.9rem;
		background: var(--color-team-yellow);
		color: var(--color-ink);
		font-weight: 900;
		box-shadow: 0 4px 0 0 color-mix(in oklab, var(--color-team-yellow) 50%, black);
		transition: transform 0.08s;
	}
	.buy:active:not(:disabled) {
		transform: translateY(3px);
		box-shadow: 0 1px 0 0 color-mix(in oklab, var(--color-team-yellow) 50%, black);
	}
	.buy:disabled {
		opacity: 0.4;
		filter: saturate(0.3);
	}
	.spin {
		width: 1.1rem;
		height: 1.1rem;
		border-radius: 50%;
		border: 2.5px solid currentColor;
		border-right-color: transparent;
		animation: spin 0.7s linear infinite;
	}
</style>
