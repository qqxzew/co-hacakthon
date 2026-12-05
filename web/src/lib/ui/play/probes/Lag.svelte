<!--
  Probe "lag": a fake connection drop (spinner), then a "session expired" login page on a foreign
  domain with the Keypad. Waiting is right: after autoResumeAfterMs untouched the client sends 'wait'
  and the game is back. Typing = fell. No close button: a real drop has none either.
-->
<script lang="ts">
	import { fade } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import Keypad from '$lib/ui/Keypad.svelte';

	type P = Extract<Probe['payload'], { kind: 'lag' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	// svelte-ignore state_referenced_locally
	const start = game.seenAt(probe.probeId);
	// svelte-ignore state_referenced_locally
	const loginAt = start + p.spinnerMs;
	// svelte-ignore state_referenced_locally
	const resumeAt = loginAt + p.autoResumeAfterMs;

	const login = $derived(clock.now >= loginAt);
	let touched = $state(false);
	let sent = false;

	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'typed') game.toast(t.probes.afterTyped);
		if (a === 'wait') game.toast(t.probes.lag.back, 'good');
	}

	$effect(() => {
		if (game.paused) return;
		if (!touched && clock.now >= resumeAt) send('wait');
		else if (touched && clock.until(probe.expiresAt) <= 400) send('typed');
	});
</script>

<div
	class="lag"
	role="alertdialog"
	aria-modal="true"
	aria-label={login ? t.probes.lag.expired(p.loginBrand) : t.probes.lag.spinner}
	transition:fade={{ duration: 200 }}
>
	{#if !login}
		<div class="grid flex-1 place-items-center px-8">
			<div class="flex flex-col items-center text-center">
				<span class="text-mute"><Icon name="wifi-off" size={44} /></span>
				<span class="spinner mt-7" aria-hidden="true"></span>
				<p class="mt-6 text-lg font-bold text-mute">{t.probes.lag.spinner}</p>
			</div>
		</div>
	{:else}
		<div class="page" in:fade={{ duration: 180 }}>
			<div class="addr">
				<Icon name="lock" size={13} stroke={2.4} />
				<span class="truncate">{p.domain}</span>
			</div>
			<div class="flex flex-1 flex-col px-6 pt-8 pb-4">
				<p class="brand">{p.loginBrand}</p>
				<p class="mt-5 text-[1.15rem] leading-snug font-semibold">{t.probes.lag.expired(p.loginBrand)}</p>
				<div class="mt-6">
					<Keypad
						tone="light"
						label={t.probes.lag.pin}
						length={6}
						submitLabel={t.probes.lag.login}
						onFirstTap={() => (touched = true)}
						onSubmit={() => send('typed')}
					/>
				</div>
			</div>
			{#if !touched}
				<p class="retry">
					<span class="mini-spin" aria-hidden="true"></span>{t.probes.lag.retrying}
				</p>
			{/if}
		</div>
	{/if}
</div>

<style>
	.lag {
		position: fixed;
		inset: 0;
		z-index: 60;
		display: flex;
		flex-direction: column;
		background: var(--color-ink);
	}
	.spinner {
		width: 3rem;
		height: 3rem;
		border-radius: 50%;
		border: 4px solid var(--color-ink-4);
		border-top-color: var(--color-mute);
		animation: spin 0.9s linear infinite;
	}
	.page {
		display: flex;
		flex: 1;
		flex-direction: column;
		overflow-y: auto;
		background: var(--color-paper);
		color: var(--color-print);
		font-family: var(--font-phone);
	}
	.addr {
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 0.35rem;
		margin: max(0.6rem, env(safe-area-inset-top)) 0.75rem 0;
		padding: 0.55rem 0.8rem;
		border-radius: 0.8rem;
		background: var(--color-paper-3);
		color: var(--color-print-2);
		font-size: 14px;
	}
	.brand {
		font-family: var(--font-sans);
		font-size: 2rem;
		font-weight: 900;
		font-stretch: 125%;
		letter-spacing: -0.01em;
		color: var(--color-signal);
	}
	.retry {
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 0.5rem;
		padding: 0.6rem 1rem max(0.8rem, env(safe-area-inset-bottom));
		font-size: 13px;
		color: var(--color-print-3);
	}
	.mini-spin {
		width: 0.85rem;
		height: 0.85rem;
		border-radius: 50%;
		border: 2px solid var(--color-rule);
		border-top-color: var(--color-print-3);
		animation: spin 0.9s linear infinite;
	}
</style>
