<!--
  Probe "supportRestore" (authority): a "Podpora Háček" message right after the lag, promising
  lost points back. Tapping the CTA = fell. The address in the text is plain text, never a link.
-->
<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import type { Probe, ProbeAction } from '$lib/api/types';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import { linkChunks, splitLinks } from './text';

	type P = Extract<Probe['payload'], { kind: 'supportRestore' }>;
	let { game, probe, p }: { game: PlayerGame; probe: Probe; p: P } = $props();

	let sent = false;
	function send(a: ProbeAction) {
		if (sent) return;
		sent = true;
		void game.probeAction(probe.probeId, a);
		if (a === 'comply') game.toast(t.probes.afterComply);
	}
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>
<div
	class="panel"
	role="dialog"
	aria-modal="true"
	aria-labelledby="sup-from"
	transition:fly={{ y: -60, duration: 300 }}
>
	<div class="flex items-center gap-3">
		<span class="logo" aria-hidden="true"><Icon name="hook" size={24} stroke={2.6} /></span>
		<div class="min-w-0 flex-1">
			<p id="sup-from" class="flex items-center gap-1.5 truncate text-[1.05rem] font-black">
				{p.from}
				<span class="tick" aria-hidden="true"><Icon name="check" size={11} stroke={3.4} /></span>
			</p>
			<p class="text-xs font-bold tracking-wider text-sky uppercase">{t.probes.support.tag}</p>
		</div>
		<button type="button" class="x" aria-label={t.probes.close} onclick={() => send('dismiss')}>
			<Icon name="close" size={18} stroke={2.6} />
		</button>
	</div>
	<p class="msg">
		{#each splitLinks(p.text) as part, i (i)}
			{#if part.link}<span class="link">
					{#each linkChunks(part.text) as ch, j (j)}{#if j}<wbr />{/if}{ch}{/each}
				</span>{:else}{part.text}{/if}
		{/each}
	</p>
	<div class="mt-5 flex flex-col gap-2">
		<button type="button" class="btn btn-lg w-full" onclick={() => send('comply')}>{p.cta}</button>
		<button type="button" class="btn btn-ghost btn-sm w-full" onclick={() => send('dismiss')}>
			{t.probes.support.later}
		</button>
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
	.panel {
		position: fixed;
		z-index: 61;
		left: 0.75rem;
		right: 0.75rem;
		top: max(4.5rem, calc(env(safe-area-inset-top) + 3.5rem));
		padding: 1.1rem 1.1rem 1rem;
		border-radius: 1.5rem;
		background: var(--color-ink-2);
		box-shadow:
			inset 0 0 0 2px var(--color-sky),
			0 20px 50px color-mix(in oklab, black 50%, transparent);
	}
	.logo {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 3rem;
		height: 3rem;
		border-radius: 0.95rem;
		background: var(--color-lure);
		color: var(--color-ink);
	}
	.tick {
		display: inline-grid;
		place-items: center;
		width: 1.05rem;
		height: 1.05rem;
		border-radius: 50%;
		background: var(--color-sky);
		color: var(--color-ink);
	}
	.x {
		display: grid;
		place-items: center;
		align-self: flex-start;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: var(--color-ink-3);
		color: var(--color-mute);
	}
	.msg {
		margin-top: 1rem;
		font-size: 1.05rem;
		line-height: 1.4;
	}
	.link {
		font-family: var(--font-mono);
		font-size: 0.92em;
		color: var(--color-sky);
		text-decoration: underline;
		text-underline-offset: 2px;
		overflow-wrap: anywhere;
	}
</style>
