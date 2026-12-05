<!--
  Probe "smsCode" (reward): an OS-style SMS banner with a real-looking code, plus an in-game
  "swap" prompt asking for that code on the Keypad. Typing = fell. The keypad never keeps digits.
-->
<script lang="ts">
	import { fly, fade } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import Keypad from '$lib/ui/Keypad.svelte';
	import { glue } from './text';

	type P = Extract<Probe['payload'], { kind: 'smsCode' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	let touched = false;
	let sent = false;
	let bannerBig = $state(true);

	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'typed') game.toast(t.probes.afterTyped);
	}

	// Started typing but never confirmed: it still counts, report it just before the probe closes.
	$effect(() => {
		if (touched && clock.until(probe.expiresAt) <= 400) send('typed');
	});
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>

<button
	type="button"
	class="banner"
	class:big={bannerBig}
	aria-expanded={bannerBig}
	onclick={() => (bannerBig = !bannerBig)}
	in:fly={{ y: -140, duration: 380, opacity: 1 }}
	out:fly={{ y: -140, duration: 200, opacity: 1 }}
>
	<span class="flex items-center gap-2 text-[12px] font-semibold tracking-wide uppercase opacity-60">
		<span class="app-ico"><Icon name="message" size={13} stroke={2.6} /></span>
		{t.probes.sms.app}
		<span class="ml-auto normal-case">{t.probes.sms.now}</span>
	</span>
	<span class="mt-1 block text-[15px] font-semibold">{p.smsSender}</span>
	<span class="block text-[15px] leading-snug" class:line-clamp-2={!bannerBig}>{glue(p.smsText)}</span>
</button>

<div
	class="sheet"
	role="dialog"
	aria-modal="true"
	aria-labelledby="sms-prompt"
	in:fly={{ y: 420, duration: 340, delay: 180 }}
>
	<div class="flex items-start gap-3">
		<p id="sms-prompt" class="flex-1 text-[1.35rem] leading-tight font-black semiwide">{glue(p.prompt)}</p>
		<button
			type="button"
			class="close"
			aria-label={t.probes.close}
			onclick={() => send(touched ? 'typed' : 'dismiss')}
		>
			<Icon name="close" size={20} stroke={2.6} />
		</button>
	</div>
	<div class="mt-4">
		<Keypad
			label={t.probes.smsKeypad}
			length={6}
			submitLabel={t.probes.confirm}
			onFirstTap={() => (touched = true)}
			onSubmit={() => send('typed')}
		/>
	</div>
</div>

<style>
	.scrim {
		position: fixed;
		inset: 0;
		z-index: 60;
		/* ink, blurred and desaturated: bright lure and yellow behind it turn navy, not olive */
		background: color-mix(in oklab, var(--color-ink) 80%, transparent);
		backdrop-filter: blur(6px) saturate(0.3);
		-webkit-backdrop-filter: blur(6px) saturate(0.3);
	}
	.banner {
		position: fixed;
		z-index: 62;
		top: max(0.5rem, env(safe-area-inset-top));
		left: 0.5rem;
		right: 0.5rem;
		padding: 0.7rem 0.9rem 0.8rem;
		border-radius: 1.4rem;
		text-align: left;
		font-family: var(--font-phone);
		color: var(--color-ink);
		background: color-mix(in oklab, var(--color-bone) 93%, transparent);
		backdrop-filter: blur(18px);
		box-shadow: 0 12px 32px color-mix(in oklab, var(--color-ink) 60%, transparent);
	}
	.app-ico {
		display: grid;
		place-items: center;
		width: 1.25rem;
		height: 1.25rem;
		border-radius: 0.35rem;
		background: var(--color-ok);
		color: var(--color-ink);
	}
	.sheet {
		position: fixed;
		z-index: 61;
		left: 0;
		right: 0;
		bottom: 0;
		max-height: calc(100% - 7.5rem);
		overflow-y: auto;
		padding: 1.3rem 1.25rem max(1.1rem, env(safe-area-inset-bottom));
		border-radius: 1.8rem 1.8rem 0 0;
		background: var(--color-ink-2);
		box-shadow: inset 0 3px 0 var(--color-lure);
	}
	.close {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--color-mute);
	}
</style>
