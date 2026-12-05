<!--
  One quiz round on the phone, for every round kind. Answers stay disabled until `unlockAt` (reading
  threshold); the countdown is always visible. Verify costs time and shows the real sender; Ask goes
  to the real classmate when the sender looks like one.
-->
<script lang="ts">
	import type { Answer, Id } from '$lib/api/types';
	import { clock } from '$lib/game/clock.svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Countdown from '$lib/ui/Countdown.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import BlitzDeck from './BlitzDeck.svelte';
	import ChaosLayer from './ChaosLayer.svelte';
	import MuteButton from './MuteButton.svelte';
	import OptionList from './OptionList.svelte';
	import { kindColor, teamColor } from './kinds';
	import { glue } from './probes/text';
	import { scrollFade } from './scrollFade';

	let { game }: { game: PlayerGame } = $props();
	/** Chaos notifications drop in under the header, so the countdown stays visible. */
	let headH = $state(0);

	const STAKES = [0, 25, 50, 75, 100];

	// RoundScreen is only rendered while game.round is set.
	const r = $derived(game.round!);
	const c = $derived(r.content);
	const scenario = $derived('scenario' in c ? c.scenario : null);
	const fog = $derived(r.modifiers.includes('fog'));
	const chaos = $derived(r.modifiers.includes('chaos'));
	const accent = $derived(r.team ? teamColor[r.team] : kindColor[r.kind]);

	const unlocked = $derived(game.unlocked);
	const open = $derived(game.roundOpen);
	const final = $derived(!!game.answer?.final);
	const interactive = $derived(open && unlocked && !game.paused && !game.isLocked && !game.busy && !final);

	let draft = $state<Answer | null>(null);
	let betOption = $state<Id | null>(null);
	let stake = $state(50);

	const a = $derived(game.answer?.value ?? null);
	const shown = $derived(draft ?? a);
	const pickedZone = $derived(shown?.kind === 'tap' ? shown.zoneId : null);
	const pickedOption = $derived(shown?.kind === 'option' || shown?.kind === 'bet' ? shown.optionId : null);
	const stoppedItem = $derived(shown?.kind === 'stop' ? shown.itemId : null);

	const readFrom = $derived(Date.parse(r.unlockAt) - 1500);
	const readFromIso = $derived(new Date(readFrom).toISOString());
	const readFrac = $derived(Math.min(1, Math.max(0, (clock.now - readFrom) / 1500)));
	const revealFrom = $derived(Date.parse(r.unlockAt));

	const askable = $derived(!!scenario?.sender.looksLikeClassmate && r.kind !== 'blitz');
	const askResult = $derived(game.asked ? game.askResults[game.asked.askId] : undefined);
	const verifyCostSec = $derived(Math.max(1, Math.round(game.verifyCostMs / 1000)));
	const showVerify = $derived(r.canVerify && r.kind !== 'blitz' && r.kind !== 'domain');
	const betReady = $derived(c.kind === 'bet' && !a && !final && !!betOption);
	const hasUnsentDraft = $derived(draft !== null && JSON.stringify(draft) !== JSON.stringify(a));
	const submitReady = $derived(c.kind !== 'bet' && c.kind !== 'blitz' && !final && hasUnsentDraft);
	const verifyLeft = $derived(Math.max(0, game.verifyBusyUntil - clock.now));
	const lockLeft = $derived(game.locked ? Math.max(0, clock.until(game.locked.until)) : 0);

	const heading = $derived(glue(c.kind === 'domain' ? c.prompt : t.round.instructions[r.kind]));
	/** The server's card label may start with an emoji ("⚡ Těžká"); we draw our own icon instead. */
	const cardLabel = $derived(r.card?.label.replace(/^[\p{Extended_Pictographic}\uFE0F\u200D\s]+/u, '') ?? '');

	const status = $derived.by(() => {
		if (!unlocked) return t.round.reading;
		if (!open) return final || a ? t.round.waitResult : t.round.timeUp;
		if (game.answer?.pending) return '…';
		if (final) return game.answer?.value === null ? t.round.sentFinal : t.round.sentWaiting;
		if (a && !hasUnsentDraft) return t.round.sent;
		return null;
	});

	function selectOption(id: Id) {
		if (!interactive) return;
		draft = { kind: 'option', optionId: id };
	}

	function selectZone(zoneId: Id) {
		if (!interactive) return;
		draft = { kind: 'tap', zoneId };
	}

	function selectStop(itemId: Id) {
		if (!interactive) return;
		draft = { kind: 'stop', itemId };
	}

	function submitDraft() {
		if (!interactive || !draft) return;
		const next = draft;
		draft = null;
		void game.submitAnswer(next);
	}

	function placeBet() {
		if (!interactive || !betOption) return;
		void game.submitAnswer({ kind: 'bet', optionId: betOption, percent: stake });
	}
