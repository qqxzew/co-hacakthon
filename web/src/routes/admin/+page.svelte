<script lang="ts">
	import { formatLongDay, formatStamp } from '$lib/admin/format';
	import StatusChip from '$lib/admin/ui/StatusChip.svelte';
	import { admin as t } from '$lib/i18n/cs/admin';
	import Icon from '$lib/ui/Icon.svelte';

	let { data } = $props();
	const d = t.dashboard;
	const kinds = ['scenario', 'article', 'stat'] as const;
	const listHref = { scenario: '/admin/scenarios', article: '/admin/articles', stat: '/admin/stats' };
	const newHref = {
		scenario: '/admin/scenarios/new',
		article: '/admin/articles/new',
		stat: '/admin/stats#nove'
	};
</script>

<svelte:head><title>{d.title} · {t.titleSuffix}</title></svelte:head>

<div class="px-4 py-5 lg:px-8 lg:py-7">
	<div class="flex flex-wrap items-baseline justify-between gap-2">
		<h1 class="ah1">{d.title}</h1>
		<p class="text-[14px] text-print-3 first-letter:uppercase">{formatLongDay(data.now)}</p>
	</div>

	<div class="mt-5 grid grid-cols-1 items-start gap-5 xl:grid-cols-12">
		<div class="grid min-w-0 grid-cols-1 gap-5 xl:col-span-8">
			<section class="card" aria-labelledby="queue-h">
				<header class="flex items-baseline justify-between gap-3 border-b border-rule px-4 py-3 md:px-5">
					<h2 id="queue-h" class="ah2">{d.queue}</h2>
					{#if data.queue.length}<span class="chip-draft num rounded px-2 text-[13px] font-semibold">
							{data.queue.length}
						</span>{/if}
				</header>
				{#if data.queue.length}
					<ul class="divide-y divide-rule">
						{#each data.queue as r (r.href)}
							<li>
								<a href={r.href} class="row flex items-center gap-4 px-4 py-3 md:px-5">
									<span class="hidden w-16 shrink-0 text-[12.5px] font-semibold text-print-3 sm:block">
										{d.entity[r.kind]}
									</span>
									<span class="min-w-0 flex-1">
										<span class="block truncate font-semibold">{r.title}</span>
										<span class="block truncate text-[13.5px] text-print-2">
											<span class="text-print-3 sm:hidden">{d.entity[r.kind]} ·</span>
											{r.sub}
										</span>
									</span>
									<span class="num hidden shrink-0 text-[13px] text-print-3 sm:block">
										{formatStamp(r.updatedAt)}
									</span>
									<span class="flex shrink-0 items-center gap-1 text-[14px] font-semibold text-signal">
										<span class="max-sm:sr-only">{d.review}</span><Icon name="arrow-right" size={16} />
									</span>
								</a>
							</li>
						{/each}
					</ul>
				{:else}
					<p class="flex items-center gap-2 px-4 py-6 text-[14.5px] text-print-2 md:px-5">
						<Icon name="check" size={18} />{d.queueEmpty}
					</p>
				{/if}
			</section>

			<section class="card" aria-labelledby="recent-h">
				<h2 id="recent-h" class="border-b border-rule px-4 py-3 ah2 md:px-5">
					{d.recent}
				</h2>
				{#if data.recent.length}
					<ol class="divide-y divide-rule">
						{#each data.recent as r (r.href)}
							<li>
								<a
									href={r.href}
									class="row grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-4 px-4 py-2.5 sm:grid-cols-[auto_minmax(0,1fr)_auto] md:px-5"
								>
									<span class="num hidden w-[5.5rem] text-[13px] text-print-3 sm:block">
										{formatStamp(r.updatedAt)}
									</span>
									<span class="min-w-0">
										<span class="block truncate text-[14.5px]">
											<span class="text-print-3">{d.entity[r.kind]} ·</span>
											{r.title}
										</span>
										<span class="num block text-[12.5px] text-print-3 sm:hidden">
											{formatStamp(r.updatedAt)}
										</span>
									</span>
									<StatusChip approved={r.approved} />
								</a>
							</li>
						{/each}
					</ol>
				{:else}
					<p class="px-4 py-6 text-[14.5px] text-print-2 md:px-5">{d.recentEmpty}</p>
				{/if}
			</section>
		</div>

		<div class="grid min-w-0 grid-cols-1 gap-5 xl:col-span-4">
			<section class="card" aria-labelledby="counts-h">
				<h2 id="counts-h" class="border-b border-rule px-4 py-3 ah2">{d.counts}</h2>
				<table class="w-full text-[14.5px]">
					<thead>
						<tr class="text-left text-[12.5px] text-print-3">
							<th class="px-4 pt-3 pb-1 font-semibold"><span class="sr-only">{d.counts}</span></th>
							<th class="px-2 pt-3 pb-1 text-right font-semibold">{t.states.approvedPl}</th>
							<th class="px-4 pt-3 pb-1 text-right font-semibold">{t.states.drafts}</th>
						</tr>
					</thead>
					<tbody>
						{#each kinds as k (k)}
							<tr class="border-t border-rule first:border-t-0">
								<th class="px-4 py-2.5 text-left font-semibold">
									<a class="hover:text-signal hover:underline" href={listHref[k]}>{d.entityPl[k]}</a>
								</th>
								<td class="num px-2 py-2.5 text-right text-[1.15rem] font-semibold">
									{data.counts[k].approved}
								</td>
								<td
									class="num px-4 py-2.5 text-right text-[1.15rem] font-semibold"
									class:text-print-3={data.counts[k].drafts === 0}
								>
									{data.counts[k].drafts}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
				<div class="flex flex-wrap gap-2 border-t border-rule px-4 py-3">
					{#each kinds as k (k)}
						<a href={newHref[k]} class="abtn"><Icon name="plus" size={15} />{d.newEntity[k]}</a>
					{/each}
				</div>
			</section>

			<section class="card px-4 py-3" aria-labelledby="rules-h">
				<h2 id="rules-h" class="ah2">{d.rulesTitle}</h2>
				<ol
					class="mt-2 grid list-decimal gap-2 pl-5 text-[14px]/[1.5] text-print-2 marker:font-semibold marker:text-print"
				>
					{#each d.rules as rule, i (i)}<li>{rule}</li>{/each}
				</ol>
			</section>
		</div>
	</div>
</div>

<style>
	.row:hover {
		background: var(--color-paper-2);
	}
</style>
