<!--
  Blitz: one card at a time, swipe left = fake, right = OK (or the buttons). All marks go to the server
  at once when the last card is marked (the answer is final).
-->
<script lang="ts">
	import type { Id, Scenario } from '$lib/api/types';
	import type { Verified } from '$lib/game/player.svelte';
	import { sound } from '$lib/game/sound';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';

	interface Props {
		cards: { cardId: Id; scenario: Scenario }[];
		disabled: boolean;
		submitted: boolean;
		canVerify: boolean;
		verifying: boolean;
		verifyCostSec: number;
		verifiedCards: Record<Id, Verified>;
		onVerify: (cardId: Id) => void;
		onSubmit: (marks: { cardId: Id; fake: boolean }[]) => void;
	}
	let {
		cards,
		disabled,
		submitted,
		canVerify,
		verifying,
		verifyCostSec,
		verifiedCards,
		onVerify,
		onSubmit
	}: Props = $props();

	let marks = $state<{ cardId: Id; fake: boolean }[]>([]);
	let dx = $state(0);
	let dragging = $state(false);
	let leaving = $state<'left' | 'right' | null>(null);
	let startX = 0;

	const index = $derived(marks.length);
	const current = $derived(cards[index] ?? null);
	const verified = $derived(current ? verifiedCards[current.cardId] : undefined);
	const locked = $derived(disabled || submitted || !!leaving);

	function mark(fake: boolean) {
		if (!current || locked) return;
		leaving = fake ? 'left' : 'right';
		sound.play('whoosh');
		const id = current.cardId;
		setTimeout(() => {
			marks = [...marks, { cardId: id, fake }];
			leaving = null;
			dx = 0;
			if (marks.length === cards.length) onSubmit(marks);
		}, 220);
	}

	function undo() {
		if (submitted || !marks.length) return;
		marks = marks.slice(0, -1);
	}

	function down(e: PointerEvent) {
		if (locked) return;
		dragging = true;
		startX = e.clientX;
		(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
	}
	function move(e: PointerEvent) {
		if (dragging) dx = e.clientX - startX;
	}
	function up() {
		if (!dragging) return;
		dragging = false;
		if (dx < -70) mark(true);
		else if (dx > 70) mark(false);
		else dx = 0;
	}
</script>

<div class="deck">
	<ol class="pips" aria-label={t.round.blitz.card(Math.min(index + 1, cards.length), cards.length)}>
		{#each cards as c, i (c.cardId)}
			{@const m = marks.find((x) => x.cardId === c.cardId)}
			<li class="pip" class:now={i === index} class:fake={m?.fake === true} class:ok={m?.fake === false}></li>
		{/each}
	</ol>

	{#if current && !submitted}
		<div class="stack">
			{#each cards.slice(index + 1, index + 3) as c, i (c.cardId)}
				<div class="behind" style="--i:{i + 1}" aria-hidden="true"></div>
			{/each}
			<div
				class="swipe-card"
				class:dragging
				class:leave-left={leaving === 'left'}
				class:leave-right={leaving === 'right'}
				style="--dx:{dx}px"
				onpointerdown={down}
				onpointermove={move}
				onpointerup={up}
				onpointercancel={up}
				role="group"
				aria-roledescription={t.round.blitz.cardRole}
				aria-label={t.round.blitz.card(index + 1, cards.length)}
			>
				<span class="stamp stamp-fake" style="opacity:{Math.min(1, Math.max(0, -dx / 90))}">
					{t.round.blitz.fake}
				</span>
				<span class="stamp stamp-ok" style="opacity:{Math.min(1, Math.max(0, dx / 90))}">
					{t.round.blitz.ok}
				</span>
				{#key current.cardId}
					<ScenarioView scenario={current.scenario} size="compact" />
				{/key}
				{#if verified}
					<div class="verified">
						<Icon name="eye" size={16} />
						<span><b>{t.round.verifiedTitle}:</b> {verified.realSender}</span>
					</div>
				{/if}
			</div>
		</div>
		<p class="mt-3 text-center text-xs font-semibold text-mute">{t.round.blitz.swipeHint}</p>

		<div class="mt-3 grid grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] items-stretch gap-2">
			<button
				type="button"
				class="btn btn-alarm gap-1.5 px-2 whitespace-nowrap"
				disabled={locked}
				onclick={() => mark(true)}
			>
				<Icon name="cross" stroke={3} />{t.round.blitz.fake}
			</button>
			{#if canVerify}
				<button
					type="button"
					class="btn btn-blaze btn-sm self-center"
					disabled={locked || verifying || !!verified}
					onclick={() => onVerify(current.cardId)}
					aria-label="{t.round.verify} {t.round.verifyCost(verifyCostSec)}"
				>
					<Icon name="eye" size={20} />
				</button>
			{:else}
				<span></span>
			{/if}
			<button
				type="button"
				class="btn btn-ok gap-1.5 px-2 whitespace-nowrap"
				disabled={locked}
				onclick={() => mark(false)}
			>
				<Icon name="check" stroke={3} />{t.round.blitz.ok}
			</button>
		</div>
		{#if marks.length}
			<button type="button" class="mx-auto mt-2 block px-4 py-2 text-sm font-bold text-mute" onclick={undo}>
				<Icon name="arrow-left" size={16} class="inline -mt-0.5" />
				{t.round.blitz.undo}
			</button>
		{/if}
	{/if}
</div>

<style>
	.deck {
		touch-action: pan-y;
	}
	.pips {
		display: flex;
		gap: 0.35rem;
		justify-content: center;
		margin-bottom: 0.9rem;
	}
	.pip {
		width: 1.8rem;
		height: 0.4rem;
		border-radius: 999px;
		background: var(--color-ink-3);
	}
	.pip.now {
		background: var(--color-bone);
	}
	.pip.fake {
		background: var(--color-alarm);
	}
	.pip.ok {
		background: var(--color-ok);
	}
	.stack {
		position: relative;
	}
	.behind {
		position: absolute;
		inset: 0;
		border-radius: 1.3rem;
		background: var(--color-ink-3);
		box-shadow: inset 0 0 0 2px var(--color-line);
		transform: translateY(calc(var(--i) * 9px)) scale(calc(1 - var(--i) * 0.04));
		z-index: calc(3 - var(--i));
	}
	.swipe-card {
		position: relative;
		z-index: 5;
		border-radius: 1.3rem;
		background: var(--color-ink-2);
		padding: 0.5rem;
		box-shadow: 0 18px 40px -18px color-mix(in oklab, black 80%, transparent);
		transform: translateX(var(--dx)) rotate(calc(var(--dx) / 22 * 1deg));
		transition: transform 0.25s var(--ease-out-quint);
		cursor: grab;
		user-select: none;
		touch-action: pan-y;
	}
	.swipe-card.dragging {
		transition: none;
		cursor: grabbing;
	}
	.swipe-card.leave-left {
		transform: translateX(-140%) rotate(-18deg);
		opacity: 0;
		transition:
			transform 0.22s ease-in,
			opacity 0.22s;
	}
	.swipe-card.leave-right {
		transform: translateX(140%) rotate(18deg);
		opacity: 0;
		transition:
			transform 0.22s ease-in,
			opacity 0.22s;
	}
	.stamp {
		position: absolute;
		top: 1.2rem;
		z-index: 6;
		padding: 0.3rem 0.8rem;
		border: 3px solid currentColor;
		border-radius: 0.5rem;
		font-weight: 900;
		font-stretch: 125%;
		font-size: 1.3rem;
		text-transform: uppercase;
		pointer-events: none;
	}
	.stamp-fake {
		right: 1rem;
		color: var(--color-alarm);
		transform: rotate(10deg);
	}
	.stamp-ok {
		left: 1rem;
		color: var(--color-ok);
		transform: rotate(-10deg);
	}
	.verified {
		display: flex;
		gap: 0.5rem;
		align-items: flex-start;
		margin-top: 0.5rem;
		padding: 0.55rem 0.7rem;
		border-radius: 0.8rem;
		background: color-mix(in oklab, var(--color-sky) 18%, var(--color-ink-2));
		color: var(--color-bone);
		font-size: 0.85rem;
		line-height: 1.3;
	}
	.verified :global(svg) {
		color: var(--color-sky);
		margin-top: 0.1rem;
	}
</style>
