<!--
  Probe "accountRisk" (lossFear): "your account will be removed, verify with a PIN".
  The CTA only opens the Keypad. Typing on it = fell; the digits are never kept or sent.
-->
<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import Keypad from '$lib/ui/Keypad.svelte';
	import { linkChunks, splitLinks } from './text';

	type P = Extract<Probe['payload'], { kind: 'accountRisk' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	let pin = $state(false);
	let touched = false;
	let sent = false;
	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'typed') game.toast(t.probes.afterTyped);
	}

	$effect(() => {
		if (touched && clock.until(probe.expiresAt) <= 400) send('typed');
	});
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>
<div
	class="sheet"
	role="alertdialog"
	aria-modal="true"
	aria-labelledby="risk-from"
	transition:fly={{ y: 420, duration: 320 }}
>
	<div class="flex items-start gap-3">
		<span class="warn" aria-hidden="true">
			<svg viewBox="0 0 24 24" width="26" height="26">
				<path d="M12 3 2 21h20L12 3Z" fill="currentColor" /><path
					d="M12 10v5M12 18h.01"
					stroke="var(--color-ink)"
					stroke-width="2.6"
					stroke-linecap="round"
				/>
			</svg>
		</span>
		<p id="risk-from" class="flex-1 pt-1 text-[1.05rem] leading-tight font-black">{p.from}</p>
		<button
			type="button"
			class="x"
			aria-label={t.probes.close}
			onclick={() => send(touched ? 'typed' : 'dismiss')}
		>
			<Icon name="close" size={18} stroke={2.6} />
		</button>
	</div>
	{#if !pin}
		<p class="mt-4 text-[1.1rem] leading-snug">
			{#each splitLinks(p.text) as part, i (i)}
				{#if part.link}<span class="font-mono underline [overflow-wrap:anywhere]">
						{#each linkChunks(part.text) as ch, j (j)}{#if j}<wbr />{/if}{ch}{/each}
					</span>{:else}{part.text}{/if}
			{/each}
		</p>
		<button type="button" class="btn btn-alarm btn-lg mt-5 w-full" onclick={() => (pin = true)}>
			<Icon name="lock" size={20} />{p.cta}
		</button>
	{:else}
		<div class="mt-4" in:fade={{ duration: 160 }}>
			<Keypad
				label={t.probes.risk.pin}
				length={4}
				submitLabel={t.probes.risk.submit}
				onFirstTap={() => (touched = true)}
				onSubmit={() => send('typed')}
			/>
		</div>
	{/if}
</div>

<style>
	.scrim {
		position: fixed;
		inset: 0;
		z-index: 60;
		background: color-mix(
			in oklab,
			var(--color-alarm-deep) 40%,
			color-mix(in oklab, var(--color-ink) 80%, transparent)
		);
		backdrop-filter: blur(6px) saturate(0.3);
		-webkit-backdrop-filter: blur(6px) saturate(0.3);
	}
	.sheet {
		position: fixed;
		z-index: 61;
		left: 0;
		right: 0;
		bottom: 0;
		max-height: calc(100% - 2rem);
		overflow-y: auto;
		padding: 1.3rem 1.25rem max(1.1rem, env(safe-area-inset-bottom));
		border-radius: 1.8rem 1.8rem 0 0;
		background: var(--color-ink-2);
		box-shadow: inset 0 4px 0 var(--color-alarm);
	}
	.warn {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 3rem;
		height: 3rem;
		border-radius: 0.95rem;
		background: color-mix(in oklab, var(--color-alarm) 20%, var(--color-ink-3));
		color: var(--color-alarm);
	}
	.x {
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--color-mute);
	}
</style>
