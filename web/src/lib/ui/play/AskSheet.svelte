<!-- Incoming "Jsi to ty?" from a classmate who got a message in your name. -->
<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import type { AskRequest } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Countdown from '$lib/ui/Countdown.svelte';

	let { game, ask }: { game: PlayerGame; ask: AskRequest } = $props();

	$effect(() => {
		if (clock.until(ask.expiresAt) <= 0) game.dropAsk(ask.askId);
	});
</script>

<div class="scrim" transition:fade={{ duration: 150 }}></div>
<div
	class="sheet"
	role="alertdialog"
	aria-modal="true"
	aria-labelledby="ask-title"
	transition:fly={{ y: 320, duration: 300 }}
>
	<div class="flex items-center justify-between gap-3">
		<p id="ask-title" class="text-lg font-black semiwide">{t.askIncoming.title(ask.fromNick)}</p>
		<Countdown endsAt={ask.expiresAt} size={44} paused={game.paused} />
	</div>
	<p class="mt-3 text-2xl leading-tight font-black wide">{t.askIncoming.question}</p>
	<blockquote class="quote">{ask.quote}</blockquote>
	<div class="mt-5 flex flex-col gap-2.5">
		<button
			type="button"
			class="btn btn-lg btn-ok w-full"
			disabled={game.paused}
			onclick={() => game.respondAsk(ask.askId, false)}
		>
			{t.askIncoming.no}
		</button>
		<button
			type="button"
			class="btn btn-ghost w-full"
			disabled={game.paused}
			onclick={() => game.respondAsk(ask.askId, true)}
		>
			{t.askIncoming.yes}
		</button>
	</div>
</div>

<style>
	.scrim {
		position: fixed;
		inset: 0;
		z-index: 55;
		/* ink, blurred and desaturated: bright lure and yellow behind it turn navy, not olive */
		background: color-mix(in oklab, var(--color-ink) 80%, transparent);
		backdrop-filter: blur(6px) saturate(0.3);
		-webkit-backdrop-filter: blur(6px) saturate(0.3);
	}
	.sheet {
		position: fixed;
		z-index: 56;
		left: 0;
		right: 0;
		bottom: 0;
		padding: 1.4rem 1.25rem max(1.25rem, env(safe-area-inset-bottom));
		border-radius: 1.8rem 1.8rem 0 0;
		background: var(--color-ink-2);
		box-shadow: inset 0 3px 0 var(--color-sky);
	}
	.quote {
		margin-top: 1rem;
		padding: 0.7rem 0.95rem;
		border-radius: 1.15rem 1.15rem 1.15rem 0.35rem;
		background: var(--color-ink-3);
		font-family: var(--font-phone);
		font-size: 15px;
		line-height: 1.35;
		max-width: 88%;
	}
</style>