</script>

<section class="relative flex flex-1 flex-col" style="--k:{accent}">
	<header class="head" bind:clientHeight={headH}>
		<div class="top">
			<div class="tags">
				<span class="count num">{t.round.of(r.index, r.total)}</span>
				{#if r.secretLabel}<span class="secret">{t.round.secret}</span>{/if}
			</div>
			<span class="mute-slot"><MuteButton {game} /></span>
			<div class="cd">
				<Countdown endsAt={r.endsAt} from={readFromIso} size={60} tick paused={game.paused} />
			</div>
			<h1 class="title">{heading}</h1>
		</div>

		{#if r.card || r.team || r.modifiers.length || game.inventory.shields || game.inventory.x2}
			<div class="chips mt-2.5">
				{#if r.card}
					<span class="chip card-drop">
						<Icon name="bolt" size={14} stroke={2.6} />{cardLabel}
						<b class="num">×{r.card.multiplier}</b>
					</span>
				{/if}
				{#if r.team}
					<span class="chip team"><span class="dot"></span>{t.round.team[r.team]}</span>
				{/if}
				{#each r.modifiers as m (m)}
					{#if m === 'streak'}
						<span class="chip streak">
							<Icon name="bolt" size={14} />{game.streak > 0
								? t.result.streak(game.streak)
								: t.round.modifiers.streak}
						</span>
					{:else}
						<span class="chip mod mod-{m}">{t.round.modifiers[m]}</span>
					{/if}
				{/each}
				{#if game.inventory.shields}
					<span class="chip inv"><Icon name="shield" size={14} />{game.inventory.shields}</span>
				{/if}
				{#if game.inventory.x2}<span class="chip inv">×2 · {game.inventory.x2}</span>{/if}
			</div>
		{/if}

		{#if !unlocked}
			<div class="read" aria-hidden="true"><i style="width:{readFrac * 100}%"></i></div>
		{/if}
	</header>

	<div class="body" class:dim={game.isLocked} aria-busy={game.verifying}>
		{#if game.verified && r.kind !== 'blitz'}
			<div class="verified animate-rise">
				<Icon name="eye" size={20} />
				<div class="min-w-0">
					<p class="eyebrow text-sky">{t.round.verifiedTitle}</p>
					<p class="mt-0.5 font-bold">{game.verified.realSender}</p>
					{#if game.verified.hint}<p class="mt-1 text-sm text-mute">{game.verified.hint}</p>{/if}
				</div>
			</div>
		{/if}

		{#if fog && open && r.kind !== 'var'}
			<p class="fog-hint">{game.busy && !game.verifying ? t.round.fogging : t.round.fogHint}</p>
		{/if}

		<div class="relative">
			{#if c.kind === 'tapFlag'}
				<ScenarioView
					scenario={c.scenario}
					mode="tap"
					selected={pickedZone ? [pickedZone] : []}
					{fog}
					unfogged={game.unfogged}
					disabled={!interactive}
					onTapZone={selectZone}
					onUnfog={(z) => game.unfog(z)}
				/>
			{:else if c.kind === 'liveChat'}
				<ScenarioView
					scenario={c.scenario}
					{revealFrom}
					{fog}
					unfogged={game.unfogged}
					disabled={!interactive}
					onUnfog={(z) => game.unfog(z)}
				/>
				<div class="mt-4">
					<OptionList
						options={c.replies}
						variant="chat"
						selected={pickedOption}
						disabled={!interactive}
						onPick={selectOption}
					/>
				</div>
			{:else if c.kind === 'var'}
				<ScenarioView
					scenario={c.scenario}
					mode="stop"
					{revealFrom}
					stoppedItemId={stoppedItem}
					disabled={!interactive}
					onStopItem={selectStop}
				/>
			{:else if c.kind === 'domain'}
				<OptionList
					options={c.options}
					variant="url"
					selected={pickedOption}
					disabled={!interactive}
					{fog}
					unfogged={game.unfogged}
					onPick={selectOption}
					onUnfog={(id) => game.unfog(id)}
				/>
			{:else if c.kind === 'blitz'}
				<BlitzDeck
					cards={c.cards}
					disabled={!interactive}
					submitted={!!a || final}
					canVerify={r.canVerify}
					verifying={game.verifying}
					{verifyCostSec}
					verifiedCards={game.verifiedCards}
					onVerify={(id) => game.verify(id)}
					onSubmit={(marks) => game.submitAnswer({ kind: 'swipe', marks })}
				/>
				{#if a || final}
					<div class="sent-big animate-rise">
						<Icon name="check" size={28} stroke={3} />
						<span>{t.round.sentFinal}</span>
					</div>
				{/if}
			{:else if c.kind === 'bet'}
				<div class="cap cap-bet" use:scrollFade>
					<ScenarioView
						scenario={c.scenario}
						{fog}
						unfogged={game.unfogged}
						disabled={!interactive}
						onUnfog={(z) => game.unfog(z)}
					/>
				</div>
				<div class="mt-4">
					<OptionList
						options={c.options}
						selected={pickedOption ?? betOption}
						disabled={!interactive}
						onPick={(id) => (betOption = id)}
					/>
				</div>
				<div class="stakes mt-4" role="radiogroup" aria-label={t.round.bet.stake}>
					<span class="eyebrow mr-1 self-center text-mute">{t.round.bet.stake}</span>
					{#each STAKES as s (s)}
						<button
							type="button"
							role="radio"
							aria-checked={stake === s}
							class="stake num"
							class:on={stake === s}
							disabled={!interactive}
							onclick={() => (stake = s)}
						>
							{s}
						</button>
					{/each}
				</div>
			{:else if c.kind === 'team'}
				<div class="cap cap-team" use:scrollFade>
					<ScenarioView scenario={c.scenario} />
				</div>
				<div class="mt-4">
					<OptionList
						options={c.options}
						selected={pickedOption}
						disabled={!interactive}
						onPick={selectOption}
					/>
				</div>
			{/if}

			{#if game.verifying}
				<div class="scan" aria-hidden="true"><i></i></div>
			{/if}
		</div>
	</div>

	<div class="bottom">
		{#if game.verifying}
			<div class="verify-progress" role="status">
				<span>{t.round.verifying}</span>
				<span class="bar"><i style="width:{(1 - verifyLeft / game.verifyCostMs) * 100}%"></i></span>
			</div>
		{:else if status}
			<p class="status" class:ok={!!a && open} aria-live="polite">{status}</p>
		{/if}

		<!-- One row of actions; a third one wraps to its own line instead of squeezing the others. -->
		{#if (submitReady || betReady || showVerify || askable) && open}
			<div class="actions">
				{#if submitReady}
					<button type="button" class="btn" disabled={!interactive} onclick={submitDraft}>
						<Icon name="check" />{t.round.submit}
					</button>
				{/if}
				{#if betReady}
					<button type="button" class="btn" disabled={!interactive} onclick={placeBet}>
						{t.round.bet.place(stake)}
					</button>
				{/if}
				{#if showVerify}
					<button
						type="button"
						class="btn btn-blaze"
						disabled={!!game.verified || game.verifying || !unlocked || game.paused || final}
						onclick={() => game.verify()}
					>
						<Icon name="eye" />{t.round.verify}
						<span class="cost num">{t.round.verifyCost(verifyCostSec)}</span>
					</button>
				{/if}
				{#if askable}
					{#if game.asked}
						<span class="ask-state" aria-live="polite">
							{#if askResult}
								{askResult.sentIt === false
									? t.round.askNo(askResult.fromNick, askResult.pointsGained)
									: askResult.sentIt
										? t.round.askYes(askResult.fromNick)
										: t.round.askNone(askResult.fromNick)}
							{:else}
								<span class="mini-spin" aria-hidden="true"></span>{t.round.askPending}
							{/if}
						</span>
					{:else}
						<button
							type="button"
							class="btn btn-ghost"
							disabled={!unlocked || game.paused || final}
							onclick={() => game.askFriend()}
						>
							<Icon name="message" />{t.round.ask}
						</button>
					{/if}
				{/if}
			</div>
		{/if}
	</div>

	{#if game.isLocked}
		<div class="lock" role="alert">
			<Icon name="lock" size={34} stroke={2.5} />
			<div>
				<p class="text-2xl font-black wide">{t.round.locked}</p>
				<p class="text-sm font-semibold opacity-85">{t.round.lockedWhy}</p>
			</div>
			<span class="ml-auto text-4xl font-black num">{Math.ceil(lockLeft / 1000)}</span>
		</div>
	{/if}
</section>

<ChaosLayer active={chaos && open && unlocked && !game.paused} top={headH} />

<style>
	.head {
		position: sticky;
		top: 0;
		z-index: 20;
		padding: max(0.8rem, env(safe-area-inset-top)) 1rem 0.75rem;
		background: color-mix(in oklab, var(--color-ink) 92%, transparent);
		backdrop-filter: blur(10px);
		-webkit-backdrop-filter: blur(10px);
		border-bottom: 1px solid color-mix(in oklab, var(--color-line) 60%, transparent);
	}
	/* Fixed slots: counter + tags | mute | countdown, the task under them. Nothing wraps into the timer. */
	.top {
		display: grid;
		grid-template-columns: minmax(0, 1fr) auto auto;
		grid-template-areas:
			'tags mute cd'
			'title title cd';
		align-items: center;
		column-gap: 0.35rem;
	}
	.tags {
		grid-area: tags;
		display: flex;
		align-items: center;
		gap: 0.45rem;
		min-width: 0;
		min-height: 2.75rem;
		white-space: nowrap;
		overflow: hidden;
	}
	.mute-slot {
		grid-area: mute;
		align-self: start;
	}
	.cd {
		grid-area: cd;
		align-self: start;
		margin-left: 0.4rem;
	}
	.title {
		grid-area: title;
		align-self: start;
		margin-top: 0.1rem;
		font-size: 1.35rem;
		line-height: 1.1;
		font-weight: 900;
		font-stretch: 112%;
		text-wrap: balance;
	}
	.count {
		padding: 0.2rem 0.55rem;
		border-radius: 0.45rem;
		background: var(--k);
		color: var(--color-ink);
		font-size: 0.85rem;
		font-weight: 900;
	}
	.secret {
		flex-shrink: 0;
		padding: 0.15rem 0.5rem;
		border-radius: 0.45rem;
		box-shadow: inset 0 0 0 1.5px var(--color-pop);
		color: var(--color-pop);
		font-size: 0.68rem;
		font-weight: 900;
		letter-spacing: 0.12em;
		text-transform: uppercase;
		transform: rotate(-2deg);
	}
	.chips {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 0.4rem;
		min-height: 2rem;
	}
	.chip {
		display: inline-flex;
		align-items: center;
		gap: 0.3rem;
		height: 1.75rem;
		padding: 0 0.6rem;
		border-radius: 999px;
		font-size: 0.78rem;
		font-weight: 800;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 1.5px var(--color-line);
	}
	.card-drop {
		background: var(--color-team-yellow);
		color: var(--color-ink);
		box-shadow: 0 3px 0 0 color-mix(in oklab, var(--color-team-yellow) 50%, black);
		animation: drop 0.6s var(--ease-spring) both;
	}
	@keyframes drop {
		from {
			transform: translateY(-24px) rotate(-14deg) scale(1.3);
			opacity: 0;
		}
	}
	.team {
		background: color-mix(in oklab, var(--k) 22%, var(--color-ink-2));
		box-shadow: inset 0 0 0 1.5px var(--k);
	}
	.team .dot {
		width: 0.6rem;
		height: 0.6rem;
		border-radius: 50%;
		background: var(--k);
	}
	.streak {
		background: var(--color-pop);
		color: var(--color-ink);
		box-shadow: none;
	}
	.mod-chaos {
		color: var(--color-blaze);
	}
	.mod-fog {
		color: var(--color-sky);
	}
	.mod-flip {
		color: var(--color-pop);
	}
	.inv {
		color: var(--color-ok);
	}
	.read {
		position: absolute;
		left: 0;
		right: 0;
		bottom: -1px;
		height: 3px;
		background: transparent;
	}
	.read i {
		display: block;
		height: 100%;
		background: var(--k);
	}
	.body {
		flex: 1;
		padding: 1rem 1rem 1.25rem;
		transition: opacity 0.2s;
	}
	/* Bet and team: the message scrolls inside its own box, so all four options and the bottom bar
	   fit on a 780 px phone without scrolling the page. */
	.cap {
		overflow-y: auto;
		overscroll-behavior: contain;
		border-radius: 1.6rem;
		scrollbar-width: none;
	}
	.cap::-webkit-scrollbar {
		display: none;
	}
	.cap-bet {
		max-height: 27svh;
	}
	.cap-team {
		max-height: 38svh;
	}
	.cap:global(.fade-b) {
		mask-image: linear-gradient(to bottom, #000 calc(100% - 3rem), transparent);
		-webkit-mask-image: linear-gradient(to bottom, #000 calc(100% - 3rem), transparent);
	}
	.body.dim {
		opacity: 0.35;
		pointer-events: none;
	}
	.verified {
		display: flex;
		gap: 0.7rem;
		margin-bottom: 0.9rem;
		padding: 0.8rem 0.95rem;
		border-radius: 1.1rem;
		background: color-mix(in oklab, var(--color-sky) 16%, var(--color-ink-2));
		box-shadow: inset 0 0 0 2px color-mix(in oklab, var(--color-sky) 55%, transparent);
	}
	.verified > :global(svg) {
		color: var(--color-sky);
		margin-top: 0.15rem;
	}
	.fog-hint {
		margin-bottom: 0.7rem;
		font-size: 0.85rem;
		font-weight: 700;
		color: var(--color-sky);
	}
	.stakes {
		display: flex;
		flex-wrap: wrap;
		gap: 0.4rem;
	}
	.stake {
		flex: 1;
		min-width: 2.9rem;
		height: 2.9rem;
		border-radius: 0.85rem;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px var(--color-line);
		font-weight: 900;
	}
	.stake::after {
		content: '%';
		font-size: 0.7em;
		opacity: 0.6;
		margin-left: 1px;
	}
	.stake.on {
		background: var(--color-pop);
		color: var(--color-ink);
		box-shadow: 0 3px 0 0 color-mix(in oklab, var(--color-pop) 50%, black);
	}
	.sent-big {
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 0.6rem;
		padding: 2.2rem 0;
		color: var(--color-ok);
		font-size: 1.6rem;
		font-weight: 900;
		font-stretch: 125%;
	}
	.scan {
		position: absolute;
		inset: 0;
		border-radius: 1.6rem;
		overflow: hidden;
		pointer-events: none;
		background: color-mix(in oklab, var(--color-sky) 8%, transparent);
	}
	.scan i {
		position: absolute;
		left: 0;
		right: 0;
		height: 3rem;
		background: linear-gradient(
			to bottom,
			transparent,
			color-mix(in oklab, var(--color-sky) 45%, transparent),
			transparent
		);
		animation: scan 1.1s ease-in-out infinite alternate;
	}
	@keyframes scan {
		from {
			top: -3rem;
		}
		to {
			top: 100%;
		}
	}
	.bottom {
		position: sticky;
		bottom: 0;
		z-index: 10;
		padding: 0.6rem 1rem max(1rem, env(safe-area-inset-bottom));
		background: linear-gradient(to top, var(--color-ink) 75%, transparent);
	}
	.status {
		text-align: center;
		font-size: 0.9rem;
		font-weight: 700;
		color: var(--color-mute);
		padding: 0.35rem 0;
	}
	.status.ok {
		color: var(--color-ok);
	}
	.actions {
		display: flex;
		flex-wrap: wrap;
		gap: 0.6rem;
		margin-top: 0.6rem;
	}
	.actions > :global(*) {
		flex: 1 1 9rem;
	}
	.bottom :global(.btn) {
		white-space: nowrap;
		padding-inline: 0.9rem;
	}
	.cost {
		white-space: nowrap;
		padding: 0.05rem 0.35rem;
		border-radius: 0.4rem;
		background: color-mix(in oklab, var(--color-ink) 22%, transparent);
		font-size: 0.78rem;
	}
	.verify-progress {
		display: flex;
		align-items: center;
		gap: 0.75rem;
		padding: 0.35rem 0;
		color: var(--color-sky);
		font-weight: 800;
		font-size: 0.9rem;
	}
	.verify-progress .bar {
		flex: 1;
		height: 0.4rem;
		border-radius: 999px;
		background: var(--color-ink-3);
		overflow: hidden;
	}
	.verify-progress .bar i {
		display: block;
		height: 100%;
		background: var(--color-sky);
	}
	.ask-state {
		flex: 1;
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 0.5rem;
		min-height: 3.25rem;
		padding: 0.5rem 0.8rem;
		border-radius: var(--radius-chunk);
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px var(--color-line);
		font-size: 0.85rem;
		font-weight: 700;
		text-align: center;
		line-height: 1.2;
	}
	.mini-spin {
		width: 0.95rem;
		height: 0.95rem;
		flex-shrink: 0;
		border-radius: 50%;
		border: 2px solid var(--color-sky);
		border-right-color: transparent;
		animation: spin 0.7s linear infinite;
	}
	.lock {
		position: fixed;
		z-index: 30;
		left: 0.75rem;
		right: 0.75rem;
		bottom: max(0.75rem, env(safe-area-inset-bottom));
		display: flex;
		align-items: center;
		gap: 0.9rem;
		padding: 1.1rem 1.2rem;
		border-radius: 1.4rem;
		color: var(--color-ink);
		background:
			repeating-linear-gradient(
				-45deg,
				transparent 0 14px,
				color-mix(in oklab, black 12%, transparent) 14px 28px
			),
			var(--color-alarm);
		box-shadow: 0 6px 0 0 var(--color-alarm-deep);
		animation: rise 0.35s var(--ease-spring) both;
	}
</style>
