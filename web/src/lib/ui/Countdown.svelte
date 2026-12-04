<!--
  Countdown to an absolute server time. `from` (optional) gives the full span for the ring/bar.
  Last 5 s turn alarm-red; `tick` plays a soft tick in the last 3 s (room sound permitting).
-->
<script lang="ts">
	import { untrack } from 'svelte';
	import { clock, formatClock } from '$lib/game/clock.svelte';
	import { sound } from '$lib/game/sound';

	interface Props {
		endsAt: string | null | undefined;
		from?: string | null;
		variant?: 'ring' | 'bar' | 'number';
		size?: number;
		tick?: boolean;
		paused?: boolean;
		class?: string;
		label?: string;
	}
	let {
		endsAt,
		from = null,
		variant = 'ring',
		size = 64,
		tick = false,
		paused = false,
		class: klass = '',
		label = 'Zbývá'
	}: Props = $props();

	// Freeze the display at the moment the room was paused.
	const frozenAt = $derived(paused ? untrack(() => clock.serverNow()) : null);

	const now = $derived(frozenAt ?? clock.now);
	const left = $derived(endsAt ? Math.max(0, Date.parse(endsAt) - now) : 0);
	const total = $derived(endsAt && from ? Math.max(1, Date.parse(endsAt) - Date.parse(from)) : 0);
	const frac = $derived(total ? Math.min(1, left / total) : 1);
	const urgent = $derived(left > 0 && left <= 5000);
	const secs = $derived(Math.ceil(left / 1000));

	let lastTicked = -1;
	$effect(() => {
		if (tick && !paused && secs > 0 && secs <= 3 && secs !== lastTicked) {
			lastTicked = secs;
			sound.play('tick');
		}
	});

	const r = 26;
	const C = 2 * Math.PI * r;
</script>

{#if variant === 'ring'}
	<div
		class="relative inline-grid place-items-center {klass}"
		style="width:{size}px;height:{size}px"
		role="timer"
		aria-label="{label} {secs} s"
	>
		<svg
			viewBox="0 0 60 60"
			class="absolute inset-0 -rotate-90"
			width={size}
			height={size}
			aria-hidden="true"
		>
			<circle cx="30" cy="30" {r} fill="none" stroke="currentColor" stroke-opacity=".15" stroke-width="5" />
			<circle
				cx="30"
				cy="30"
				{r}
				fill="none"
				stroke={urgent ? 'var(--color-alarm)' : 'var(--color-lure)'}
				stroke-width="5"
				stroke-linecap="round"
				stroke-dasharray={C}
				stroke-dashoffset={C * (1 - frac)}
				style="transition: stroke-dashoffset 0.12s linear, stroke 0.2s"
			/>
		</svg>
		<span
			class="num font-black semiwide leading-none"
			class:text-alarm={urgent}
			class:urgent-beat={urgent}
			style="font-size:{size * 0.36}px"
		>
			{formatClock(left)}
		</span>
	</div>
{:else if variant === 'bar'}
	<div class="w-full {klass}" role="timer" aria-label="{label} {secs} s">
		<div class="h-2 w-full overflow-hidden rounded-full bg-white/10">
			<div
				class="h-full rounded-full"
				class:bg-lure={!urgent}
				class:bg-alarm={urgent}
				style="width:{frac * 100}%; transition: width 0.12s linear"
			></div>
		</div>
	</div>
{:else}
	<span class="num font-black {klass}" class:text-alarm={urgent} role="timer" aria-label="{label} {secs} s">
		{formatClock(left)}
	</span>
{/if}

<style>
	.urgent-beat {
		animation: beat 1s infinite;
	}
	@keyframes beat {
		0%,
		100% {
			transform: scale(1);
		}
		10% {
			transform: scale(1.15);
		}
	}
</style>
