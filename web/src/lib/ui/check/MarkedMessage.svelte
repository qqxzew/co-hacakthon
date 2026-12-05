<!--
  The checked message as a chat bubble, with each finding's quote marked by hand (highlighter + number).
  Links stay plain text: a scam link is never an <a>.
-->
<script lang="ts">
	import type { CheckFinding } from '$lib/api/types';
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
			<mark class="mark text-inherit">{s.text}</mark><sup
				class="ml-0.5 font-sans text-[0.68em] font-extrabold text-signal"
				aria-label="trik {s.n}"
			>
				{s.n}
			</sup>
		{:else}
			{s.text}
		{/if}
	{/each}
</div>
