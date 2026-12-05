<script lang="ts">
	import { onMount } from 'svelte';
	import { fade, scale } from 'svelte/transition';
	import Icon from '$lib/ui/Icon.svelte';
	import { host as t } from '$lib/i18n/cs/host';

	let { onClose }: { onClose: () => void } = $props();
	let closeBtn: HTMLButtonElement | undefined = $state();
	onMount(() => closeBtn?.focus());
</script>

<div
	class="fixed inset-0 z-[70] grid place-items-center bg-ink/75 p-6"
	transition:fade={{ duration: 150 }}
	role="presentation"
	onclick={(e) => e.target === e.currentTarget && onClose()}
>
	<div
		class="w-full max-w-md rounded-[1.6rem] border border-line bg-ink-2 p-7 text-bone"
		role="dialog"
		aria-modal="true"
		aria-labelledby="sc-title"
		transition:scale={{ start: 0.96, duration: 180 }}
	>
		<div class="flex items-center justify-between gap-4">
			<h2 id="sc-title" class="text-2xl font-black wide">{t.shortcuts.title}</h2>
			<button
				type="button"
				bind:this={closeBtn}
				class="grid size-11 place-items-center rounded-xl text-mute hover:bg-ink-3 hover:text-bone"
				aria-label={t.shortcuts.close}
				onclick={onClose}
			>
				<Icon name="close" size={20} />
			</button>
		</div>
		<dl class="mt-5 divide-y divide-line">
			{#each t.shortcuts.items as item (item.label)}
				<div class="flex items-center justify-between gap-4 py-2.5">
					<dt class="text-bone/90">{item.label}</dt>
					<dd class="flex gap-1.5">
						{#each item.keys as k (k)}
							<kbd
								class="min-w-9 rounded-lg border border-line bg-ink-3 px-2.5 py-1 text-center font-mono text-sm font-bold shadow-[0_3px_0_0_var(--color-ink)]"
							>
								{k}
							</kbd>
						{/each}
					</dd>
				</div>
			{/each}
		</dl>
	</div>
</div>
