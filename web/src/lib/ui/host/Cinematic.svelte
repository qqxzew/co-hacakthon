<!--
  The intro when the room has no video file: ~62 s, dark, built from SVG/CSS, no narration.
  Phone notifications pile up, a lure with a notification badge sinks in dark water, title.
  The words "podvod"/"scam" never appear. `speed` > 1 compresses it (mock tests only).
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { fade, fly } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import Logo from '$lib/ui/Logo.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import Lure from './Lure.svelte';

	interface Props {
		speed?: number;
		onDone: () => void;
	}
	let { speed = 1, onDone }: Props = $props();

	const TOTAL = 62;
	const lockDate = new Date().toLocaleDateString('cs-CZ', { weekday: 'long', day: 'numeric', month: 'long' });
	const PUSH = [4, 6.6, 8.8, 10.6, 12, 13.1, 14, 14.7];

	let s = $state(0);
	let reduced = $state(false);
	let done = false;

	onMount(() => {
		reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
		const start = performance.now();
		let raf = 0;
		const loop = (now: number) => {
			s = ((now - start) / 1000) * speed;
			if (s >= TOTAL) {
				if (!done) {
					done = true;
					onDone();
				}
				return;
			}
			raf = requestAnimationFrame(loop);
		};
		raf = requestAnimationFrame(loop);
		return () => cancelAnimationFrame(raf);
	});

	const d = (ms: number) => (reduced ? 0 : ms / Math.max(1, speed / 2));
	const between = (a: number, b: number) => s >= a && s < b;

	const pushed = $derived(PUSH.filter((p) => s >= p).length);
	const notes = $derived(t.video.notifications.slice(0, pushed).reverse());
	const lureY = $derived(Math.min(1, Math.max(0, (s - 21.5) / 14)));
	const tug = $derived(between(41, 42.2));
	// Each new notification makes the phone buzz.
	let phoneEl: HTMLDivElement | undefined = $state();
	$effect(() => {
		if (pushed > 0 && phoneEl && !reduced)
			phoneEl.animate(
				[
					{ transform: 'translateX(0)' },
					{ transform: 'translateX(-4px)' },
					{ transform: 'translateX(4px)' },
					{ transform: 'translateX(-3px)' },
					{ transform: 'translateX(0)' }
				],
				{ duration: 320 }
			);
	});
	const hue = (name: string) => {
		let h = 0;
		for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) % 360;
		return h;
	};
</script>

