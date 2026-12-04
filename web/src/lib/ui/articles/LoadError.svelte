<!-- "The API is down" block for portal content pages. Retry is a full reload of the same URL. -->
<script lang="ts">
	import { page } from '$app/state';
	import Icon from '$lib/ui/Icon.svelte';

	interface Props {
		title: string;
		text: string;
		retry: string;
		class?: string;
	}
	let { title, text, retry, class: klass = '' }: Props = $props();
</script>

<div class="card border-l-4 border-l-warn p-6 {klass}" role="status">
	<p class="text-lg font-semibold">{title}</p>
	<p class="mt-1.5 max-w-[60ch] text-[16px] leading-relaxed text-print-2">{text}</p>
	<a
		href={page.url.pathname + page.url.search}
		data-sveltekit-reload
		class="pbtn pbtn-outline mt-5 text-[15px]"
	>
		<Icon name="refresh" size={18} />{retry}
	</a>
</div>
