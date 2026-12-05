<!--
  "Scam Wrapped": the kid's own story cards from RevealPlayer. Tap right / swipe left for next,
  tap left / swipe right for back, arrow keys too. The position survives a reload (sessionStorage).
-->
<script lang="ts">
	import { fly } from 'svelte/transition';
	import type { RevealPlayer } from '$lib/api/types';
	import { cosmeticLabel } from '$lib/content/catalog';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { common } from '$lib/i18n/cs/common';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import { outcomeColor, worldColor } from './kinds';
	import { glue } from './probes/text';

	let { game, reveal, onClose }: { game: PlayerGame; reveal: RevealPlayer; onClose?: () => void } = $props();

	type Card = 'intro' | 'chain' | 'trick' | 'lookalike' | 'same' | 'score' | 'closing' | 'last';
	const cards = $derived.by((): Card[] => {
		const c: Card[] = ['intro'];
		if (reveal.chain.length) c.push('chain');
		c.push('trick');
		if (reveal.lookalike) c.push('lookalike');
		if (reveal.sameTrick.length) c.push('same');
		c.push('score', 'closing', 'last');
		return c;
	});
	const index = $derived(Math.min(Math.max(0, game.wrappedIndex), cards.length - 1));
	const card = $derived(cards[index]);
	let dir = $state(1);

	const reduced = typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;

	function go(i: number) {
		if (i < 0 || i >= cards.length) return;
		dir = i > index ? 1 : -1;
		game.setWrapped(i);
	}

	function onTap(e: MouseEvent) {
		if ((e.target as HTMLElement).closest('a,button')) return;
		const box = (e.currentTarget as HTMLElement).getBoundingClientRect();
		go(e.clientX - box.left < box.width * 0.3 ? index - 1 : index + 1);
	}

	let downX = 0;
	let downY = 0;
	let swiped = false;
	function onDown(e: PointerEvent) {
		downX = e.clientX;
		downY = e.clientY;
		swiped = false;
	}
	function onUp(e: PointerEvent) {
		const dx = e.clientX - downX;
		const dy = e.clientY - downY;
		if (Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy) * 1.3) {
			swiped = true;
			go(dx < 0 ? index + 1 : index - 1);
		}
	}
	function onClick(e: MouseEvent) {
		if (swiped) {
			swiped = false;
			return;
		}
		onTap(e);
	}

	function onKey(e: KeyboardEvent) {
		if (e.key === 'ArrowRight') go(index + 1);
		else if (e.key === 'ArrowLeft') go(index - 1);
	}

	const time = (iso: string) =>
		new Date(iso).toLocaleTimeString('cs-CZ', { hour: '2-digit', minute: '2-digit', second: '2-digit' });

	/** Common prefix / differing middle / common suffix, to mark the one changed letter. */
	function diff(a: string, b: string): [string, string, string] {
		let s = 0;
		while (s < a.length && s < b.length && a[s] === b[s]) s++;
		let e = 0;
		while (e < a.length - s && e < b.length - s && a[a.length - 1 - e] === b[b.length - 1 - e]) e++;
		return [b.slice(0, s), b.slice(s, b.length - e), b.slice(b.length - e)];
	}

	const n = $derived(reveal.chain.length);
	const look = $derived(reveal.lookalike);
	const lookFake = $derived(look ? diff(look.original, look.fake) : null);
	const lookReal = $derived(look ? diff(look.fake, look.original) : null);
	const cosmetics = $derived([...new Set([...(game.me?.cosmetics ?? []), ...reveal.badges])]);
	const sameWorlds = $derived(new Set(reveal.sameTrick.map((s) => s.world)).size);
	/** Hard rule 7: shares are shown in steps of 10 %, whatever the server sends. */
	const share = $derived(
		reveal.mainTrick?.classShare != null ? Math.round(reveal.mainTrick.classShare * 10) * 10 : null
	);
	/** The closing line: the first sentence in display type, the rest as body text. */
	const closing = $derived.by(() => {
		const line = glue(reveal.closingLine.trim());
		const m = line.match(/^(.+?[.!?…])\s+(\S.*)$/s);
		return m ? { lead: m[1], rest: m[2] } : { lead: line, rest: '' };
	});

	const bg: Record<Card, string> = {
		intro: 'var(--color-ink)',
		chain: 'var(--color-ink-2)',
		trick: 'var(--color-alarm)',
		lookalike: 'var(--color-sky)',
		same: 'var(--color-pop)',
		score: 'var(--color-team-yellow)',
		closing: 'var(--color-ink)',
		last: 'var(--color-ink-2)'
	};
	const bgNow = $derived(card === 'trick' && !reveal.mainTrick ? 'var(--color-ok)' : bg[card]);
	const light = $derived(['trick', 'lookalike', 'same', 'score'].includes(card));
