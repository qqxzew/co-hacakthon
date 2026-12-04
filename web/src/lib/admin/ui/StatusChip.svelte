<script lang="ts">
	import { admin as t } from '$lib/i18n/cs/admin';

	let { approved, class: klass = '' }: { approved: boolean; class?: string } = $props();
</script>

<span
	class="inline-flex items-center gap-1.5 rounded px-2 py-0.5 text-[12.5px] font-semibold whitespace-nowrap {approved
		? 'chip-ok'
		: 'chip-draft'} {klass}"
>
	<span class="size-1.5 rounded-full bg-current" aria-hidden="true"></span>
	{approved ? t.states.approved : t.states.draft}
</span>
