<!--
  The checked message as a chat bubble. Each finding's quote is underlined in blue with its number.
  Links stay plain text: a scam link is never an <a>.
-->
<script lang="ts">
	import type { CheckFinding } from '$lib/api/types';
	import { check } from '$lib/i18n/cs/check';
	import { highlight } from './check';

	interface Props {
		text: string;
		findings: readonly CheckFinding[];
	}
	let { text, findings }: Props = $props();

	const segments = $derived(highlight(text, findings));
</script>

<div
	class="relative max-w-[62ch] rounded-2xl rounded-tl-sm bg-paper-2 px-5 py-4 font-phone text-[17px] leading-[1.65] break-words whitespace-pre-wrap text-print shadow-[inset_0_0_0_1px_var(--color-rule)] md:text-lg"
>
	{#each segments as s, i (i)}
		{#if s.n}
			<mark class="found">{s.text}</mark><sup class="ml-0.5 font-sans text-[0.68em] font-bold text-signal">
				<span class="sr-only">{check.result.markLabel(s.n)}</span><span aria-hidden="true">{s.n}</span>
			</sup>
		{:else}
			{s.text}
		{/if}
	{/each}
</div>

<style>
	.found {
		background: none;
		color: inherit;
		text-decoration: underline;
		text-decoration-color: var(--color-signal);
		text-decoration-thickness: 2px;
		text-underline-offset: 0.22em;
	}
</style>
