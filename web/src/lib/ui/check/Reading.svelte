<!-- Loading state: the pasted text (or the screenshot) with a light scan sweeping over it. -->
<script lang="ts">
	import { check } from '$lib/i18n/cs/check';

	interface Props {
		text: string;
		imageUrl?: string | null;
	}
	let { text, imageUrl = null }: Props = $props();

	const preview = $derived(text.trim().slice(0, 420) + (text.trim().length > 420 ? '…' : ''));
</script>

<div class="max-w-[62ch]" role="status" aria-live="polite">
	<p class="flex items-center gap-2.5 text-[15px] font-semibold text-print-2">
		<span class="spinner" aria-hidden="true"></span>
		{preview ? check.loading.text : check.loading.image}
	</p>
	{#if preview}
		<div
			class="sweep mt-4 rounded-2xl rounded-tl-sm bg-paper-2 px-5 py-4 font-phone text-[17px] leading-[1.65] whitespace-pre-wrap text-print/60 shadow-[inset_0_0_0_1px_var(--color-rule)]"
		>
			{preview}
		</div>
	{:else if imageUrl}
		<div class="scan relative mt-4 inline-block overflow-hidden rounded-xl border border-rule">
			<img src={imageUrl} alt="" class="block max-h-72 w-auto opacity-70" />
		</div>
	{/if}
</div>

<style>
	.sweep {
		background-image: linear-gradient(
			100deg,
			transparent 0%,
			color-mix(in oklab, var(--color-signal) 16%, transparent) 8%,
			color-mix(in oklab, var(--color-signal) 16%, transparent) 26%,
			transparent 34%
		);
		background-size: 300% 100%;
		background-repeat: no-repeat;
		animation: sweep 1.8s var(--ease-out-quint) infinite;
	}
	.scan::after {
		content: '';
		position: absolute;
		inset-inline: 0;
		top: 0;
		height: 18%;
		background: linear-gradient(transparent, color-mix(in oklab, var(--color-signal) 30%, transparent));
		animation: scan 1.6s ease-in-out infinite alternate;
	}
	.spinner {
		width: 1.1rem;
		height: 1.1rem;
		border-radius: 999px;
		border: 2px solid var(--color-paper-3);
		border-top-color: var(--color-signal);
		animation: spin 0.8s linear infinite;
	}
	@keyframes sweep {
		from {
			background-position: 140% 0;
		}
		to {
			background-position: -40% 0;
		}
	}
	@keyframes scan {
		from {
			transform: translateY(0);
		}
		to {
			transform: translateY(460%);
		}
	}
	@keyframes spin {
		to {
			transform: rotate(360deg);
		}
	}
</style>
