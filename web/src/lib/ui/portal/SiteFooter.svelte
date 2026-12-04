<!-- Portal footer: ink block, help numbers first, then links, then the data promise. -->
<script lang="ts">
	import { common, portal } from '$lib/i18n/cs';
	import Logo from '$lib/ui/Logo.svelte';

	const lines = [common.help.police, common.help.emergency, common.help.linka, common.help.bilyKruh];
</script>

<footer class="mt-24 bg-print text-paper print:hidden">
	<div class="mx-auto max-w-7xl px-5 pt-14 pb-10 md:px-8">
		<div class="grid gap-12 lg:grid-cols-12">
			<div class="lg:col-span-5">
				<Logo tone="paper" class="text-3xl !text-paper" />
				<p class="mt-5 max-w-sm font-serif text-2xl leading-snug text-paper/90 italic">
					{portal.footer.claim}
				</p>
			</div>
			<ul class="grid grid-cols-2 gap-x-6 gap-y-5 sm:grid-cols-4 lg:col-span-7 lg:grid-cols-4">
				{#each lines as h (h.number)}
					<li>
						<a href="tel:{h.number.replace(/\s/g, '')}" class="group block">
							<span class="num block font-mono text-2xl font-semibold text-mark group-hover:underline">
								{h.number}
							</span>
							<span class="mt-1 block text-sm font-semibold">{h.label}</span>
							{#if 'note' in h}<span class="mt-0.5 block text-[13px] leading-snug text-paper/60">
									{h.note}
								</span>{/if}
						</a>
					</li>
				{/each}
			</ul>
		</div>

		<div class="mt-14 grid gap-10 border-t border-paper/15 pt-10 sm:grid-cols-3 lg:grid-cols-12">
			{#each portal.footer.cols as col (col.title)}
				<div class="lg:col-span-3">
					<p class="eyebrow text-paper/50">{col.title}</p>
					<ul class="mt-4 space-y-2.5">
						{#each col.links as l (l.href)}
							<li><a class="plink text-[15px] text-paper/85 hover:text-paper" href={l.href}>{l.label}</a></li>
						{/each}
					</ul>
				</div>
			{/each}
			<p class="text-sm leading-relaxed text-paper/60 sm:col-span-3 lg:col-span-3">{portal.footer.data}</p>
		</div>

		<p class="mt-12 text-[13px] text-paper/45">{portal.footer.origin}</p>
	</div>
</footer>
