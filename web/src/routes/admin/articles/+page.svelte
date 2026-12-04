<script lang="ts">
	import { formatStamp } from '$lib/admin/format';
	import FilterBar from '$lib/admin/ui/FilterBar.svelte';
	import StatusChip from '$lib/admin/ui/StatusChip.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';
	import { common } from '$lib/i18n/cs/common';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const c = t.articles.cols;
	const href = (slug: string) => `/admin/articles/${encodeURIComponent(slug)}`;
</script>

<svelte:head><title>{t.articles.title} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 py-5 lg:px-8 lg:py-7">
	<div class="flex flex-wrap items-end justify-between gap-3">
		<div>
			<h1 class="text-[1.6rem] font-bold tracking-tight">{t.articles.title}</h1>
			<p class="mt-1 text-[14.5px] text-print-2">{t.articles.lead}</p>
		</div>
		<a href="/admin/articles/new" class="pbtn"><Icon name="plus" size={18} />{t.articles.new}</a>
	</div>

	<div class="mt-5"><FilterBar /></div>

	<section class="card mt-4 overflow-hidden">
		<p class="border-b border-rule px-4 py-2 text-[13px] text-print-3">{t.list.count(data.list.length)}</p>
		{#if data.list.length === 0}
			<div class="px-4 py-10 text-center text-[14.5px] text-print-2">
				{data.filtered ? t.list.empty : t.list.emptyAll}
				{#if data.filtered}<a class="plink ml-2" href="/admin/articles">{t.list.reset}</a>{/if}
			</div>
		{:else}
			<table class="hidden w-full table-fixed text-[14px] md:table">
				<thead class="bg-paper-2 text-left text-[12.5px] text-print-3">
					<tr>
						<th class="px-4 py-2 font-semibold">{c.title}</th>
						<th class="w-[8.5rem] px-3 py-2 font-semibold">{c.world}</th>
						<th class="w-[8.5rem] px-3 py-2 font-semibold">{c.trick}</th>
						<th class="w-[7.5rem] px-3 py-2 font-semibold">{c.state}</th>
						<th class="w-[7.5rem] px-4 py-2 text-right font-semibold">{t.list.updated}</th>
					</tr>
				</thead>
				<tbody class="divide-y divide-rule">
					{#each data.list as a (a.slug)}
						<tr class="row relative">
							<td class="px-4 py-2.5">
								<a
									href={href(a.slug)}
									class="block truncate font-semibold after:absolute after:inset-0 hover:text-signal"
								>
									{a.title}
								</a>
								<span class="block truncate text-[13px] text-print-3">
									<span class="font-mono">/clanky/{a.slug}</span>{#if a.hasCase}{' '}· {t.articles
											.hasCase}{/if}
								</span>
							</td>
							<td class="px-3 py-2.5">{common.worlds[a.world]}</td>
							<td class="px-3 py-2.5">{common.triggers[a.trick]}</td>
							<td class="px-3 py-2.5"><StatusChip approved={a.approved} /></td>
							<td class="num px-4 py-2.5 text-right whitespace-nowrap text-print-3">
								{formatStamp(a.updatedAt)}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>

			<ul class="divide-y divide-rule md:hidden">
				{#each data.list as a (a.slug)}
					<li>
						<a href={href(a.slug)} class="row block px-4 py-3">
							<span class="flex items-start justify-between gap-3">
								<span class="min-w-0 font-semibold">{a.title}</span>
								<StatusChip approved={a.approved} />
							</span>
							<span class="mt-1 block text-[12.5px] text-print-3">
								{common.worlds[a.world]} · {common.triggers[a.trick]} · {formatStamp(a.updatedAt)}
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
