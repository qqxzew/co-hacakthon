<!--
  ScenarioView: renders a contract `Scenario` the way the real thing looks on a phone (chat app, SMS,
  e-mail, web page, lock-screen notification). Used by the game (phone + projector), articles and the
  admin preview, so the scam a kid learns on is the scam they'd see.

  Interaction modes:
  - read    static
  - tap     every zone is a button (tapFlag, "najdi past"); `selected` zone ids are marked
  - stop    every message is a button (var round: "where should you have stopped?")
  - reveal  flags highlighted (+ optional heatmap / stopCounts / correctItemId)

  Links are never <a>: a scam link must not be clickable, ever.
-->
<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { Id, Scenario, ScenarioItem, Zone } from '$lib/api/types';
	import { brandByName } from '$lib/content/catalog';
	import { clock } from '$lib/game/clock.svelte';

	interface Props {
		scenario: Scenario;
		mode?: 'read' | 'tap' | 'stop' | 'reveal';
		size?: 'phone' | 'projector' | 'compact';
		selected?: Id[];
		flagZoneIds?: Id[];
		heatmap?: Record<Id, number> | null;
		stopCounts?: Record<Id, number> | null;
		correctItemId?: Id | null;
		stoppedItemId?: Id | null;
		/** Server-time ms from which item delayMs count (usually unlockAt). Omit to show all at once. */
		revealFrom?: number | null;
		fog?: boolean;
		unfogged?: Id[];
		disabled?: boolean;
		onTapZone?: (zoneId: Id) => void;
		onStopItem?: (itemId: Id) => void;
		onUnfog?: (zoneId: Id) => void;
		class?: string;
	}

	let {
		scenario,
		mode = 'read',
		size = 'phone',
		selected = [],
		flagZoneIds = [],
		heatmap = null,
		stopCounts = null,
		correctItemId = null,
		stoppedItemId = null,
		revealFrom = null,
		fog = false,
		unfogged = [],
		disabled = false,
		onTapZone,
		onStopItem,
		onUnfog,
		class: klass = ''
	}: Props = $props();

	const brand = $derived(brandByName(scenario.brand));
	const theme = $derived(themeFor(scenario));

	function themeFor(s: Scenario): string {
		if (s.channel !== 'chat') return s.channel;
		const id = brandByName(s.brand)?.id;
		if (id === 'disko') return 'chat-disko';
		if (id === 'instaglam') return 'chat-instaglam';
		if (id === 'chatapp') return 'chat-chatapp';
		if (id === 'wearly') return 'chat-wearly';
		return 'chat-plain';
	}

	const elapsed = $derived(revealFrom == null ? Infinity : clock.now - revealFrom);
	const visibleItems = $derived(scenario.items.filter((it) => (it.delayMs ?? 0) <= elapsed));
	const nextItem = $derived(scenario.items.find((it) => (it.delayMs ?? 0) > elapsed));
	const typing = $derived(
		!!nextItem && nextItem.from === 'them' && (nextItem.delayMs ?? 0) - elapsed < 1600 && elapsed >= 0
	);

	const heatMax = $derived(heatmap ? Math.max(1, ...Object.values(heatmap)) : 1);
	const stopMax = $derived(stopCounts ? Math.max(1, ...Object.values(stopCounts)) : 1);

	function initials(name: string) {
		const clean = name.replace(/[^\p{L}\p{N} ]/gu, '').trim();
		const parts = clean.split(/\s+/).filter(Boolean);
		return ((parts[0]?.[0] ?? '?') + (parts[1]?.[0] ?? '')).toUpperCase();
	}
	function smsInitials(name: string) {
		return /^[+\d]/.test(name) ? '#' : initials(name);
	}
	function hue(name: string) {
		let h = 0;
		for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) % 360;
		return h;
	}
	function isFlag(z: Zone) {
		return mode === 'reveal' && flagZoneIds.includes(z.zoneId);
	}
	function isFogged(z: Zone) {
		return fog && !unfogged.includes(z.zoneId);
	}
	function tapZone(z: Zone) {
		if (disabled) return;
		if (isFogged(z)) onUnfog?.(z.zoneId);
		else onTapZone?.(z.zoneId);
	}
	function heat(z: Zone) {
		return heatmap ? (heatmap[z.zoneId] ?? 0) : 0;
	}
	const lockDate = new Intl.DateTimeFormat('cs-CZ', { weekday: 'long', day: 'numeric', month: 'long' });
	const addressBar = $derived(
		scenario.items
			.flatMap((i) => i.parts)
			.find((p) => p.kind === 'link')
			?.text.split('/')[0] ??
			brand?.domain ??
			''
	);
