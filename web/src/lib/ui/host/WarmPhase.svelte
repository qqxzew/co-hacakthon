<!--
  Warm-down: Zastav – Zavěs – Zkontroluj lands in three beats, then the help numbers and a QR to /pomoc.
  Facts only from the allowed list (common.help, common.rule3z).
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { common } from '$lib/i18n/cs/common';
	import { host as t } from '$lib/i18n/cs/host';
	import PoliceMark from './PoliceMark.svelte';
	import QrCode from './QrCode.svelte';

	let { origin }: { origin: string } = $props();

	let beat = $state(0);
	onMount(() => {
		const timers = [500, 1700, 2900, 4300].map((ms, i) => setTimeout(() => (beat = i + 1), ms));
		return () => timers.forEach(clearTimeout);
	});

	const tones = ['text-alarm', 'text-blaze', 'text-lure'];
	const numbers = [common.help.police, common.help.emergency, common.help.linka, common.help.bilyKruh];
	const helpUrl = $derived(`${origin}/pomoc`);
</script>

<section
	class="relative grid h-full grid-cols-12 gap-x-[calc(var(--u)*2)] px-[calc(var(--u)*5)] py-[calc(var(--u)*4)]"
>
	<div class="col-span-7 flex flex-col justify-center">
		<p class="t-md max-w-[24ch] font-semibold text-mute">{t.warm.title}</p>
		<ol class="mt-[calc(var(--u)*2.4)] space-y-[calc(var(--u)*0.6)]">
			{#each common.rule3z as word, i (word)}
				<li
					class="flex items-baseline gap-[calc(var(--u)*2)]"
					style="visibility:{beat > i ? 'visible' : 'hidden'}"
				>
					<span class="t-md num w-[1.4em] font-black text-mute/70">{i + 1}</span>
					<span
						class="text-[calc(var(--u)*6.2)] leading-[0.95] font-black whitespace-nowrap wide {tones[
							i
						]} {beat > i ? 'host-slam' : ''}"
					>
						{word}.
					</span>
				</li>
			{/each}
		</ol>
		<p
			class="t-sm mt-[calc(var(--u)*3)] max-w-[40ch] text-bone/85 transition-opacity duration-700"
			class:opacity-0={beat < 4}
		>
			{t.warm.after}
		</p>
	</div>

	<aside
		class="col-span-5 flex flex-col justify-center border-l border-line pl-[calc(var(--u)*3)] transition-[opacity,transform] duration-700"
		class:opacity-0={beat < 4}
		class:translate-x-8={beat < 4}
		aria-hidden={beat < 4}
	>
		<p class="t-eyebrow text-lure">{t.warm.numbersTitle}</p>
		<dl class="mt-[calc(var(--u)*1)] grid grid-cols-[auto_1fr] items-center gap-x-[calc(var(--u)*1.8)]">
			{#each numbers as n, i (n.number)}
				<dt
					class="t-lg num py-[calc(var(--u)*0.9)] font-black whitespace-nowrap semiwide {i > 0
						? 'border-t border-line'
						: ''}"
				>
					{n.number}
				</dt>
				<dd
					class="t-sm py-[calc(var(--u)*0.9)] leading-tight font-bold {i > 0 ? 'border-t border-line' : ''}"
				>
					{n.label}{#if 'note' in n}<span class="t-xs mt-[calc(var(--u)*0.2)] block font-normal text-mute">
							{n.note}
						</span>{/if}
				</dd>
			{/each}
		</dl>
		<div class="mt-[calc(var(--u)*2)] flex items-center gap-[calc(var(--u)*1.6)]">
			<div class="rounded-[calc(var(--u)*0.9)] bg-bone p-[calc(var(--u)*0.7)]">
				<QrCode text={helpUrl} label="{t.warm.helpQr}: {helpUrl}" class="size-[calc(var(--u)*8.5)]" />
			</div>
			<p class="t-sm font-bold">
				{t.warm.helpQr}<span class="t-xs block font-semibold text-mute">
					{helpUrl.replace(/^https?:\/\//, '')}
				</span>
			</p>
		</div>
	</aside>

	<div class="absolute bottom-[calc(var(--u)*2.4)] left-[calc(var(--u)*5)]">
		<PoliceMark size="sm" />
	</div>
</section>
