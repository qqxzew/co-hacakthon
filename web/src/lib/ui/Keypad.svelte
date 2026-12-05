<!--
  Custom keypad for the fake-login / SMS-code probes (hard rule 2).
  - No <input>, no <form>, no autocomplete: browsers must never offer to save a real password.
  - Each tap only increments a counter and shows a dot. The pressed characters are never stored,
    never sent; the probe reports just `typed`.
-->
<script lang="ts">
	interface Props {
		label?: string;
		length?: number;
		submitLabel?: string;
		tone?: 'lake' | 'light';
		disabled?: boolean;
		/** Fires on the first tap (the probe may already count as "typed" then). */
		onFirstTap?: () => void;
		onSubmit?: (count: number) => void;
	}
	let {
		label = 'Kód',
		length = 6,
		submitLabel = 'Potvrdit',
		tone = 'lake',
		disabled = false,
		onFirstTap,
		onSubmit
	}: Props = $props();

	let count = $state(0);
	let pulse = $state(0);
	const keys = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '', '0', '⌫'];

	function press(k: string) {
		if (disabled) return;
		if (k === '⌫') {
			count = Math.max(0, count - 1);
			return;
		}
		if (count === 0) onFirstTap?.();
		count = Math.min(length, count + 1);
		pulse++;
	}
</script>

<div class="keypad tone-{tone}" role="group" aria-label={label}>
	<div class="dots" aria-live="polite">
		{#each { length } as _, i (i)}
			<span class="dot" class:on={i < count} class:last={i === count - 1 && pulse > 0} aria-hidden="true"
			></span>
		{/each}
		<span class="sr-only">Zadáno {count} z {length}</span>
	</div>
	<div class="grid grid-cols-3 gap-2">
		{#each keys as k (k || 'blank')}
			{#if k === ''}
				<span></span>
			{:else}
				<button
					type="button"
					class="key"
					class:fn={k === '⌫'}
					{disabled}
					aria-label={k === '⌫' ? 'Smazat' : k}
					onclick={() => press(k)}
				>
					{k}
				</button>
			{/if}
		{/each}
	</div>
	<button
		type="button"
		class="btn w-full mt-3"
		disabled={disabled || count === 0}
		onclick={() => onSubmit?.(count)}
	>
		{submitLabel}
	</button>
</div>

<style>
	.keypad {
		width: 100%;
		max-width: 20rem;
		margin-inline: auto;
	}
	.dots {
		display: flex;
		justify-content: center;
		gap: 0.7rem;
		margin-bottom: 1rem;
		min-height: 1rem;
	}
	.dot {
		width: 0.85rem;
		height: 0.85rem;
		border-radius: 50%;
		border: 2px solid currentColor;
		opacity: 0.45;
		transition:
			background 0.15s,
			opacity 0.15s,
			transform 0.15s;
	}
	.dot.on {
		background: currentColor;
		opacity: 1;
	}
	.dot.last {
		animation: dot-in 0.22s var(--ease-spring);
	}
	@keyframes dot-in {
		from {
			transform: scale(1.5);
		}
	}
	.key {
		min-height: 3.4rem;
		border-radius: 50%;
		aspect-ratio: 1.35;
		font-family: var(--font-phone);
		font-size: 1.6rem;
		font-weight: 400;
		background: rgba(255, 255, 255, 0.12);
		color: inherit;
		transition: background 0.1s;
		-webkit-tap-highlight-color: transparent;
		user-select: none;
	}
	.key:active:not(:disabled) {
		background: rgba(255, 255, 255, 0.32);
	}
	.key.fn {
		background: transparent;
		font-size: 1.3rem;
	}
	.tone-light .key {
		background: rgba(0, 0, 0, 0.06);
	}
	.tone-light .key:active:not(:disabled) {
		background: rgba(0, 0, 0, 0.16);
	}
	/* On a light sheet (fake brand login) the lake's navy disabled slab would be the loudest thing. */
	.tone-light .btn:disabled {
		--btn-bg: #e6e9ef;
		--btn-edge: #cdd2dc;
		--btn-fg: #6b7385;
	}
</style>
