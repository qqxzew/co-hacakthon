<!-- Messages for one field path, linked from the input via aria-describedby="{fieldId(path)}-err". -->
<script lang="ts">
	import { fieldId } from '$lib/admin/form';
	import type { FieldErrors } from '$lib/admin/rules';

	let { errors, path }: { errors: FieldErrors | null | undefined; path: string } = $props();
	const list = $derived(errors?.[path] ?? []);
</script>

{#if list.length}
	<p class="aerr" id="{fieldId(path)}-err">{list.join(' ')}</p>
{/if}
