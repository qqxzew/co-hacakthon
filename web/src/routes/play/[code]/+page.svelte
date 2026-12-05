<script lang="ts">
	import PlayerApp from '$lib/ui/play/PlayerApp.svelte';

	let { data } = $props();
</script>

<svelte:head><title>Hodina s háčkem</title></svelte:head>

{#key data.code}
	<PlayerApp code={data.code} />
{/key}
