<!-- A common round while it runs: the same scenario everyone has on their phone, plus what to do. -->
<script lang="ts">
	import type { RoundStartedHost } from '$lib/api/types';
	import Icon from '$lib/ui/Icon.svelte';
	import ScenarioView from '$lib/ui/ScenarioView.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import OptionList from './OptionList.svelte';
	import { overflowFade, SCENARIO_BODY } from './overflowFade';
	import TeamBars from './TeamBars.svelte';
	import { vp } from './viewport.svelte';

	let { round }: { round: RoundStartedHost } = $props();

	const content = $derived(round.content!);
	const unlock = $derived(Date.parse(round.unlockAt));
	// Chats that type themselves in stick to the newest message; VAR gets the wide column (long chat).
	const live = $derived(content.kind === 'liveChat' || content.kind === 'var');
	const wide = $derived(content.kind === 'var');
	// tapFlag needs the whole message visible (the signal can be in the last line).
	const split = $derived(
		content.kind === 'tapFlag'
			? ['col-span-6', 'col-span-6']
			: wide
				? ['col-span-7', 'col-span-5']
				: ['col-span-5', 'col-span-7']
	);
</script>

<div class="min-h-0 flex-1 px-[calc(var(--u)*4)] pt-[calc(var(--u)*2.2)] pb-[max(calc(var(--u)*3),5.5rem)]">
	{#if content.kind === 'domain'}
		<div class="mx-auto flex h-full max-w-[calc(var(--u)*80)] flex-col justify-center">
			<p class="t-lg font-extrabold semiwide">{content.prompt}</p>
			<p class="t-sm mt-[calc(var(--u)*0.6)] text-mute">{t.quiz.ask.domain}</p>
			<div class="mt-[calc(var(--u)*2.4)]"><OptionList options={content.options} mono /></div>
		</div>
	{:else if content.kind === 'blitz'}
		<div class="flex h-full flex-col">
			<p class="t-lg font-extrabold semiwide">{t.quiz.ask.blitz}</p>
			<div class="mt-[calc(var(--u)*1.6)] grid min-h-0 flex-1 grid-cols-3 gap-[calc(var(--u)*2.2)]">
				{#each content.cards as card, i (card.cardId)}
					<div
						class="grid min-h-0 grid-rows-[auto_minmax(0,1fr)] animate-rise"
						style="animation-delay:{i * 120}ms"
					>
						<p class="t-md num mb-[calc(var(--u)*0.6)] font-black wide text-mute">{i + 1}</p>
						<div class="scn scn-fit" use:overflowFade={{ target: SCENARIO_BODY }}>
							<ScenarioView scenario={card.scenario} size="compact" />
						</div>
					</div>
				{/each}
			</div>
		</div>
	{:else}
		<div class="grid h-full grid-cols-12 gap-[calc(var(--u)*3.4)]">
			<div
				class="scn scn-fit {split[0]}"
				use:overflowFade={{ stick: live ? 'bottom' : 'top', target: SCENARIO_BODY }}
			>
				<ScenarioView scenario={content.scenario} size="projector" revealFrom={live ? unlock : null} />
			</div>
			<div class="{split[1]} flex min-h-0 flex-col justify-center">
				<p class="t-lg font-black wide">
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
						<Icon name="stop" size={vp.px(10)} stroke={1.6} />
					</div>
				{/if}
			</div>
		</div>
	{/if}
</div>
