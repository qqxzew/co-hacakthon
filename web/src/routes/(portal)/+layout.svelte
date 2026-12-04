<script lang="ts">
	import SiteFooter from '$lib/ui/portal/SiteFooter.svelte';
	import SiteHeader from '$lib/ui/portal/SiteHeader.svelte';

	let { children } = $props();
</script>

<div class="paper grain flex min-h-screen flex-col">
	<SiteHeader />
	<main id="obsah" class="flex-1">
		{@render children()}
	</main>
	<SiteFooter />
</div>
