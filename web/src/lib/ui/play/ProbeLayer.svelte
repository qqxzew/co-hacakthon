<!--
  Hidden layer: shows one open probe at a time over whatever screen is up.
  Each probe component makes at most one ProbeAction; expired ones are dropped without a call.
  Lazy-loaded by PlayerApp, so none of this ships in the first chunk.
-->
<script lang="ts">
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import AccountRisk from './probes/AccountRisk.svelte';
	import Boost from './probes/Boost.svelte';
	import CrowdBonus from './probes/CrowdBonus.svelte';
	import Gift from './probes/Gift.svelte';
	import Lag from './probes/Lag.svelte';
	import SmsCode from './probes/SmsCode.svelte';
	import Support from './probes/Support.svelte';

	let { game }: { game: PlayerGame } = $props();

	const current = $derived(game.probes[0] ?? null);

	// Past expiresAt: the server closes it anyway, so drop it locally without a call.
	$effect(() => {
		const now = clock.now;
		for (const pr of game.probes)
			if (Date.parse(pr.expiresAt) <= now && !game.paused) game.dropProbe(pr.probeId);
	});
</script>

{#if current}
	{@const p = current.payload}
	{#key current.probeId}
		{#if p.kind === 'smsCode'}
			<SmsCode {game} probe={current} {p} />
		{:else if p.kind === 'boost'}
			<Boost {game} probe={current} {p} />
		{:else if p.kind === 'supportRestore'}
			<Support {game} probe={current} {p} />
		{:else if p.kind === 'accountRisk'}
			<AccountRisk {game} probe={current} {p} />
		{:else if p.kind === 'gift'}
			<Gift {game} probe={current} {p} />
		{:else if p.kind === 'crowdBonus'}
			<CrowdBonus {game} probe={current} {p} />
		{:else if p.kind === 'lag'}
			<Lag {game} probe={current} {p} />
		{/if}
	{/key}
{/if}
