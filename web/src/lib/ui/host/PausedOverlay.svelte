<script lang="ts">
	import { fade } from 'svelte/transition';
	import { host as t } from '$lib/i18n/cs/host';
</script>

<div
	class="absolute inset-0 z-30 grid place-items-center bg-ink/85 backdrop-blur-[2px]"
	transition:fade={{ duration: 220 }}
	role="status"
	aria-live="assertive"
>
	<div class="flex items-center gap-[calc(var(--u)*4)]">
		<div class="flex gap-[calc(var(--u)*1.6)]" aria-hidden="true">
			<span class="bar h-[calc(var(--u)*16)] w-[calc(var(--u)*4)] rounded-[calc(var(--u)*1)] bg-blaze"></span>
			<span
				class="bar h-[calc(var(--u)*16)] w-[calc(var(--u)*4)] rounded-[calc(var(--u)*1)] bg-blaze [animation-delay:0.25s]"
			></span>
		</div>
		<div>
			<p class="t-mega font-black wide">{t.paused.title}</p>
			<p class="t-md mt-[calc(var(--u)*1.4)] text-mute">{t.paused.hint}</p>
		</div>
	</div>
</div>

<style>
	.bar {
		animation: breathe 2.4s ease-in-out infinite;
		box-shadow: 0 calc(var(--u) * 0.5) 0 0 var(--color-blaze-deep);
	}
	@keyframes breathe {
		0%,
		100% {
			transform: scaleY(1);
		}
		50% {
			transform: scaleY(0.86);
		}
	}
</style>
