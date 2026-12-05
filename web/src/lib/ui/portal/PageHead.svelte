<!--
  The head of a paper page: white, h1, an optional lead and extra content (a table of contents,
  the help-line cards on /pomoc), then a 1px rule. Every portal page starts with it.
-->
<script lang="ts">
	import type { Snippet } from 'svelte';
	import { h1 } from './classes';
	import { nbsp } from './nbsp';

	interface Props {
		title: string;
		lead?: string;
		id?: string;
		class?: string;
		/** Centre the title and lead (one-column pages). */
		center?: boolean;
		children?: Snippet;
	}
	let { title, lead, id, class: klass = '', center = false, children }: Props = $props();
</script>

<div class="border-b border-rule {klass}">
	<div class="mx-auto max-w-7xl px-5 py-8 md:px-8 md:py-10 {center ? 'text-center' : ''}">
		<h1 {id} class={h1}>{nbsp(title)}</h1>
		{#if lead}
			<p class="mt-3 max-w-[60ch] {center ? 'mx-auto' : ''} text-[17px] leading-relaxed text-print-2">{nbsp(lead)}</p>
		{/if}
		{@render children?.()}
	</div>
</div>
