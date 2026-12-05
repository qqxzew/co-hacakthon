<!--
  A real source, visibly: "Zdroj: Policie ČR ↗". Opens in a new tab and says so to screen readers.
  Only for official/media sources; scam links inside scenarios are never links.
-->
<script lang="ts">
	import { articles } from '$lib/i18n/cs/articles';
	import Icon from '$lib/ui/Icon.svelte';
	import { sourceName } from './util';

	interface Props {
		url: string;
		/** Publisher name; derived from the host when omitted. */
		name?: string | null;
		/** Text before the name, e.g. "Zdroj:". */
		prefix?: string;
		class?: string;
	}
	let { url, name = null, prefix = '', class: klass = '' }: Props = $props();
	const label = $derived(name || sourceName(url));
</script>

<a
	href={url}
	target="_blank"
	rel="noopener noreferrer"
	class="group inline-flex min-h-11 items-center gap-1.5 text-[14px] {klass}"
>
	{#if prefix}<span class="text-print-3">{prefix}</span>{/if}
	<span
		class="font-semibold text-signal underline decoration-1 underline-offset-[0.18em] group-hover:text-signal-deep group-hover:decoration-2"
	>
		{label}
	</span>
	<Icon name="external" size={14} class="text-signal" />
	<span class="sr-only">{articles.newTab}</span>
</a>
