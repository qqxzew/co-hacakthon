<!-- Shop break: a big countdown while the class buys on their phones, the current top 5 alongside. -->
<script lang="ts">
	import type { Leaderboard } from '$lib/api/types';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Countdown from '$lib/ui/Countdown.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import { vp } from './viewport.svelte';

	interface Props {
		endsAt: string;
		board: Leaderboard | null;
		paused: boolean;
	}
	let { endsAt, board, paused }: Props = $props();
	const top = $derived(board?.entries.slice(0, 5) ?? []);
</script>

<div
	class="grid min-h-0 flex-1 grid-cols-12 items-center gap-[calc(var(--u)*3)] px-[calc(var(--u)*4)] py-[calc(var(--u)*4)]"
>
	<div class="col-span-7 flex items-center gap-[calc(var(--u)*3)] pr-[calc(var(--u)*2)]">
		<div class="shrink-0">
			<Countdown {endsAt} size={vp.px(20)} {paused} />
		</div>
		<div class="min-w-0">
			<span class="text-blaze"><Icon name="coin" size={vp.px(6.5)} stroke={1.8} /></span>
			<h2 class="t-xl mt-[calc(var(--u)*1.2)] font-black wide">{t.shop.title}</h2>
			<p class="t-md mt-[calc(var(--u)*1.4)] max-w-[14ch] font-semibold text-mute">{t.shop.hint}</p>
		</div>
	</div>
	{#if top.length}
		<aside class="col-span-5 border-l border-line pl-[calc(var(--u)*3)]">
			<p class="t-eyebrow text-mute">{t.shop.top}</p>
			<ol class="mt-[calc(var(--u)*1.6)] space-y-[calc(var(--u)*1.3)]">
				{#each top as e (e.playerId)}
					<li class="flex items-center gap-[calc(var(--u)*1.3)]">
						<span class="t-sm num w-[2ch] text-right font-black text-mute">{e.rank}</span>
						<Avatar
							avatar={e.avatar}
							cosmetics={e.cosmetics}
							size={vp.px(4.2)}
							title={e.nick}
							blink={false}
						/>
						<span class="t-sm min-w-0 flex-1 truncate font-bold">{e.nick}</span>
						<span class="t-sm num font-black">{e.score.toLocaleString('cs-CZ')}</span>
					</li>
				{/each}
			</ol>
		</aside>
	{/if}
</div>
