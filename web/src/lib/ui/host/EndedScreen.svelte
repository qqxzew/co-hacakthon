<!-- The lesson is over: thanks to the class, and the teacher's way to the report. -->
<script lang="ts">
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';
	import { host as t } from '$lib/i18n/cs/host';
	import PoliceMark from './PoliceMark.svelte';

	let { code }: { code: string } = $props();
</script>

<section class="relative grid h-full grid-cols-12 items-center px-[calc(var(--u)*5)]">
	<div class="col-span-8 col-start-2 animate-rise">
		<Logo class="t-md" />
		<h1 class="t-huge mt-[calc(var(--u)*3)] font-black wide">{t.ended.title}</h1>
		<p class="t-md mt-[calc(var(--u)*2)] max-w-[34ch] text-mute">{t.ended.body}</p>
		<div class="mt-[calc(var(--u)*3.5)] flex flex-wrap gap-4">
			<a class="btn btn-lg" href="/host/{code}/report"><Icon name="printer" />{t.ended.report}</a>
			<a class="btn btn-lg btn-ghost" href="/start">{t.ended.newLesson}</a>
		</div>
	</div>
	<div class="absolute bottom-[calc(var(--u)*3)] left-[calc(var(--u)*5)]">
		<PoliceMark size="sm" />
	</div>
</section>
