<!--
  Chaos modifier: everyday phone notifications keep dropping over the question. Harmless on purpose
  (no links, no asks): they only steal attention. Tap to dismiss.
-->
<script lang="ts">
	import { onDestroy } from 'svelte';
	import { fly } from 'svelte/transition';
	import { play as t } from '$lib/i18n/cs/play';

	let { active, top = 0 }: { active: boolean; top?: number } = $props();

	let shown = $state<{ id: number; app: string; from: string; text: string } | null>(null);
	let seq = 0;
	let next: ReturnType<typeof setTimeout> | null = null;
	let hide: ReturnType<typeof setTimeout> | null = null;
	let order = shuffle(t.chaos.map((_, i) => i));

	function shuffle(a: number[]) {
		for (let i = a.length - 1; i > 0; i--) {
			const j = Math.floor(Math.random() * (i + 1));
			[a[i], a[j]] = [a[j], a[i]];
		}
		return a;
	}

	function schedule(ms: number) {
		if (next) clearTimeout(next);
		next = setTimeout(pop, ms);
	}

	function pop() {
		if (!active) return;
		const n = t.chaos[order[seq % order.length]];
		seq++;
		shown = { id: seq, ...n };
		if (hide) clearTimeout(hide);
		hide = setTimeout(() => (shown = null), 3400);
		schedule(4200 + Math.random() * 2600);
	}

	$effect(() => {
		if (active) schedule(1800);
		else {
			shown = null;
			if (next) clearTimeout(next);
		}
	});

	onDestroy(() => {
		if (next) clearTimeout(next);
		if (hide) clearTimeout(hide);
	});
</script>

{#if shown}
	{#key shown.id}
		<button
			type="button"
			class="note"
			style:top={top ? `${top + 8}px` : null}
			in:fly={{ y: -90, duration: 320 }}
			out:fly={{ y: -90, duration: 220 }}
			onclick={() => (shown = null)}
		>
			<span class="icon" aria-hidden="true">{shown.app.slice(0, 1)}</span>
			<span class="min-w-0 flex-1 text-left">
				<span class="flex items-baseline gap-2">
					<span class="app">{shown.app}</span>
					<span class="when">{t.probes.sms.now}</span>
				</span>
				<span class="block truncate font-semibold">{shown.from}</span>
				<span class="block truncate opacity-85">{shown.text}</span>
			</span>
		</button>
	{/key}
{/if}

<style>
	.note {
		position: fixed;
		z-index: 40;
		top: max(0.6rem, env(safe-area-inset-top));
		left: 0.6rem;
		right: 0.6rem;
		display: flex;
		gap: 0.7rem;
		align-items: center;
		padding: 0.7rem 0.85rem;
		border-radius: 1.3rem;
		font-family: var(--font-phone);
		font-size: 14px;
		line-height: 1.3;
		color: var(--color-ink);
		background: color-mix(in oklab, var(--color-bone) 84%, transparent);
		backdrop-filter: blur(18px) saturate(1.6);
		-webkit-backdrop-filter: blur(18px) saturate(1.6);
		box-shadow: 0 10px 30px -10px color-mix(in oklab, black 60%, transparent);
	}
	.icon {
		display: grid;
		place-items: center;
		width: 2.4rem;
		height: 2.4rem;
		border-radius: 0.65rem;
		background: var(--color-ink-3);
		color: white;
		font-weight: 700;
		flex-shrink: 0;
	}
	.app {
		font-size: 12px;
		text-transform: uppercase;
		letter-spacing: 0.03em;
		opacity: 0.6;
	}
	.when {
		margin-left: auto;
		font-size: 12px;
		opacity: 0.5;
	}
</style>