<div class="absolute inset-0 overflow-hidden bg-black text-bone" aria-hidden="true">
	<!-- Scene A: the phone fills up -->
	{#if between(2.5, 21.5)}
		<div class="absolute inset-0" transition:fade={{ duration: d(900) }}>
			<div
				class="phone absolute top-1/2 left-1/2 h-[86%] -translate-x-1/2 -translate-y-1/2"
				bind:this={phoneEl}
			>
				{#key pushed}<span class="buzzer"></span>{/key}
				<div class="screen">
					<p class="lock-time num">21:47</p>
					<p class="lock-date">{lockDate}</p>
					<ul class="stack">
						{#each notes as n, i (n.text)}
							<li
								class="note"
								class:dim={s > 16.5 && i > 0}
								class:lift={s > 16.5 && i === 0}
								in:fly={{ y: -40, duration: d(420), easing: cubicOut }}
							>
								<span class="note-icon" style="--h:{hue(n.app)}">{n.app.slice(0, 1)}</span>
								<span class="min-w-0 flex-1">
									<span class="note-top"><b>{n.app}</b><i>{t.video.now}</i></span>
									<span class="note-title">{n.title}</span>
									<span class="note-text">{n.text}</span>
								</span>
							</li>
						{/each}
					</ul>
				</div>
			</div>
		</div>
	{/if}

	<!-- Scene B: the lure sinks -->
	{#if between(21.5, 46)}
		<div class="water absolute inset-0" transition:fade={{ duration: d(1400) }}>
			<div class="rays"></div>
			{#each Array.from({ length: 22 }, (_, i) => i) as i (i)}
				<span
					class="bubble"
					style="left:{(i * 37) % 100}%; animation-delay:{-(i * 1.7) % 9}s; animation-duration:{7 +
						(i % 5)}s; --sz:{4 + (i % 4) * 3}px"
				></span>
			{/each}
			<div class="rig absolute top-0 left-[44%]" class:tug style="--y:{lureY}">
				<span class="line"></span>
				<div class="lure-wrap">
					<Lure badge={s > 32} class="w-full" />
				</div>
			</div>
		</div>
	{/if}

	<!-- Scene C: title -->
	{#if between(47, 60)}
		<div class="absolute inset-0 grid place-items-center" transition:fade={{ duration: d(1200) }}>
			<div class="flex flex-col items-center">
				<Logo class="title-logo t-huge" />
				{#if s > 51}
					<p
						class="t-lg mt-[calc(var(--u)*3)] font-black wide text-lure"
						in:fly={{ y: 20, duration: d(700) }}
					>
						{t.video.start}
					</p>
				{/if}
			</div>
		</div>
	{/if}
</div>

<style>
	/* ── phone ── */
	.phone {
		aspect-ratio: 9 / 19.2;
		border-radius: calc(var(--u) * 4.2);
		padding: calc(var(--u) * 0.7);
		background: color-mix(in oklab, var(--color-ink) 55%, black);
		box-shadow:
			0 0 0 2px var(--color-ink-3),
			0 calc(var(--u) * 3) calc(var(--u) * 10) -1rem rgb(0 0 0 / 0.9),
			0 0 calc(var(--u) * 14) calc(var(--u) * -2) color-mix(in oklab, var(--color-lure) 14%, transparent);
	}
	.buzzer {
		position: absolute;
		inset: 0;
		border-radius: inherit;
		animation: buzz 0.32s linear;
		pointer-events: none;
	}
	@keyframes buzz {
		0%,
		100% {
			box-shadow: none;
		}
		50% {
			box-shadow: 0 0 0 calc(var(--u) * 0.4) color-mix(in oklab, var(--color-bone) 18%, transparent);
		}
	}
	.screen {
		height: 100%;
		border-radius: calc(var(--u) * 3.6);
		overflow: hidden;
		padding: calc(var(--u) * 3.2) calc(var(--u) * 1.1) 0;
		background: radial-gradient(
			120% 60% at 50% 0%,
			var(--color-ink-4) 0%,
			var(--color-ink) 60%,
			color-mix(in oklab, var(--color-ink) 40%, black) 100%
		);
		font-family: var(--font-phone);
		text-align: center;
	}
	.lock-time {
		font-size: calc(var(--u) * 6.4);
		font-weight: 300;
		line-height: 1;
		letter-spacing: -0.02em;
	}
	.lock-date {
		margin-top: calc(var(--u) * 0.5);
		font-size: calc(var(--u) * 1.3);
		opacity: 0.7;
	}
	.stack {
		margin-top: calc(var(--u) * 3);
		display: flex;
		flex-direction: column;
		gap: calc(var(--u) * 0.6);
		text-align: left;
	}
	.note {
		display: flex;
		gap: calc(var(--u) * 0.8);
		padding: calc(var(--u) * 0.9);
		border-radius: calc(var(--u) * 1.4);
		background: color-mix(in oklab, var(--color-bone) 12%, transparent);
		backdrop-filter: blur(12px);
		font-size: calc(var(--u) * 1.15);
		line-height: 1.3;
		transition:
			opacity 0.8s,
			transform 0.8s var(--ease-out-quint),
			box-shadow 0.8s;
	}
	.note.dim {
		opacity: 0.25;
	}
	.note.lift {
		transform: scale(1.08);
		box-shadow: 0 0 0 3px var(--color-blaze);
		background: color-mix(in oklab, var(--color-bone) 18%, transparent);
	}
	.note-icon {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 2.2em;
		height: 2.2em;
		border-radius: 0.55em;
		background: hsl(var(--h) 50% 42%);
		font-weight: 700;
	}
	.note-top {
		display: flex;
		justify-content: space-between;
		font-size: 0.82em;
		opacity: 0.7;
	}
	.note-top b {
		font-weight: 600;
		text-transform: uppercase;
		letter-spacing: 0.04em;
	}
	.note-top i {
		font-style: normal;
	}
	.note-title {
		display: block;
		font-weight: 650;
	}
	.note-text {
		display: block;
		opacity: 0.9;
		display: -webkit-box;
		-webkit-line-clamp: 2;
		line-clamp: 2;
		-webkit-box-orient: vertical;
		overflow: hidden;
	}

	/* ── water ── */
	.water {
		background: linear-gradient(
			180deg,
			var(--color-ink-3) 0%,
			var(--color-ink) 38%,
			color-mix(in oklab, var(--color-ink) 45%, black) 78%,
			black 100%
		);
	}
	.rays {
		position: absolute;
		inset: -10% -20% 30%;
		background: repeating-linear-gradient(
			100deg,
			transparent 0 6%,
			color-mix(in oklab, var(--color-lure) 4%, transparent) 6% 8%,
			transparent 8% 15%,
			color-mix(in oklab, var(--color-bone) 3%, transparent) 15% 16%
		);
		mask-image: linear-gradient(to bottom, black, transparent);
		animation: rays 14s ease-in-out infinite alternate;
	}
	@keyframes rays {
		from {
			transform: translateX(-3%) skewX(-4deg);
		}
		to {
			transform: translateX(3%) skewX(4deg);
		}
	}
	.bubble {
		position: absolute;
		bottom: -2%;
		width: var(--sz);
		height: var(--sz);
		border-radius: 50%;
		border: 1px solid color-mix(in oklab, var(--color-bone) 35%, transparent);
		animation: bubble linear infinite;
	}
	@keyframes bubble {
		from {
			transform: translate(0, 0);
			opacity: 0;
		}
		10% {
			opacity: 0.8;
		}
		to {
			transform: translate(2vw, -105vh);
			opacity: 0;
		}
	}
	.rig {
		width: calc(var(--u) * 22);
		height: 100%;
		transform: translateY(calc(-60% + var(--y) * 60%));
		transition: transform 0.4s linear;
	}
	.rig .line {
		position: absolute;
		left: calc(var(--u) * 4.4);
		top: -40%;
		height: calc(40% + 51% + var(--u) * 5.6);
		width: 1.5px;
		background: linear-gradient(
			to bottom,
			transparent,
			color-mix(in oklab, var(--color-bone) 55%, transparent)
		);
	}
	.lure-wrap {
		position: absolute;
		top: 51%;
		left: 0;
		width: 100%;
		transform-origin: calc(var(--u) * 4.4) calc(var(--u) * 5.6);
		animation: sway-lure 4.5s ease-in-out infinite;
	}
	@keyframes sway-lure {
		0%,
		100% {
			transform: rotate(-26deg);
		}
		50% {
			transform: rotate(-19deg);
		}
	}
	.rig.tug {
		animation: tug 1.2s var(--ease-out-quint);
	}
	@keyframes tug {
		0% {
			translate: 0 0;
		}
		18% {
			translate: 0 -7%;
		}
		100% {
			translate: 0 0;
		}
	}
	:global(.title-logo .caron) {
		animation: dangle-long 2.6s var(--ease-spring) 0.8s both;
	}
	@keyframes dangle-long {
		0% {
			transform: translateX(-50%) translateY(-120%) rotate(-30deg);
			opacity: 0;
		}
		40% {
			transform: translateX(-50%) rotate(14deg);
			opacity: 1;
		}
		70% {
			transform: translateX(-50%) rotate(-6deg);
		}
		100% {
			transform: translateX(-50%) rotate(-8deg);
		}
	}
</style>