</script>

{#snippet zone(z: Zone)}
	{@const flag = isFlag(z)}
	{@const fogged = isFogged(z)}
	{@const h = heat(z)}
	{#if mode === 'tap' || (fog && mode !== 'reveal')}
		<button
			type="button"
			class="zone zone-btn kind-{z.kind ?? 'text'}"
			class:is-selected={selected.includes(z.zoneId)}
			class:is-fogged={fogged}
			aria-pressed={selected.includes(z.zoneId)}
			aria-label={fogged ? 'Rozmazaný text, klepnutím ho odkryješ' : undefined}
			disabled={disabled || (mode !== 'tap' && !fogged)}
			data-zone={z.zoneId}
			onclick={() => tapZone(z)}
		>
			{#if fogged}<span class="fog-text">{z.text}</span>{:else}{z.text}{/if}
		</button>
	{:else}
		<span
			class="zone kind-{z.kind ?? 'text'}"
			class:is-flag={flag}
			class:is-selected={selected.includes(z.zoneId)}
			data-zone={z.zoneId}
			style={heatmap ? `--heat:${h / heatMax}` : undefined}
		>
			{z.text}{#if heatmap && h > 0}<span class="heat-badge num" aria-label="{h} klepnutí">{h}</span>{/if}
		</span>
	{/if}
{/snippet}

{#snippet bubbleBody(item: ScenarioItem)}
	{#each item.parts as z, i (z.zoneId)}
		{#if z.kind === 'button'}
			<span class="block mt-2">{@render zone(z)}</span>
		{:else if z.kind === 'image'}
			<span class="block my-1">{@render zone(z)}</span>
		{:else}
			{@render zone(z)}{#if i < item.parts.length - 1}{' '}{/if}
		{/if}
	{/each}
{/snippet}

{#snippet stopWrap(item: ScenarioItem, inner: Snippet)}
	{@const count = stopCounts?.[item.itemId] ?? 0}
	{#if mode === 'stop'}
		<button
			type="button"
			class="stop-target"
			class:is-stopped={stoppedItemId === item.itemId}
			{disabled}
			aria-pressed={stoppedItemId === item.itemId}
			aria-label="Zastavit u této zprávy"
			data-item={item.itemId}
			onclick={() => onStopItem?.(item.itemId)}
		>
			{@render inner()}
			{#if stoppedItemId === item.itemId}<span class="stop-flag">STOP</span>{/if}
		</button>
	{:else}
		<div class="relative" class:is-correct-stop={mode === 'reveal' && correctItemId === item.itemId}>
			{@render inner()}
			{#if mode === 'reveal' && correctItemId === item.itemId}<span class="stop-flag">STOP tady</span>{/if}
			{#if stopCounts && count > 0}
				<span class="stop-bar" style="--w:{(count / stopMax) * 100}%"><span class="num">{count}×</span></span>
			{/if}
		</div>
	{/if}
{/snippet}

<div class="sv sv-{size} theme-{theme} {klass}" data-channel={scenario.channel}>
	{#if scenario.channel === 'chat'}
		<header class="sv-head">
			<span class="sv-back" aria-hidden="true">‹</span>
			<span class="sv-ava" style="--h:{hue(scenario.sender.name)}" aria-hidden="true">
				{initials(scenario.sender.name)}
			</span>
			<span class="min-w-0 flex-1">
				<span class="sv-name">
					{scenario.sender.name}{#if scenario.sender.verified}<svg
							class="sv-verified"
							viewBox="0 0 16 16"
							aria-label="ověřený účet"
							role="img"
						>
							<circle cx="8" cy="8" r="8" /><path
								d="M4.5 8.2 7 10.5 11.5 5.8"
								fill="none"
								stroke="#fff"
								stroke-width="1.8"
								stroke-linecap="round"
								stroke-linejoin="round"
							/>
						</svg>{/if}
				</span>
				<span class="sv-sub">{scenario.sender.handle ?? (brand ? brand.name : 'online')}</span>
			</span>
			{#if brand}<span class="sv-app">{brand.name}</span>{/if}
		</header>
		<div class="sv-body">
			{#each visibleItems as item (item.itemId)}
				{#if item.from === 'system'}
					{@render stopWrap(item, systemCard)}
					{#snippet systemCard()}
						<div class="sv-system"><span class="sv-system-label">SMS</span>{@render bubbleBody(item)}</div>
					{/snippet}
				{:else}
					{@render stopWrap(item, bubble)}
					{#snippet bubble()}
						<div class="row" class:me={item.from === 'me'}>
							<div class="bubble">{@render bubbleBody(item)}</div>
						</div>
					{/snippet}
				{/if}
			{/each}
			{#if typing}<div class="row">
					<div class="bubble typing" aria-label="píše…"><i></i><i></i><i></i></div>
				</div>{/if}
		</div>
	{:else if scenario.channel === 'sms'}
		<header class="sv-head sms-head">
			<span class="sv-ava big" style="--h:{hue(scenario.sender.name)}" aria-hidden="true">
				{smsInitials(scenario.sender.name)}
			</span>
			<span class="sv-name">{scenario.sender.name}</span>
			<span class="sv-sub">{scenario.sender.handle ?? 'Textová zpráva'} · Dnes</span>
		</header>
		<div class="sv-body">
			{#each visibleItems as item (item.itemId)}
				{@render stopWrap(item, sms)}
				{#snippet sms()}
					<div class="row" class:me={item.from === 'me'}>
						<div class="bubble">{@render bubbleBody(item)}</div>
					</div>
				{/snippet}
			{/each}
			{#if typing}<div class="row">
					<div class="bubble typing" aria-label="píše…"><i></i><i></i><i></i></div>
				</div>{/if}
		</div>
	{:else if scenario.channel === 'email'}
		<header class="mail-head">
			<span class="sv-ava" style="--h:{hue(scenario.sender.name)}" aria-hidden="true">
				{initials(scenario.sender.name)}
			</span>
			<span class="min-w-0">
				<span class="sv-name">{scenario.sender.name}</span>
				<span class="sv-sub">{scenario.sender.handle ?? ''}</span>
			</span>
		</header>
		<div class="mail-body">
			{#each visibleItems as item (item.itemId)}
				{@render stopWrap(item, para)}
				{#snippet para()}<p>{@render bubbleBody(item)}</p>{/snippet}
			{/each}
		</div>
	{:else if scenario.channel === 'web'}
		<header class="web-bar">
			<svg viewBox="0 0 16 16" width="12" height="12" aria-hidden="true">
				<path d="M4 7V5a4 4 0 0 1 8 0v2M3 7h10v7H3z" fill="none" stroke="currentColor" stroke-width="1.5" />
			</svg>
			<span class="truncate">{addressBar}</span>
		</header>
		<div class="web-body">
			{#each visibleItems as item, i (item.itemId)}
				{@render stopWrap(item, block)}
				{#snippet block()}<div class:web-title={i === 0}>{@render bubbleBody(item)}</div>{/snippet}
			{/each}
		</div>
	{:else}
		<div class="lock">
			<div class="lock-time num" aria-hidden="true">9:41</div>
			<div class="lock-date" aria-hidden="true">{lockDate.format(clock.now)}</div>
			{#each visibleItems as item (item.itemId)}
				{@render stopWrap(item, notif)}
				{#snippet notif()}
					<div class="notif">
						<div class="notif-top">
							<span
								class="notif-icon"
								style="--h:{hue(scenario.brand ?? scenario.sender.name)}"
								aria-hidden="true"
							>
								{(scenario.brand ?? scenario.sender.name).slice(0, 1)}
							</span>
							<span class="notif-app">{scenario.brand ?? scenario.sender.name}</span>
							<span class="notif-when">teď</span>
						</div>
						<div class="notif-title">{scenario.sender.name}</div>
						<div class="notif-text">{@render bubbleBody(item)}</div>
					</div>
				{/snippet}
			{/each}
		</div>
	{/if}
</div>

<style>
	.sv {
		--fs: 15px;
		font-family: var(--font-phone);
		font-size: var(--fs);
		line-height: 1.35;
		border-radius: 1.6em;
		overflow: hidden;
		display: flex;
		flex-direction: column;
		text-align: left;
		-webkit-font-smoothing: antialiased;
		letter-spacing: -0.005em;
	}
	.sv-projector {
		--fs: clamp(18px, 1.9vw, 30px);
	}
	.sv-compact {
		--fs: 13px;
		border-radius: 1.2em;
	}

	/* ── chat chrome ── */
	.sv-head {
		display: flex;
		align-items: center;
		gap: 0.6em;
		padding: 0.75em 0.9em;
		border-bottom: 1px solid var(--line);
		background: var(--head);
		color: var(--fg);
	}
	.sv-back {
		font-size: 1.7em;
		line-height: 1;
		opacity: 0.6;
		margin-top: -0.1em;
	}
	.sv-ava {
		display: grid;
		place-items: center;
		width: 2.3em;
		height: 2.3em;
		border-radius: 50%;
		font-weight: 600;
		font-size: 0.85em;
		color: #fff;
		background: hsl(var(--h) 45% 42%);
		flex-shrink: 0;
	}
	.sv-ava.big {
		width: 3.4em;
		height: 3.4em;
		font-size: 1em;
	}
	.sv-name {
		display: flex;
		align-items: center;
		gap: 0.3em;
		font-weight: 600;
		white-space: nowrap;
		overflow: hidden;
		text-overflow: ellipsis;
	}
	.sv-sub {
		display: block;
		font-size: 0.78em;
		opacity: 0.7;
		white-space: nowrap;
		overflow: hidden;
		text-overflow: ellipsis;
	}
	.sv-verified {
		width: 1em;
		height: 1em;
		fill: #3b9bff;
		flex-shrink: 0;
	}
	.sv-app {
		font-size: 0.7em;
		font-weight: 700;
		letter-spacing: 0.06em;
		text-transform: uppercase;
		opacity: 0.7;
	}
	.sv-body {
		display: flex;
		flex-direction: column;
		gap: 0.4em;
		padding: 0.9em 0.75em 1.1em;
		background: var(--bg);
		color: var(--fg);
		flex: 1;
	}
	.row {
		display: flex;
		justify-content: flex-start;
	}
	.row.me {
		justify-content: flex-end;
	}
	.bubble {
		max-width: 82%;
		padding: 0.5em 0.8em;
		border-radius: 1.15em;
		border-bottom-left-radius: 0.35em;
		background: var(--them);
		color: var(--them-fg, var(--fg));
		overflow-wrap: anywhere;
		animation: pop 0.28s var(--ease-out-quint) both;
	}
	.row.me .bubble {
		background: var(--me);
		color: var(--me-fg, #fff);
		border-bottom-left-radius: 1.15em;
		border-bottom-right-radius: 0.35em;
	}
	@keyframes pop {
		from {
			opacity: 0;
			transform: translateY(6px) scale(0.97);
		}
	}
	.typing {
		display: inline-flex;
		gap: 0.25em;
		padding: 0.75em 0.9em;
	}
	.typing i {
		width: 0.42em;
		height: 0.42em;
		border-radius: 50%;
		background: currentColor;
		opacity: 0.45;
		animation: dot 1.1s infinite;
	}
	.typing i:nth-child(2) {
		animation-delay: 0.15s;
	}
	.typing i:nth-child(3) {
		animation-delay: 0.3s;
	}
	@keyframes dot {
		0%,
		60%,
		100% {
			transform: translateY(0);
			opacity: 0.35;
		}
		30% {
			transform: translateY(-0.25em);
			opacity: 0.8;
		}
	}
	.sv-system {
		margin: 0.4em auto;
		max-width: 92%;
		padding: 0.6em 0.8em;
		border-radius: 0.9em;
		background: var(--sys, rgba(127, 127, 127, 0.18));
		font-size: 0.9em;
	}
	.sv-system-label {
		display: block;
		font-size: 0.72em;
		font-weight: 700;
		letter-spacing: 0.08em;
		opacity: 0.7;
		margin-bottom: 0.15em;
	}

	/* themes (fictional apps; each just "feels like" a kind of app) */
	.theme-chat-plain {
		--bg: #15181b;
		--head: #1b1f23;
		--fg: #eceef0;
		--them: #272b30;
		--me: #3478f6;
		--line: #262a2f;
	}
	.theme-chat-disko {
		--bg: #2a2c38;
		--head: #23252f;
		--fg: #e6e7ee;
		--them: #3a3d4d;
		--me: #6c69f2;
		--line: #1f2029;
	}
	.theme-chat-instaglam {
		--bg: #000;
		--head: #000;
		--fg: #f5f5f5;
		--them: #262626;
		--me: linear-gradient(135deg, #7b3fe4, #c13584);
		--line: #1c1c1c;
	}
	.theme-chat-chatapp {
		--bg: #0c1714;
		--head: #16211e;
		--fg: #e7ecea;
		--them: #1f2c29;
		--me: #12634f;
		--line: #1c2825;
	}
	.theme-chat-wearly {
		--bg: #f5f4f0;
		--head: #ffffff;
		--fg: #1c1d1f;
		--them: #ffffff;
		--me: #0a9a85;
		--line: #e4e2dc;
		--sys: #e8e6e0;
	}
	.theme-chat-wearly .bubble {
		box-shadow: 0 1px 0 #e1ded6;
	}
	.theme-sms {
		--bg: #000;
		--head: #111214;
		--fg: #f2f2f2;
		--them: #26252a;
		--me: #0b84ff;
		--line: #1d1d20;
	}
	.sms-head {
		flex-direction: column;
		gap: 0.25em;
		padding-top: 1em;
		text-align: center;
	}
	.sms-head .sv-sub {
		text-align: center;
	}

	/* ── e-mail ── */
	.theme-email {
		background: #fbfbfa;
		color: #1f2328;
	}
	.mail-head {
		display: flex;
		gap: 0.7em;
		align-items: center;
		padding: 1em 1.1em 0.8em;
		border-bottom: 1px solid #e6e6e3;
	}
	.mail-body {
		padding: 1em 1.1em 1.3em;
		display: flex;
		flex-direction: column;
		gap: 0.8em;
	}

	/* ── web ── */
	.theme-web {
		background: #fff;
		color: #1b1b1b;
	}
	.web-bar {
		display: flex;
		align-items: center;
		gap: 0.45em;
		margin: 0.6em;
		padding: 0.45em 0.8em;
		border-radius: 0.8em;
		background: #eef0f2;
		color: #3c4043;
		font-size: 0.85em;
	}
	.web-body {
		padding: 0.6em 1.1em 1.4em;
		display: flex;
		flex-direction: column;
		gap: 0.7em;
	}
	.web-title {
		font-size: 1.35em;
		font-weight: 700;
		line-height: 1.2;
	}

	/* ── lock screen ── */
	.theme-notification {
		background:
			radial-gradient(120% 80% at 20% 0%, #3a5a8c 0%, transparent 60%),
			radial-gradient(100% 70% at 100% 100%, #7a3d6b 0%, transparent 60%), #10141f;
		color: #fff;
	}
	.lock {
		padding: 1.2em 0.8em 1.2em;
		display: flex;
		flex-direction: column;
		gap: 0.55em;
	}
	.lock-time {
		text-align: center;
		font-size: 3.4em;
		font-weight: 600;
		line-height: 1;
		letter-spacing: -0.02em;
	}
	.lock-date {
		text-align: center;
		font-size: 0.85em;
		opacity: 0.8;
		margin-bottom: 0.6em;
	}
	.notif {
		background: rgba(245, 245, 250, 0.16);
		backdrop-filter: blur(14px);
		-webkit-backdrop-filter: blur(14px);
		border-radius: 1.2em;
		padding: 0.7em 0.85em 0.8em;
		animation: pop 0.3s var(--ease-out-quint) both;
	}
	.notif-top {
		display: flex;
		align-items: center;
		gap: 0.45em;
		font-size: 0.78em;
		opacity: 0.85;
	}
	.notif-icon {
		display: grid;
		place-items: center;
		width: 1.5em;
		height: 1.5em;
		border-radius: 0.4em;
		font-weight: 800;
		background: hsl(var(--h) 60% 50%);
		color: #fff;
	}
	.notif-app {
		text-transform: uppercase;
		letter-spacing: 0.05em;
		font-weight: 600;
		flex: 1;
	}
	.notif-title {
		font-weight: 600;
		margin-top: 0.3em;
	}

	/* ── zones ── */
	.zone {
		border-radius: 0.3em;
		transition:
			background 0.2s,
			box-shadow 0.2s;
	}
	.zone.kind-link {
		color: var(--link, #4aa3ff);
		text-decoration: underline;
		text-underline-offset: 0.15em;
		overflow-wrap: anywhere;
	}
	.theme-chat-wearly .zone.kind-link,
	.theme-email .zone.kind-link,
	.theme-web .zone.kind-link {
		--link: #0b62d6;
	}
	.zone.kind-button {
		display: inline-block;
		padding: 0.45em 1em;
		border-radius: 0.6em;
		background: #2f6fec;
		color: #fff;
		font-weight: 600;
		text-decoration: none;
	}
	.zone.kind-image {
		display: grid;
		place-items: center;
		min-height: 5em;
		padding: 0.6em;
		border-radius: 0.7em;
		background: repeating-linear-gradient(
			45deg,
			rgba(128, 128, 128, 0.25) 0 8px,
			rgba(128, 128, 128, 0.15) 8px 16px
		);
		font-size: 0.85em;
		font-style: italic;
	}
	.zone-btn {
		position: relative;
		font: inherit;
		color: inherit;
		text-align: inherit;
		background: transparent;
		border: 0;
		padding: 0.05em 0.1em;
		margin: -0.05em -0.1em;
		cursor: pointer;
		box-shadow: inset 0 -0.12em 0 rgba(214, 243, 61, 0.28);
		-webkit-tap-highlight-color: transparent;
	}
	/* Hit slop: a one-line zone is ~22 px tall on a phone, so invisible pseudo-elements grow the target
	   to 40+ px without moving the text. Both sit on negative layers inside the zone's own container, so
	   a neighbouring zone's real box always wins over slop. ::before (sideways) beats ::after (up and
	   down), so the space beside a line belongs to that line, not to the zone stacked below it. */
	:has(> .zone-btn) {
		isolation: isolate;
	}
	.zone-btn::before,
	.zone-btn::after {
		content: '';
		position: absolute;
		inset: 0 -8px;
		z-index: -1;
	}
	.zone-btn::after {
		inset: -10px -8px;
		z-index: -2;
	}
	.zone-btn:hover:not(:disabled) {
		background: rgba(214, 243, 61, 0.14);
	}
	.zone-btn:disabled {
		cursor: default;
		box-shadow: none;
	}
	.zone.is-selected {
		background: var(--color-lure) !important;
		color: var(--color-ink) !important;
		box-shadow: 0 0 0 0.15em var(--color-lure);
		text-decoration-color: var(--color-ink);
	}
	/* Blur the text, not the button: a filter on the button would make it its own stacking context
	   and lift its hit slop above the neighbouring zones. */
	.fog-text {
		display: inline-block;
		filter: blur(0.32em);
		user-select: none;
	}
	.zone.is-flag {
		background: color-mix(in oklab, var(--color-lure) 85%, transparent);
		color: var(--color-ink);
		box-shadow: 0 0 0 0.15em var(--color-lure);
		text-decoration-color: var(--color-ink);
	}
	.zone[style*='--heat'] {
		background: color-mix(in oklab, var(--color-blaze) calc(var(--heat) * 75%), transparent);
		position: relative;
	}
	.zone.is-flag[style*='--heat'] {
		background: var(--color-lure);
	}
	.heat-badge {
		display: inline-grid;
		place-items: center;
		min-width: 1.5em;
		height: 1.5em;
		margin-left: 0.3em;
		padding: 0 0.35em;
		border-radius: 999px;
		background: var(--color-ink);
		color: var(--color-bone);
		font-family: var(--font-sans);
		font-size: 0.65em;
		font-weight: 800;
		vertical-align: 0.2em;
	}

	/* ── var / stop ── */
	.stop-target {
		all: unset;
		display: block;
		position: relative;
		cursor: pointer;
		border-radius: 1em;
		outline-offset: 2px;
		-webkit-tap-highlight-color: transparent;
	}
	.stop-target:hover:not(:disabled) :global(.bubble),
	.stop-target:hover:not(:disabled) :global(.notif) {
		filter: brightness(1.15);
	}
	.stop-target:focus-visible {
		outline: 3px solid var(--color-lure);
	}
	.stop-target.is-stopped :global(.bubble) {
		box-shadow: 0 0 0 0.18em var(--color-alarm);
	}
	.stop-flag {
		position: absolute;
		top: -0.55em;
		right: 0.2em;
		padding: 0.15em 0.55em;
		border-radius: 0.35em;
		background: var(--color-alarm);
		color: var(--color-ink);
		font-family: var(--font-sans);
		font-size: 0.7em;
		font-weight: 800;
		letter-spacing: 0.06em;
		transform: rotate(3deg);
	}
	.is-correct-stop :global(.bubble) {
		box-shadow: 0 0 0 0.18em var(--color-lure);
	}
	.is-correct-stop .stop-flag {
		background: var(--color-lure);
		color: var(--color-ink);
	}
	.stop-bar {
		display: block;
		height: 0.5em;
		margin: 0.25em 0 0.2em;
		width: var(--w);
		min-width: 2.5em;
		border-radius: 999px;
		background: var(--color-blaze);
		position: relative;
	}
	.stop-bar span {
		position: absolute;
		left: calc(100% + 0.4em);
		top: 50%;
		transform: translateY(-50%);
		font-family: var(--font-sans);
		font-size: 0.7em;
		font-weight: 800;
		color: var(--fg, currentColor);
		white-space: nowrap;
	}
</style>
