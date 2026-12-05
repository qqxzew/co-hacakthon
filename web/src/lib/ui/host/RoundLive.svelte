<!-- A common round while it runs: the same scenario everyone has on their phone, plus what to do. -->
<script lang="ts">
	import type { RoundStartedHost } from '$lib/api/types';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import OptionList from './OptionList.svelte';
	import { overflowFade } from './overflowFade';
	import TeamBars from './TeamBars.svelte';
	import { vp } from './viewport.svelte';

	let { round }: { round: RoundStartedHost } = $props();

	const content = $derived(round.content!);
	const unlock = $derived(Date.parse(round.unlockAt));
</script>

<div class="min-h-0 flex-1 px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.2)] pb-[calc(var(--u)*3)]">
	{#if content.kind === 'domain'}
		<div class="mx-auto flex h-full max-w-[calc(var(--u)*80)] flex-col justify-center">
			<p class="t-lg font-extrabold semiwide">{content.prompt}</p>
			<p class="t-sm mt-[calc(var(--u)*0.6)] text-mute">{t.quiz.ask.domain}</p>
			<div class="mt-[calc(var(--u)*2.4)]"><OptionList options={content.options} mono /></div>
		</div>
	{:else if content.kind === 'blitz'}
		<div class="flex h-full flex-col">
			<p class="t-lg font-extrabold semiwide">{t.quiz.ask.blitz}</p>
			<div
				class="scn mt-[calc(var(--u)*2)] grid min-h-0 flex-1 grid-cols-3 items-start gap-[calc(var(--u)*2.2)]"
			>
				{#each content.cards as card, i (card.cardId)}
					<div class="animate-rise" style="animation-delay:{i * 120}ms">
						<p class="t-md num mb-[calc(var(--u)*0.8)] font-black wide text-mute">{i + 1}</p>
						<ScenarioView scenario={card.scenario} size="compact" />
					</div>
				{/each}
			</div>
		</div>
	{:else}
		<div class="grid h-full grid-cols-12 gap-[calc(var(--u)*3.4)]">
			<div
				class="scn col-span-5 min-h-0 overflow-hidden"
				class:scn-sm={content.kind !== 'tapFlag'}
				use:overflowFade={{ stick: content.kind === 'liveChat' || content.kind === 'var' ? 'bottom' : 'top' }}
			>
				<ScenarioView
					scenario={content.scenario}
					size="projector"
					revealFrom={content.kind === 'liveChat' || content.kind === 'var' ? unlock : null}
				/>
			</div>
			<div class="col-span-7 flex min-h-0 flex-col justify-center">
				<p class="{content.kind === 'tapFlag' || content.kind === 'var' ? 't-xl' : 't-lg'} font-black wide">
					{t.quiz.ask[content.kind]}
				</p>
				{#if content.kind === 'liveChat'}
					<div class="mt-[calc(var(--u)*2.4)]"><OptionList options={content.replies} /></div>
				{:else if content.kind === 'bet' || content.kind === 'team'}
					<div class="mt-[calc(var(--u)*2.4)]"><OptionList options={content.options} /></div>
					{#if content.kind === 'team' && round.teams}
						<div class="mt-[calc(var(--u)*2.4)]"><TeamBars values={round.teams} mode="members" /></div>
					{/if}
				{:else if content.kind === 'var'}
					<div class="mt-[calc(var(--u)*3)] text-alarm" aria-hidden="true">
						<Icon name="stop" size={vp.px(12)} stroke={1.6} />
					</div>
				{:else}
					<!-- tap motif: a fingertip ripple -->
					<div
						class="tap relative mt-[calc(var(--u)*4)] ml-[calc(var(--u)*4)] size-[calc(var(--u)*4)]"
						aria-hidden="true"
					>
						<span class="ring"></span><span class="ring [animation-delay:0.9s]"></span>
						<span class="absolute inset-0 rounded-full bg-lure"></span>
					</div>
				{/if}
			</div>
		</div>
	{/if}
</div>

<style>
	.tap .ring {
		position: absolute;
		inset: 0;
		border-radius: 999px;
		border: calc(var(--u) * 0.35) solid var(--color-lure);
		animation: tap-ring 1.8s ease-out infinite;
	}
	@keyframes tap-ring {
		from {
			transform: scale(1);
			opacity: 0.9;
		}
		to {
			transform: scale(3.4);
			opacity: 0;
		}
	}
</style>
