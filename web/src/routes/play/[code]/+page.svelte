<script lang="ts">
	import { common } from '$lib/i18n/cs/common';
	import PlayerApp from '$lib/ui/play/PlayerApp.svelte';

	let { data } = $props();
</script>

<svelte:head><title>{common.brand}</title></svelte:head>

{#key data.code}
	<PlayerApp code={data.code} />
{/key}
