<!-- After a common round: where the class tapped / stopped / answered, then the breakdown. -->
<script lang="ts">
	import type { RoundEndedHost, RoundStartedHost } from '$lib/api/types';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import Breakdown from './Breakdown.svelte';
	import OptionList from './OptionList.svelte';
	import { overflowFade } from './overflowFade';
	import TeamBars from './TeamBars.svelte';

	let { round, ended }: { round: RoundStartedHost; ended: RoundEndedHost } = $props();
	const content = $derived(round.content!);
	const taps = $derived(ended.heatmap ? Object.values(ended.heatmap).reduce((a, b) => a + b, 0) : 0);
</script>

<div class="min-h-0 flex-1 px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.2)] pb-[calc(var(--u)*3)]">
	{#if content.kind === 'blitz'}
		<div class="flex h-full flex-col">
			<div class="scn grid grid-cols-3 items-start gap-[calc(var(--u)*2.2)]">
				{#each content.cards as card, i (card.cardId)}
					{@const fake = ended.fakeCardIds?.includes(card.cardId) ?? false}
					<div class="relative">
						<p class="t-md num mb-[calc(var(--u)*0.8)] font-black wide text-mute">{i + 1}</p>
						<ScenarioView
							scenario={card.scenario}
							size="compact"
							mode="reveal"
							flagZoneIds={ended.flagZoneIds}
						/>
						<span
							class="stamp t-md absolute top-[calc(var(--u)*-0.2)] right-[calc(var(--u)*0.4)] font-black wide host-slam {fake
								? 'border-alarm text-alarm'
								: 'border-ok text-ok'}"
							style="animation-delay:{300 + i * 250}ms"
						>
							{fake ? t.quiz.fake : t.quiz.real}
						</span>
					</div>
				{/each}
			</div>
			{#if ended.breakdown}
				<div class="mt-auto pt-[calc(var(--u)*2)]"><Breakdown breakdown={ended.breakdown} compact /></div>
			{/if}
		</div>
	{:else}
		<div class="grid h-full grid-cols-12 gap-[calc(var(--u)*3.4)]">
			<div
				class="scn col-span-5 min-h-0 overflow-hidden"
				class:scn-sm={content.kind !== 'tapFlag'}
				use:overflowFade
			>
				{#if content.kind === 'domain'}
					<p class="t-lg font-extrabold semiwide">{content.prompt}</p>
					<div class="mt-[calc(var(--u)*2)]">
						<OptionList
							options={content.options}
							counts={ended.optionCounts}
							correctId={ended.correctOptionId}
							mono
						/>
					</div>
				{:else}
					<ScenarioView
						scenario={content.scenario}
						size="projector"
						mode="reveal"
						flagZoneIds={ended.flagZoneIds}
						heatmap={ended.heatmap}
						stopCounts={ended.stopCounts}
						correctItemId={ended.correctItemId}
					/>
				{/if}
			</div>
			<div
				class="col-span-7 flex min-h-0 flex-col justify-center {content.kind === 'team'
					? 'gap-[calc(var(--u)*1.4)]'
					: 'gap-[calc(var(--u)*2.6)]'}"
			>
				{#if content.kind === 'tapFlag' && ended.heatmap}
					<p class="t-sm font-semibold text-mute">
						<span class="t-lg num font-black wide text-bone">{taps}</span>
						{t.quiz.taps}
					</p>
				{/if}
				{#if content.kind === 'team' && ended.teamScores}
					<TeamBars values={ended.teamScores} mode="row" />
				{/if}
				{#if content.kind === 'liveChat'}
					<OptionList
						options={content.replies}
						counts={ended.optionCounts}
						correctId={ended.correctOptionId}
						compact
					/>
				{:else if content.kind === 'bet' || content.kind === 'team'}
					<OptionList
						options={content.options}
						counts={ended.optionCounts}
						correctId={ended.correctOptionId}
						compact
					/>
				{/if}
				{#if ended.breakdown}
					<Breakdown
						breakdown={ended.breakdown}
						compact={content.kind === 'team' || content.kind === 'liveChat' || content.kind === 'bet'}
					/>
				{/if}
			</div>
		</div>
	{/if}
</div>

<style>
	.stamp {
		padding: 0.15em 0.55em;
		border-width: 0.12em;
		border-radius: 0.25em;
		rotate: -8deg;
		background: color-mix(in oklab, var(--color-ink) 82%, transparent);
		letter-spacing: 0.04em;
		text-transform: uppercase;
	}
</style>
