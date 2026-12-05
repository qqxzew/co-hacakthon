<!-- Link-based filters (work without JS): state chips plus optional world chips. -->
<script lang="ts">
	import { page } from '$app/state';
	import type { World } from '$lib/api/types';
	import { WORLDS } from '$lib/admin/rules';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { common } from '$lib/i18n/cs/common';

	let { worlds = false }: { worlds?: boolean } = $props();

	const approved = $derived(page.url.searchParams.get('approved'));
	const world = $derived(page.url.searchParams.get('world') as World | null);

	function href(key: string, value: string | null) {
		const keep: Record<string, string> = {};
		for (const k of ['approved', 'world']) {
			const v = page.url.searchParams.get(k);
			if (v !== null) keep[k] = v;
		}
		if (value === null) delete keep[key];
		else keep[key] = value;
		const s = new URLSearchParams(keep).toString();
		return `${page.url.pathname}${s ? `?${s}` : ''}`;
	}
	const states: [string | null, string][] = [
		[null, t.states.all],
		['false', t.states.drafts],
		['true', t.states.approvedPl]
	];
</script>

<div class="flex flex-wrap items-center gap-x-6 gap-y-2">
	<div class="flex items-center gap-2" role="group" aria-label={t.list.filterState}>
		<span class="text-[13px] font-semibold text-print-3">{t.list.filterState}</span>
		<span class="flex rounded-md border border-rule bg-paper p-0.5">
			{#each states as [v, label] (label)}
				<a
					href={href('approved', v)}
					class="flex min-h-9 pointer-coarse:min-h-11 items-center rounded px-3 text-[14px] text-print-2"
					class:is-on={approved === v}
					aria-current={approved === v ? 'true' : undefined}
				>
					{label}
				</a>
			{/each}
		</span>
	</div>
	{#if worlds}
		<div
			class="flex w-full min-w-0 items-center gap-2 sm:w-auto"
			role="group"
			aria-label={t.list.filterWorld}
		>
			<span class="text-[13px] font-semibold text-print-3">{t.list.filterWorld}</span>
			<span
				class="scrollbar-none flex max-w-full overflow-x-auto rounded-md border border-rule bg-paper p-0.5"
			>
				<a
					href={href('world', null)}
					class="flex min-h-9 pointer-coarse:min-h-11 shrink-0 items-center rounded px-3 text-[14px] text-print-2"
					class:is-on={!world}
					aria-current={!world ? 'true' : undefined}
				>
					{t.list.allWorlds}
				</a>
				{#each WORLDS as w (w)}
					<a
						href={href('world', w)}
						class="flex min-h-9 pointer-coarse:min-h-11 shrink-0 items-center rounded px-3 text-[14px] whitespace-nowrap text-print-2"
						class:is-on={world === w}
						aria-current={world === w ? 'true' : undefined}
					>
						{common.worlds[w]}
					</a>
				{/each}
			</span>
		</div>
	{/if}
</div>

<style>
	a:hover {
		color: var(--color-print);
		background: var(--color-paper-2);
	}
	.is-on,
	.is-on:hover {
		background: var(--color-mark);
		color: var(--color-print);
		font-weight: 600;
		box-shadow: inset 0 0 0 1px var(--color-signal);
	}
</style>
