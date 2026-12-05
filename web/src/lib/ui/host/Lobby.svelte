<!--
  Lobby on the projector: the join code and QR are the hero, the roster fills up underneath.
  The teacher's own player QR is hidden behind a click so the class can't scan it.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { backOut } from 'svelte/easing';
	import { fly, scale } from 'svelte/transition';
	import type { PlayerPublic } from '$lib/api/types';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import type { HostGame } from '$lib/game/host.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import QrCode from './QrCode.svelte';
	import { vp } from './viewport.svelte';

	interface Props {
		game: HostGame;
		joinUrl: string;
		displayUrl: string;
		teacherUrl: string | null;
		onKick: (p: PlayerPublic) => void;
	}
	let { game, joinUrl, displayUrl, teacherUrl, onKick }: Props = $props();

	const chars = $derived(game.code.split(''));
	const count = $derived(game.players.length);
	// Largest avatar (in --u) at which the whole class fits the roster box, so 30+ players stay on one screen.
	let rosterW = $state(0);
	let rosterH = $state(0);
	let listEl = $state<HTMLUListElement | null>(null);
	// Tile height / avatar size, measured from a rendered tile (avatar + name line).
	let ratio = $state(1.9);
	const tile = $derived.by(() => {
		const u = vp.u;
		if (!rosterW || !rosterH || !count) return 6.6;
		for (let t = 6.6; t > 2.4; t -= 0.1) {
			const liW = 1.9 * t * u;
			const gapX = 1.4 * u;
			const rowH = (ratio * t * 1.03 + 1.2) * u;
			const cols = Math.max(1, Math.floor((rosterW + gapX) / (liW + gapX)));
			if (Math.ceil(count / cols) * rowH - 1.2 * u <= rosterH) return t;
		}
		return 2.4;
	});

	// Players already here when the projector opened don't get the arrival ring.
	let initial = $state<string[]>([]);
	let mounted = $state(false);
	onMount(() => {
		initial = game.players.map((p) => p.playerId);
		mounted = true;
	});

	$effect(() => {
		const li = listEl?.firstElementChild as HTMLElement | null | undefined;
		const px = tile * vp.u;
		if (!li || !px) return;
		const r = li.offsetHeight / px;
		if (Math.abs(r - ratio) > 0.03) ratio = r;
	});

	let teacherOpen = $state(false);
	let hideTimer: ReturnType<typeof setTimeout> | null = null;
	function toggleTeacher() {
		teacherOpen = !teacherOpen;
		if (hideTimer) clearTimeout(hideTimer);
		if (teacherOpen) hideTimer = setTimeout(() => (teacherOpen = false), 60_000);
	}
	onMount(() => () => {
		if (hideTimer) clearTimeout(hideTimer);
	});
	function onKey(e: KeyboardEvent) {
		if (e.key === 'Escape' && teacherOpen) toggleTeacher();
	}
</script>

<svelte:window onkeydown={onKey} />