</script>

<svelte:window onkeydown={onKey} />

<section
	class="story"
	class:light
	style="--bg:{bgNow}"
	aria-roledescription={t.wrapped.role}
	aria-label={t.wrapped.label}
>
	<div class="segs" aria-hidden="true">
		{#each cards as c, i (c)}
			<span class="seg" class:on={i <= index}></span>
		{/each}
	</div>
	{#if onClose}
		<button type="button" class="close" aria-label={t.probes.close} onclick={onClose}>
			<Icon name="close" size={20} stroke={2.6} />
		</button>
	{/if}

	<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
	<div class="stage" onpointerdown={onDown} onpointerup={onUp} onclick={onClick}>
		{#key card}
			<div
				class="slide"
				in:fly={{ x: reduced ? 0 : 60 * dir, duration: reduced ? 0 : 320, opacity: 0 }}
				aria-live="polite"
			>
				{#if card === 'intro'}
					<div class="m-auto">
						<p class="text-2xl leading-tight font-bold">{t.wrapped.intro.pre(n)}</p>
						<p class="giant text-lure">{n}</p>
						<p class="text-2xl leading-tight font-bold">
							{t.wrapped.intro.noun(n)}
							{t.wrapped.intro.post(n)}
						</p>
					</div>
				{:else if card === 'chain'}
					<p class="eyebrow text-sky">{t.wrapped.chain.eyebrow}</p>
					<h2 class="mt-1 text-[2.2rem] leading-none font-black wide">{t.wrapped.chain.title}</h2>
					<ol class="timeline">
						{#each reveal.chain as step, i (step.at + step.probeKind)}
							<li style="--c:{outcomeColor[step.outcome]}; --i:{i}">
								<span class="node" aria-hidden="true"></span>
								<p class="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
									<span class="font-mono text-mute num">{time(step.at)}</span>
									<span class="chip">{t.wrapped.chain.outcome[step.outcome]}</span>
								</p>
								<p class="mt-1 text-[1.02rem] leading-snug font-semibold">{glue(step.text)}</p>
								{#if step.context}
									<p class="mt-0.5 text-sm text-mute">{glue(step.context)}</p>
								{/if}
							</li>
						{/each}
					</ol>
				{:else if card === 'trick'}
					{#if reveal.mainTrick}
						{@const word = common.triggers[reveal.mainTrick.trigger]}
						<div class="m-auto w-full">
							<p class="eyebrow">{t.wrapped.trick.eyebrow}</p>
							<p class="giant-word" style="--len:{Math.max(...word.split(' ').map((w) => w.length))}">
								{word}
							</p>
							{#if !reveal.mainTrick.label.toLowerCase().includes(word.toLowerCase())}
								<p class="mt-3 text-xl font-bold">{glue(reveal.mainTrick.label)}</p>
							{/if}
							{#if share !== null}
								<p class="share num">
									{share > 0 ? t.wrapped.trick.share(share) : t.wrapped.trick.shareLow}
								</p>
							{/if}
						</div>
					{:else}
						<div class="m-auto text-center">
							<span class="mx-auto mb-6 grid size-24 place-items-center rounded-[1.8rem] bg-ink text-ok">
								<Icon name="shield" size={52} stroke={2.4} />
							</span>
							<p class="text-[2.6rem] leading-none font-black wide">{t.wrapped.trick.hero}</p>
						</div>
					{/if}
				{:else if card === 'lookalike' && look && lookFake && lookReal}
					<p class="eyebrow">{t.wrapped.lookalike.eyebrow}</p>
					<h2 class="mt-1 text-[2.2rem] leading-none font-black wide">
						{t.wrapped.lookalike.title(look.original)}
					</h2>
					<div class="mt-8 flex flex-col gap-3">
						<div class="nick fake">
							<span class="tag">{t.wrapped.lookalike.fake}</span>
							<p>{lookFake[0]}<mark>{lookFake[1] || '·'}</mark>{lookFake[2]}</p>
						</div>
						<div class="nick">
							<span class="tag">{t.wrapped.lookalike.real}</span>
							<p>{lookReal[0]}<mark class="ok">{lookReal[1] || '·'}</mark>{lookReal[2]}</p>
						</div>
					</div>
				{:else if card === 'same'}
					<h2 class="text-[2.2rem] leading-none font-black wide">{t.wrapped.same.title(sameWorlds)}</h2>
					<div class="mt-6 flex flex-col gap-3">
						{#each reveal.sameTrick as s, i (s.world + i)}
							<div class="same" style="--c:{worldColor[s.world]}; --r:{[-1.5, 1, -0.5][i % 3]}deg; --i:{i}">
								<p class="text-xs font-black tracking-wider text-[var(--c)] uppercase">
									{common.worlds[s.world]}
								</p>
								<p class="mt-0.5 text-lg leading-tight font-black">{glue(s.title)}</p>
								<p class="bubble">{glue(s.preview)}</p>
							</div>
						{/each}
					</div>
				{:else if card === 'score'}
					<p class="eyebrow">{t.wrapped.score.eyebrow}</p>
					<p class="mt-4 text-[3.6rem] leading-none font-black wide num">
						+{reveal.pointsReturned.toLocaleString('cs-CZ')}
					</p>
					<p class="text-lg font-bold">{t.wrapped.score.returned(reveal.pointsReturned)}</p>
					<div class="mt-6 grid grid-cols-2 gap-3">
						<div class="stat">
							<p class="text-3xl font-black num">{reveal.finalScore.toLocaleString('cs-CZ')}</p>
							<p class="text-sm font-bold opacity-70">{t.wrapped.score.final}</p>
						</div>
						<div class="stat">
							<p class="text-3xl font-black num">{reveal.finalRank}.</p>
							<p class="text-sm font-bold opacity-70">{t.wrapped.score.rank}</p>
						</div>
					</div>
					{#if reveal.badges.length}
						<div class="mt-6 flex items-center gap-4">
							<Avatar avatar={game.me?.avatar} {cosmetics} size={88} />
							<div class="min-w-0">
								<p class="text-sm font-black tracking-wider uppercase opacity-70">{t.wrapped.score.badges}</p>
								<ul class="mt-1 flex flex-wrap gap-1.5">
									{#each reveal.badges as b (b)}
										<li class="badge">{cosmeticLabel(b)}</li>
									{/each}
								</ul>
							</div>
						</div>
					{/if}
				{:else if card === 'closing'}
					<div class="my-auto">
						<p class="closing">{closing.lead}</p>
						{#if closing.rest}<p class="mt-5 text-xl leading-snug font-semibold text-mute">
								{closing.rest}
							</p>{/if}
					</div>
				{:else if card === 'last'}
					<h2 class="text-[2.4rem] leading-none font-black wide">{t.wrapped.last.title}</h2>
					<div class="mt-6 flex flex-col gap-2.5">
						<a class="btn btn-lg w-full" href="/kontrola" target="_blank" rel="noopener">
							<Icon name="search" size={20} />{t.wrapped.last.check}
						</a>
						<a class="btn btn-bone w-full" href="/pomoc" target="_blank" rel="noopener">
							{t.wrapped.last.help}
						</a>
						<button type="button" class="talk" onclick={() => game.requestHelp()}>
							<Icon name="hand" size={24} />
							<span class="text-left">
								<span class="block font-black">{t.wrapped.last.talk}</span>
								<span class="block text-sm opacity-75">{t.wrapped.last.talkSub}</span>
							</span>
						</button>
					</div>
					<p class="mt-auto pt-8 text-center text-sm text-mute">{t.wrapped.last.footer}</p>
				{/if}
			</div>
		{/key}
	</div>

	<div class="nav">
		<button
			type="button"
			class="arrow"
			aria-label={t.wrapped.prev}
			disabled={index === 0}
			onclick={() => go(index - 1)}
		>
			<Icon name="arrow-left" size={20} stroke={2.6} />
		</button>
		<span class="text-sm font-bold opacity-60 num">{index + 1} / {cards.length}</span>
		<button
			type="button"
			class="arrow"
			aria-label={t.wrapped.next}
			disabled={index === cards.length - 1}
			onclick={() => go(index + 1)}
		>
			<Icon name="arrow-right" size={20} stroke={2.6} />
		</button>
	</div>
</section>

<style>
	/* Every card gets the lake's top glow: a navy-blue one on the dark cards, a white sheen on the
	   bright ones, so no card is a flat slab. */
	.story {
		position: relative;
		display: flex;
		flex: 1;
		flex-direction: column;
		min-height: 100%;
		background-color: var(--bg);
		background-image:
			radial-gradient(120% 70% at 50% -10%, #1d2f86 0%, transparent 62%),
			repeating-radial-gradient(
				circle at 50% 120%,
				transparent 0 38px,
				color-mix(in oklab, var(--color-line) 22%, transparent) 38px 39px
			);
		color: var(--color-bone);
		transition: background-color 0.35s;
	}
	.story.light {
		background-image:
			radial-gradient(120% 70% at 50% -10%, color-mix(in oklab, white 32%, transparent) 0%, transparent 62%),
			repeating-radial-gradient(
				circle at 50% 120%,
				transparent 0 38px,
				color-mix(in oklab, var(--color-ink) 7%, transparent) 38px 39px
			);
		color: var(--color-ink);
	}
	.segs {
		display: flex;
		gap: 0.3rem;
		padding: max(0.7rem, env(safe-area-inset-top)) 1rem 0;
	}
	.seg {
		flex: 1;
		height: 0.28rem;
		border-radius: 999px;
		background: currentColor;
		opacity: 0.22;
		transition: opacity 0.3s;
	}
	.seg.on {
		opacity: 0.95;
	}
	.close {
		position: absolute;
		z-index: 2;
		top: max(1.4rem, calc(env(safe-area-inset-top) + 0.8rem));
		right: 0.8rem;
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 50%;
		background: color-mix(in oklab, currentColor 15%, transparent);
	}
	.stage {
		display: flex;
		flex: 1;
		min-height: 0;
		touch-action: pan-y;
		user-select: none;
	}
	.slide {
		container-type: inline-size;
		display: flex;
		flex: 1;
		flex-direction: column;
		padding: 1.8rem 1.4rem 1rem;
		overflow-y: auto;
	}
	.eyebrow {
		opacity: 0.85;
	}
	.giant {
		margin: 0.2rem 0;
		font-size: clamp(7rem, 42vw, 10rem);
		line-height: 0.9;
		font-weight: 900;
		font-stretch: 125%;
	}
	.giant-word {
		margin-top: 0.4rem;
		/* The longest word must fit the card width on one line. */
		font-size: min(4.6rem, calc(100cqw / (var(--len) * 0.92)));
		line-height: 0.92;
		font-weight: 900;
		font-stretch: 125%;
	}
	.share {
		display: inline-block;
		margin-top: 1.4rem;
		padding: 0.45rem 0.9rem;
		border-radius: 999px;
		background: var(--color-ink);
		color: var(--color-bone);
		font-weight: 900;
	}
	.timeline {
		position: relative;
		margin-top: 1.4rem;
		padding-left: 1.4rem;
		display: flex;
		flex-direction: column;
		gap: 1.05rem;
	}
	.timeline::before {
		content: '';
		position: absolute;
		left: 0.38rem;
		top: 0.4rem;
		bottom: 0.4rem;
		width: 2px;
		background: var(--color-line);
	}
	.timeline li {
		position: relative;
		animation: rise 0.45s var(--ease-out-quint) both;
		animation-delay: calc(var(--i) * 0.12s);
	}
	.node {
		position: absolute;
		left: -1.4rem;
		top: 0.2rem;
		width: 0.8rem;
		height: 0.8rem;
		border-radius: 50%;
		background: var(--c);
		box-shadow: 0 0 0 3px var(--color-ink-2);
	}
	.chip {
		padding: 0.05rem 0.5rem;
		border-radius: 0.4rem;
		background: var(--c);
		color: var(--color-ink);
		font-size: 0.75rem;
		font-weight: 900;
		text-transform: uppercase;
		letter-spacing: 0.06em;
	}
	.nick {
		position: relative;
		padding: 1.1rem 1.1rem 1rem;
		border-radius: 1.2rem;
		background: color-mix(in oklab, var(--color-ink) 12%, transparent);
	}
	.nick.fake {
		background: var(--color-ink);
		color: var(--color-bone);
		transform: rotate(-1.5deg);
	}
	.nick p {
		margin-top: 0.3rem;
		font-size: clamp(1.8rem, 9vw, 2.4rem);
		line-height: 1;
		font-weight: 900;
	}
	.nick .tag {
		font-size: 0.75rem;
		font-weight: 900;
		text-transform: uppercase;
		letter-spacing: 0.08em;
		opacity: 0.7;
	}
	mark {
		padding: 0 0.08em;
		border-radius: 0.2em;
		background: var(--color-alarm);
		color: var(--color-bone);
	}
	mark.ok {
		background: var(--color-ink);
		color: var(--color-lure);
	}
	.same {
		padding: 0.85rem 0.95rem;
		border-radius: 1.1rem;
		background: var(--color-ink);
		color: var(--color-bone);
		transform: rotate(var(--r));
		animation: rise 0.45s var(--ease-out-quint) both;
		animation-delay: calc(var(--i) * 0.12s);
	}
	.bubble {
		margin-top: 0.5rem;
		padding: 0.5rem 0.75rem;
		border-radius: 0.9rem 0.9rem 0.9rem 0.3rem;
		background: var(--color-ink-3);
		font-family: var(--font-phone);
		font-size: 14px;
		line-height: 1.35;
	}
	.stat {
		padding: 0.9rem 1rem;
		border-radius: 1.1rem;
		background: color-mix(in oklab, var(--color-ink) 12%, transparent);
	}
	.badge {
		padding: 0.2rem 0.6rem;
		border-radius: 999px;
		background: var(--color-ink);
		color: var(--color-team-yellow);
		font-size: 0.85rem;
		font-weight: 800;
	}
	.closing {
		font-size: clamp(2rem, 9.5vw, 2.7rem);
		line-height: 1.08;
		font-weight: 900;
		font-stretch: 112%;
	}
	.talk {
		display: flex;
		align-items: center;
		gap: 0.85rem;
		width: 100%;
		margin-top: 0.4rem;
		padding: 0.95rem 1rem;
		border-radius: 1.1rem;
		background: color-mix(in oklab, var(--color-sky) 18%, var(--color-ink-3));
		box-shadow: inset 0 0 0 2px var(--color-sky);
		color: var(--color-bone);
	}
	.nav {
		display: flex;
		align-items: center;
		justify-content: space-between;
		padding: 0.5rem 1rem max(0.8rem, env(safe-area-inset-bottom));
	}
	.arrow {
		display: grid;
		place-items: center;
		width: 2.8rem;
		height: 2.8rem;
		border-radius: 50%;
		background: color-mix(in oklab, currentColor 14%, transparent);
	}
	.arrow:disabled {
		opacity: 0.3;
	}
	@media (prefers-reduced-motion: reduce) {
		.timeline li,
		.same {
			animation: none;
		}
	}
</style>
