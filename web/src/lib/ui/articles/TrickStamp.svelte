<!-- The trick an article is about, as a small tinted badge: "Spěch" or "Trik: Spěch". -->
<script lang="ts">
	import type { Trigger } from '$lib/api/types';
	import { common } from '$lib/i18n/cs';
	import { articles } from '$lib/i18n/cs/articles';

	interface Props {
		trick: Trigger;
		/** Prefix with "Trik:" (use once per page, e.g. in the article header). */
		label?: boolean;
		class?: string;
	}
	let { trick, label = false, class: klass = '' }: Props = $props();
</script>

<span
	class="inline-flex items-center rounded border border-signal/20 bg-mark px-2 py-0.5 text-[13px] font-semibold text-signal-deep {klass}"
>
	{#if label}{articles.index.trick}:{' '}{/if}{common.triggers[trick]}
</span>
