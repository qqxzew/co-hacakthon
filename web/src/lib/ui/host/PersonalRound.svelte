<!--
  Personal round: every kid has a different scenario, so the projector shows no content, only the
  class answering. One phone per player; they light up as answers come in, in a scattered order.
-->
<script lang="ts">
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import { vp } from './viewport.svelte';

	interface Props {
		answered: number;
		players: number;
		ended: boolean;
		seed: string;
	}
	let { answered, players, ended, seed }: Props = $props();

	const n = $derived(Math.max(players, answered, 1));
	// Deterministic shuffle per round, so phones light up "randomly" but don't jump on re-render.
	const order = $derived.by(() => {
		let h = 0;
		for (const ch of seed) h = (h * 33 + ch.charCodeAt(0)) >>> 0;
		const idx = Array.from({ length: n }, (_, i) => i);
		for (let i = idx.length - 1; i > 0; i--) {
			h = (h * 1103515245 + 12345) >>> 0;
			const j = h % (i + 1);
			[idx[i], idx[j]] = [idx[j], idx[i]];
		}
		const rank = new Array<number>(n);
		idx.forEach((v, k) => (rank[v] = k));
		return rank;
	});
	const cols = $derived(n <= 12 ? 6 : n <= 24 ? 8 : 10);
	const phone = $derived(n <= 12 ? 7 : n <= 24 ? 5.4 : 4.2);
</script>

<div
	class="grid min-h-0 flex-1 grid-cols-12 items-center gap-[calc(var(--u)*3)] px-[calc(var(--u)*4)] pb-[calc(var(--u)*4)]"
>
	<div class="col-span-5">
		{#if ended}
			<p class="t-huge num font-black whitespace-nowrap semiwide text-lure host-pop">
				{t.quiz.personalDone(answered, players)}
			</p>
			<p class="t-lg mt-[calc(var(--u)*1)] font-extrabold semiwide">{t.quiz.answered}</p>
			<p class="t-md mt-[calc(var(--u)*2)] text-mute">{t.quiz.personalDoneHint}</p>
		{:else}
			<p class="t-xl font-black wide">{t.quiz.personalTitle}</p>
		{/if}
	</div>
	<div class="col-span-7 flex justify-center">
		<ul
			class="grid gap-[calc(var(--u)*1.2)]"
			style="grid-template-columns: repeat({cols}, auto)"
			aria-label="{answered} / {players} {t.quiz.answered}"
		>
			{#each Array.from({ length: n }, (_, i) => i) as i (i)}
				{@const on = order[i] < answered || ended}
				<li
					class="phone grid place-items-center"
					class:on
					style="width:{vp.px(phone)}px; height:{vp.px(phone * 1.7)}px; animation-delay:{(i % 7) * -0.45}s"
				>
					{#if on}
						<span class="host-pop text-ink"><Icon name="check" size={vp.px(phone * 0.55)} stroke={3} /></span>
					{:else}
						<span class="dots" aria-hidden="true"><i></i><i></i><i></i></span>
					{/if}
				</li>
			{/each}
		</ul>
	</div>
</div>

<style>
	.phone {
		border-radius: 22%/13%;
		border: 2px solid var(--color-line);
		background: var(--color-ink-2);
		transition:
			background 0.35s,
			border-color 0.35s,
			transform 0.35s var(--ease-spring);
		animation: idle 3.2s ease-in-out infinite;
	}
	.phone.on {
		background: var(--color-lure);
		border-color: var(--color-lure);
		animation: none;
		transform: translateY(-4%);
		box-shadow: 0 0.4em 0 0 var(--color-lure-deep);
	}
	@keyframes idle {
		0%,
		100% {
			transform: rotate(-2deg);
		}
		50% {
			transform: rotate(2deg);
		}
	}
	.dots {
		display: flex;
		gap: 12%;
		width: 50%;
		justify-content: center;
	}
	.dots i {
		width: 22%;
		aspect-ratio: 1;
		border-radius: 50%;
		background: var(--color-mute);
		opacity: 0.5;
		animation: dot 1.2s infinite;
	}
	.dots i:nth-child(2) {
		animation-delay: 0.2s;
	}
	.dots i:nth-child(3) {
		animation-delay: 0.4s;
	}
	@keyframes dot {
		0%,
		60%,
		100% {
			opacity: 0.35;
		}
		30% {
			opacity: 1;
		}
	}
</style>