<section class="relative grid h-full grid-rows-[auto_1fr] px-[calc(var(--u)*4)] pt-[calc(var(--u)*3.2)]">
	<!-- Join: code + QR -->
	<div class="grid grid-cols-[1fr_auto] items-end gap-[calc(var(--u)*4)]">
		<div class="min-w-0 pb-[calc(var(--u)*1)]">
			<h1 class="t-md font-extrabold semiwide text-lure">{t.lobby.join}</h1>
			<p class="t-sm mt-[calc(var(--u)*1.2)] text-mute">{t.lobby.openOn}</p>
			<p class="t-lg font-extrabold semiwide break-all text-bone">
				{displayUrl}
			</p>
			<p class="t-sm mt-[calc(var(--u)*2.4)] text-mute">{t.lobby.code}</p>
			<div
				class="mt-[calc(var(--u)*0.8)] flex gap-[calc(var(--u)*0.9)]"
				aria-label="{t.lobby.code} {game.code}"
			>
				{#each chars as ch, i (i)}
					<span
						class="code-tile t-huge num grid place-items-center font-black semiwide text-bone"
						style="animation-delay:{i * 70}ms"
						aria-hidden="true"
					>
						{ch}
					</span>
				{/each}
			</div>
		</div>
		<figure class="relative mr-[calc(var(--u)*2)] mb-[calc(var(--u)*0.6)]">
			<div class="qr-card bg-bone p-[calc(var(--u)*1.3)]">
				<QrCode
					text={joinUrl}
					label={t.lobby.qrLabel(`${displayUrl}/${game.code}`)}
					class="size-[calc(var(--u)*23)]"
				/>
			</div>
			<figcaption
				class="t-sm absolute -bottom-[calc(var(--u)*4.4)] -left-[calc(var(--u)*13)] flex items-center gap-2 font-semibold text-mute"
			>
				{t.lobby.orScan}
				<svg
					viewBox="0 0 60 40"
					class="h-[calc(var(--u)*3)] w-auto -translate-y-1/3 text-lure"
					aria-hidden="true"
				>
					<path
						d="M4 34 C 20 34, 40 30, 52 8 M52 8 l-10 3 M52 8 l1 10"
						fill="none"
						stroke="currentColor"
						stroke-width="3"
						stroke-linecap="round"
						stroke-linejoin="round"
					/>
				</svg>
			</figcaption>
		</figure>
	</div>

	<!-- Roster -->
	<div
		class="mt-[calc(var(--u)*3.4)] grid min-h-0 grid-cols-[calc(var(--u)*17)_1fr] gap-[calc(var(--u)*2.5)] border-t border-line pt-[calc(var(--u)*2.2)] pb-[calc(var(--u)*5)]"
	>
		<div aria-live="polite">
			{#key count}
				<p class="t-huge num font-black wide text-lure host-pop">{count}</p>
			{/key}
			<p class="t-sm mt-[calc(var(--u)*0.6)] font-extrabold semiwide">
				{t.lobby.players(count)}<br /><span class="text-mute">{t.lobby.inLobby}</span>
			</p>
		</div>

		{#if count === 0}
			<div class="flex items-start gap-[calc(var(--u)*2)] pt-[calc(var(--u)*1.5)]">
				<div class="relative h-[calc(var(--u)*12)] w-[2px]">
					<span class="fishline left-0 h-full"></span>
				</div>
				<p class="t-lg font-extrabold semiwide text-mute">{t.lobby.empty}</p>
			</div>
		{:else}
			<ul
				class="flex min-h-0 flex-wrap content-start gap-x-[calc(var(--u)*1.4)] gap-y-[calc(var(--u)*1.2)] overflow-hidden"
				style="--tile:calc(var(--u) * {tile})"
				bind:this={listEl}
				bind:clientWidth={rosterW}
				bind:clientHeight={rosterH}
			>
				{#each game.players as p (p.playerId)}
					<li
						class="group relative flex w-[calc(var(--tile)*1.9)] flex-col items-center gap-[calc(var(--u)*0.5)]"
						in:scale={{ start: 0.3, duration: 520, easing: backOut }}
						out:fly={{ y: 30, duration: 300 }}
					>
						<span class="relative">
							{#if mounted && !initial.includes(p.playerId)}<span class="arrive-ring"></span>{/if}
							<Avatar avatar={p.avatar} cosmetics={p.cosmetics} size={vp.px(tile)} title={p.nick} />
							<button
								type="button"
								class="kick absolute -top-1 -right-1 grid size-8 place-items-center rounded-full bg-ink-3 text-bone opacity-0 shadow-lg ring-1 ring-line transition group-hover:opacity-100 focus-visible:opacity-100 hover:bg-alarm"
								aria-label="{t.lobby.kick}: {p.nick}"
								title={t.lobby.kick}
								onclick={() => onKick(p)}
							>
								<Icon name="close" size={16} stroke={2.6} />
							</button>
						</span>
						<span class="w-full truncate text-center font-bold" style="font-size:calc(var(--tile) * 0.24)">
							{p.nick}
						</span>
					</li>
				{/each}
			</ul>
		{/if}
	</div>

	<!-- Teacher corner (bottom-left): settings + own player QR -->
	<div class="absolute bottom-4 left-4 z-30 flex flex-col items-start gap-2">
		{#if teacherOpen}
			<div
				class="w-[min(22rem,calc(100vw-2rem))] rounded-2xl border border-line bg-ink-2 p-4 shadow-[0_18px_60px_-10px_rgb(0_0_0/0.7)]"
				transition:fly={{ y: 12, duration: 180 }}
			>
				<p class="font-extrabold semiwide">{t.lobby.teacherTitle}</p>
				{#if teacherUrl}
					<div class="mt-3 flex items-start gap-3">
						<div class="shrink-0 rounded-xl bg-bone p-2">
							<QrCode text={teacherUrl} label={t.lobby.teacherTitle} class="size-32" />
						</div>
						<p class="text-sm text-mute">{t.lobby.teacherBody}</p>
					</div>
				{:else}
					<p class="mt-2 text-sm text-mute">{t.lobby.teacherMissing}</p>
				{/if}
				<button type="button" class="btn btn-ghost btn-sm mt-3 w-full" onclick={toggleTeacher}>
					{t.lobby.teacherHide}
				</button>
			</div>
		{/if}
		<div class="flex flex-wrap items-center gap-3">
			<button
				type="button"
				class="rounded-xl border border-line/80 bg-ink-2/80 px-3 py-2 text-sm font-semibold text-mute hover:text-bone"
				aria-expanded={teacherOpen}
				onclick={toggleTeacher}
			>
				<span class="inline-flex items-center gap-2">
					<Icon name="phone" size={16} />{t.lobby.teacherJoin}
				</span>
			</button>
			{#if game.settings}
				<span class="text-sm text-mute/80">{t.lobby.settings(game.settings)}</span>
			{/if}
		</div>
	</div>
</section>

<style>
	.code-tile {
		width: 0.98em;
		height: 1.14em;
		border-radius: 0.14em;
		background: var(--color-ink-3);
		box-shadow:
			0 0.07em 0 0 color-mix(in oklab, var(--color-ink) 60%, black),
			inset 0 -0.035em 0 0 var(--color-lure);
		animation: rise 0.5s var(--ease-out-quint) both;
	}
	.qr-card {
		border-radius: calc(var(--u) * 1.4);
		transform: rotate(-1.6deg);
		box-shadow:
			0 calc(var(--u) * 0.5) 0 0 color-mix(in oklab, var(--color-bone) 62%, var(--color-ink)),
			0 calc(var(--u) * 2) calc(var(--u) * 5) -1rem rgb(0 0 0 / 0.6);
	}
	.arrive-ring {
		position: absolute;
		inset: -6%;
		border-radius: 999px;
		border: 3px solid var(--color-lure);
		animation: ring 1.1s ease-out forwards;
		pointer-events: none;
	}
	@keyframes ring {
		from {
			transform: scale(0.7);
			opacity: 1;
		}
		to {
			transform: scale(1.5);
			opacity: 0;
		}
	}
</style>
