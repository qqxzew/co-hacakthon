<!--
  Small confirm card above the teacher dock. Kept in the corner on purpose: the class sees the
  projector, the decision is the teacher's. Enter confirms, Esc cancels.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { fly } from 'svelte/transition';

	interface Props {
		title: string;
		body?: string;
		confirmLabel: string;
		cancelLabel: string;
		tone?: 'alarm' | 'lure';
		onConfirm: () => void;
		onCancel: () => void;
	}
	let { title, body, confirmLabel, cancelLabel, tone = 'alarm', onConfirm, onCancel }: Props = $props();

	let confirmBtn: HTMLButtonElement | undefined = $state();
	onMount(() => confirmBtn?.focus());
</script>

<div
	class="fixed right-4 bottom-24 z-[60] w-[min(26rem,calc(100vw-2rem))] rounded-2xl border border-line bg-ink-2 p-5 text-bone shadow-[0_18px_60px_-10px_rgb(0_0_0/0.7)]"
	role="alertdialog"
	aria-modal="true"
	aria-labelledby="confirm-title"
	transition:fly={{ y: 16, duration: 180 }}
>
	<p id="confirm-title" class="text-lg leading-snug font-extrabold semiwide">{title}</p>
	{#if body}<p class="mt-1.5 text-sm text-mute">{body}</p>{/if}
	<div class="mt-4 flex justify-end gap-2">
		<button type="button" class="btn btn-ghost btn-sm" onclick={onCancel}>{cancelLabel}</button>
		<button
			type="button"
			bind:this={confirmBtn}
			class="btn btn-sm {tone === 'alarm' ? 'btn-alarm' : ''}"
			onclick={onConfirm}
		>
			{confirmLabel}
		</button>
	</div>
</div>
