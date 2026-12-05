<!-- After a common round: where the class tapped / stopped / answered, then the breakdown. -->
<script lang="ts">
	import type { RoundEndedHost, RoundStartedHost } from '$lib/api/types';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import Breakdown from './Breakdown.svelte';
	import OptionList from './OptionList.svelte';
	import { overflowFade, SCENARIO_BODY } from './overflowFade';
	import TeamBars from './TeamBars.svelte';

	let { round, ended }: { round: RoundStartedHost; ended: RoundEndedHost } = $props();
	const content = $derived(round.content!);
	const taps = $derived(ended.heatmap ? Object.values(ended.heatmap).reduce((a, b) => a + b, 0) : 0);
	const wide = $derived(content.kind === 'var');
	const compact = $derived(
		content.kind === 'team' || content.kind === 'liveChat' || content.kind === 'bet' || content.kind === 'var'
	);
</script>

<div class="min-h-0 flex-1 px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.2)] pb-[max(calc(var(--u)*3),5.5rem)]">
	{#if content.kind === 'blitz'}
		<div class="flex h-full flex-col">
			<div class="grid min-h-0 flex-1 grid-cols-3 gap-[calc(var(--u)*2.2)]">
				{#each content.cards as card, i (card.cardId)}
					{@const fake = ended.fakeCardIds?.includes(card.cardId) ?? false}
					<div class="grid min-h-0 grid-rows-[auto_minmax(0,1fr)]">
						<div class="mb-[calc(var(--u)*0.6)] flex items-center gap-[calc(var(--u)*1.4)]">
							<p class="t-md num font-black wide text-mute">{i + 1}</p>
							<span
								class="stamp t-sm font-black wide host-slam {fake
									? 'border-alarm text-alarm'
									: 'border-ok text-ok'}"
								style="animation-delay:{300 + i * 250}ms"
							>
								{fake ? t.quiz.fake : t.quiz.real}
							</span>
						</div>
						<div class="scn scn-fit" use:overflowFade={{ target: SCENARIO_BODY }}>
							<ScenarioView
								scenario={card.scenario}
								size="compact"
								mode="reveal"
								flagZoneIds={ended.flagZoneIds}
							/>
						</div>
					</div>
				{/each}
			</div>
			{#if ended.breakdown}
				<div class="shrink-0 pt-[calc(var(--u)*2.2)]"><Breakdown breakdown={ended.breakdown} row /></div>
			{/if}
		</div>
	{:else}
		<div class="grid h-full grid-cols-12 gap-[calc(var(--u)*3.4)]">
			<div
				class="scn scn-fit {wide ? 'col-span-7' : 'col-span-5'}"
				use:overflowFade={{ target: SCENARIO_BODY }}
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
				class="{wide ? 'col-span-5' : 'col-span-7'} flex min-h-0 flex-col justify-center {content.kind ===
				'team'
					? 'gap-[calc(var(--u)*1)]'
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
					<Breakdown breakdown={ended.breakdown} {compact} />
				{/if}
			</div>
		</div>
	{/if}
</div>

<style>
	/* "Falešná" / "Pravá" verdict: a solid chip beside the card number, never over the message. */
	.stamp {
		padding: 0.12em 0.55em;
		border-width: 0.1em;
		border-radius: 0.3em;
		rotate: -3deg;
		background: var(--color-ink);
		letter-spacing: 0.06em;
		text-transform: uppercase;
	}
</style>
