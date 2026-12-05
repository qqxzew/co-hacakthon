<!-- Portal footer: navy, simple columns. -->
<script lang="ts">
	import { common, portal } from '$lib/i18n/cs';
	import Logo from '$lib/ui/Logo.svelte';

	const lines = [common.help.police, common.help.emergency, common.help.linka, common.help.bilyKruh];
	const tel = (n: string) => `tel:${n.replace(/\s/g, '')}`;
</script>

<footer class="bg-print text-paper print:hidden">
	<div class="mx-auto max-w-7xl px-5 pt-12 pb-8 md:px-8">
		<div class="grid grid-cols-2 gap-x-6 gap-y-10 lg:grid-cols-12">
			<div class="col-span-2 lg:col-span-5">
				<Logo tone="paper" class="text-2xl !text-paper" />
			</div>

			<div class="col-span-2 lg:col-span-3">
				<h2 class="text-sm font-semibold text-paper">{portal.footer.linesTitle}</h2>
				<ul class="mt-2 md:mt-3 md:space-y-2">
					{#each lines as h (h.number)}
						<li class="text-sm">
							<a href={tel(h.number)} class="num flex min-h-11 items-center gap-2 hover:underline md:min-h-6">
								<span class="w-16 shrink-0 font-semibold">{h.number}</span>
								<span class="text-paper/75">{h.label}</span>
							</a>
						</li>
					{/each}
				</ul>
			</div>

			{#each portal.footer.cols as col (col.title)}
				<div class="lg:col-span-2">
					<h2 class="text-sm font-semibold text-paper">{col.title}</h2>
					<ul class="mt-2 md:mt-3 md:space-y-2">
						{#each col.links as l (l.href)}
							<li>
								<a
									class="flex min-h-11 items-center text-sm text-paper/75 hover:text-paper hover:underline md:min-h-6"
									href={l.href}
								>
									{l.label}
								</a>
							</li>
						{/each}
					</ul>
				</div>
			{/each}
		</div>

		<p class="mt-12 border-t border-paper/15 pt-6 text-[13px] text-paper/55">{portal.footer.origin}</p>
	</div>
</footer>
