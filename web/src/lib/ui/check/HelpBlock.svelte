<!-- Shown first when the check sees grooming, sexting or blackmail signals: what to do, then two numbers. -->
<script lang="ts">
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';

	const lines = [check.help.linka, check.help.police];
</script>

<section class="card animate-rise overflow-hidden border-l-4 border-l-warn" aria-labelledby="pomoc-hned">
	<div class="grid gap-6 p-5 md:p-7 lg:grid-cols-12 lg:gap-8">
		<div class="lg:col-span-6">
			<h2
				id="pomoc-hned"
				class="flex items-start gap-2.5 text-2xl leading-tight font-semibold text-warn md:text-[1.75rem]"
			>
				<Icon name="shield" size={28} class="mt-0.5" />
				{check.help.title}
			</h2>
			<p class="mt-3 text-lg leading-snug font-medium">{check.help.text}</p>
			<a href="/pomoc#vyhruzky" class="plink mt-4 inline-flex items-center gap-1.5 text-[15px] font-medium">
				{check.help.more}
				<Icon name="arrow-right" size={16} />
			</a>
		</div>
		<ul class="grid gap-3 sm:grid-cols-2 lg:col-span-6">
			{#each lines as l (l.tel)}
				<li>
					<a
						href="tel:{l.tel}"
						class="flex h-full min-h-16 items-center gap-3 rounded-md border border-rule bg-paper px-4 py-3 transition-colors hover:border-signal hover:bg-mark/50"
					>
						<Icon name="phone" size={22} class="text-signal" />
						<span class="min-w-0">
							<span class="num block text-2xl font-bold text-print">{l.number}</span>
							<span class="block text-[15px] font-semibold">{l.label}</span>
							{#if l.note}<span class="block text-[13px] leading-snug text-print-3">{nbsp(l.note)}</span>{/if}
						</span>
					</a>
				</li>
			{/each}
		</ul>
	</div>
</section>
