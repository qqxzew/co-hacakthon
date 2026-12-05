<!-- Answer options on the projector. With `counts`, it turns into the class result (bars). -->
<script lang="ts">
	import type { Id, Option } from '$lib/api/types';
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';

	interface Props {
		options: Option[];
		counts?: Record<Id, number> | null;
		correctId?: Id | null;
		mono?: boolean;
		compact?: boolean;
	}
	let { options, counts = null, correctId = null, mono = false, compact = false }: Props = $props();

	const max = $derived(counts ? Math.max(1, ...Object.values(counts)) : 1);
	const letters = 'ABCDEF';
</script>

<ol class={compact ? 'space-y-[calc(var(--u)*0.8)]' : 'space-y-[calc(var(--u)*1.2)]'}>
	{#each options as o, i (o.optionId)}
		{@const n = counts?.[o.optionId] ?? 0}
		{@const right = correctId === o.optionId}
		{@const result = counts !== null || correctId !== null}
		<li
			class="relative flex items-center gap-[calc(var(--u)*1.4)] overflow-hidden rounded-[calc(var(--u)*1.1)] border-2 px-[calc(var(--u)*1.4)] animate-rise {compact
				? 'py-[calc(var(--u)*0.55)]'
				: 'py-[calc(var(--u)*1.1)]'}"
			class:border-lure={right}
			class:border-line={!right}
			class:opacity-60={result && !right}
			style="animation-delay:{i * 90}ms"
		>
			{#if counts}
				<span
					class="absolute inset-y-0 left-0 host-grow {right ? 'bg-lure/22' : 'bg-ink-4/70'}"
					style="width:{(n / max) * 100}%; animation-delay:{250 + i * 120}ms"
					aria-hidden="true"
				></span>
			{/if}
			<span
				class="relative grid shrink-0 place-items-center rounded-[calc(var(--u)*0.7)] font-black wide {compact
					? 't-sm size-[calc(var(--u)*2.8)]'
					: 't-md size-[calc(var(--u)*4)]'} {right ? 'bg-lure text-ink' : 'bg-ink-3 text-bone'}"
			>
				{#if right}<Icon name="check" size="60%" stroke={3} label={t.quiz.correct} />{:else}{letters[i]}{/if}
			</span>
			<span
				class="relative min-w-0 flex-1 font-bold {compact ? 't-sm' : 't-md'}"
				class:font-mono={mono}
				class:break-all={mono}
			>
				{o.text}
			</span>
			{#if counts}
				<span class="relative t-md num font-black wide {right ? 'text-lure' : 'text-mute'}">{n}</span>
			{/if}
		</li>
	{/each}
</ol>
