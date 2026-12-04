<script lang="ts">
	import { firstLine, formatStamp } from '$lib/admin/format';
	import FilterBar from '$lib/admin/ui/FilterBar.svelte';
	import StatusChip from '$lib/admin/ui/StatusChip.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { common } from '$lib/i18n/cs/common';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const c = t.scenarios.cols;
	const href = (id: string) => `/admin/scenarios/${encodeURIComponent(id)}`;
</script>

<svelte:head><title>{t.scenarios.title} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 py-5 lg:px-8 lg:py-7">
	<div class="flex flex-wrap items-end justify-between gap-3">
		<div>
			<h1 class="text-[1.6rem] font-bold tracking-tight">{t.scenarios.title}</h1>
			<p class="mt-1 text-[14.5px] text-print-2">{t.scenarios.lead}</p>
		</div>
		<a href="/admin/scenarios/new" class="pbtn"><Icon name="plus" size={18} />{t.scenarios.new}</a>
	</div>

	<div class="mt-5"><FilterBar worlds /></div>

	<section class="card mt-4 overflow-hidden">
		<p class="border-b border-rule px-4 py-2 text-[13px] text-print-3">{t.list.count(data.list.length)}</p>
		{#if data.list.length === 0}
			<div class="px-4 py-10 text-center text-[14.5px] text-print-2">
				{data.filtered ? t.list.empty : t.list.emptyAll}
				{#if data.filtered}<a class="plink ml-2" href="/admin/scenarios">{t.list.reset}</a>{/if}
			</div>
		{:else}
			<table class="hidden w-full table-fixed text-[14px] md:table">
				<thead class="bg-paper-2 text-left text-[12.5px] text-print-3">
					<tr>
						<th class="px-4 py-2 font-semibold">{c.message}</th>
						<th class="w-[7.5rem] px-3 py-2 font-semibold">{c.world}</th>
						<th class="w-[8.5rem] px-3 py-2 font-semibold">{c.trick}</th>
						<th class="hidden w-[10rem] px-3 py-2 font-semibold xl:table-cell">{c.kinds}</th>
						<th class="w-[3.5rem] px-3 py-2 font-semibold" title={t.scenarioForm.level}>{c.level}</th>
						<th class="w-[7.5rem] px-3 py-2 font-semibold">{c.state}</th>
						<th class="w-[7.5rem] px-4 py-2 text-right font-semibold">{t.list.updated}</th>
					</tr>
				</thead>
				<tbody class="divide-y divide-rule">
					{#each data.list as s (s.id)}
						<tr class="row relative">
							<td class="px-4 py-2.5">
								<a
									href={href(s.id)}
									class="block truncate font-semibold after:absolute after:inset-0 hover:text-signal"
								>
									{s.scenario.sender.name}
									<span class="ml-1 font-mono text-[12px] font-normal text-print-3">{s.id}</span>
								</a>
								<span class="block truncate font-phone text-[13.5px] text-print-2">
									{firstLine(s.scenario.items, 120)}
								</span>
							</td>
							<td class="px-3 py-2.5 whitespace-nowrap">{common.worlds[s.world]}</td>
							<td class="px-3 py-2.5 whitespace-nowrap">
								{#if s.isScam && s.trigger}{common.triggers[s.trigger]}{:else}<span class="text-print-3">
										{t.scenarios.legit}
									</span>{/if}
							</td>
							<td class="hidden px-3 py-2.5 text-[13px] text-print-2 xl:table-cell">
								{s.kinds.map((k) => t.kinds[k]).join(', ')}
							</td>
							<td class="num px-3 py-2.5" title={t.scenarios.levelLabel(s.level)}>{s.level}</td>
							<td class="px-3 py-2.5"><StatusChip approved={s.approved} /></td>
							<td class="num px-4 py-2.5 text-right whitespace-nowrap text-print-3">
								{formatStamp(s.updatedAt)}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>

			<ul class="divide-y divide-rule md:hidden">
				{#each data.list as s (s.id)}
					<li>
						<a href={href(s.id)} class="row block px-4 py-3">
							<span class="flex items-center justify-between gap-3">
								<span class="min-w-0 truncate font-semibold">{s.scenario.sender.name}</span>
								<StatusChip approved={s.approved} />
							</span>
							<span class="mt-0.5 block truncate font-phone text-[13.5px] text-print-2">
								{firstLine(s.scenario.items, 70)}
							</span>
							<span class="mt-1 block text-[12.5px] text-print-3">
								{common.worlds[s.world]} · {s.isScam && s.trigger
									? common.triggers[s.trigger]
									: t.scenarios.legit} ·
								{formatStamp(s.updatedAt)}
							</span>
						</a>
					</li>
				{/each}
			</ul>
		{/if}
	</section>
</div>

<style>
	.row:hover {
		background: var(--color-paper-2);
	}
</style>
