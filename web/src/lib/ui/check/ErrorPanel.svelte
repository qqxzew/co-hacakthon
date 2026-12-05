<!--
  Check errors. When the AI is down (503) the panel turns into a checklist of red flags, so the page
  stays useful. 429 counts down when the API says how long to wait.
-->
<script lang="ts">
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';
	import type { CheckErrorState } from './check';

	interface Props {
		error: CheckErrorState;
		onretry?: () => void;
	}
	let { error, onretry }: Props = $props();

	let left = $state<number | null>(null);
	let ticked = $state<boolean[]>(check.redFlags.map(() => false));
	const anyTicked = $derived(ticked.some(Boolean));

	$effect(() => {
		left = error.retryAfter;
		if (!error.retryAfter) return;
		const id = setInterval(() => {
			left = left && left > 1 ? left - 1 : null;
			if (left === null) clearInterval(id);
		}, 1000);
		return () => clearInterval(id);
	});

	const copy = $derived(
		{
			tooLarge: check.errors.tooLarge,
			unsupported: check.errors.unsupported,
			aiUnavailable: check.errors.aiUnavailable,
			network: check.errors.network,
			invalid: check.errors.invalid,
			generic: check.errors.generic,
			rateLimited: { title: check.errors.rateLimited.title, text: check.errors.rateLimited.text(left) }
		}[error.kind]
	);
	const retryable = $derived(['rateLimited', 'aiUnavailable', 'network', 'generic'].includes(error.kind));
	const waiting = $derived(error.kind === 'rateLimited' && left !== null);
</script>

<section class="card animate-rise overflow-hidden border-l-4 border-l-warn" aria-labelledby="kontrola-chyba">
	<div class="p-5 md:p-7">
		<h2 id="kontrola-chyba" class="flex items-start gap-2.5 text-2xl leading-tight font-semibold">
			<Icon name={error.kind === 'network' ? 'wifi-off' : 'cross'} size={26} class="mt-0.5 text-warn" />
			{copy.title}
		</h2>
		<p class="mt-2 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{nbsp(copy.text)}</p>
		{#if retryable && onretry}
			<button type="button" class="pbtn pbtn-outline mt-5" disabled={waiting} onclick={onretry}>
				<Icon name="refresh" size={18} />
				{check.errors.retry}
				{#if waiting}<span class="num">({left} s)</span>{/if}
			</button>
		{/if}
	</div>

	{#if error.kind === 'aiUnavailable'}
		<ol class="grid border-t border-rule md:grid-cols-2">
			{#each check.redFlags as flag, i (i)}
				<li class="border-b border-rule md:odd:border-r">
					<button
						type="button"
						class="flex min-h-14 w-full items-start gap-3 px-5 py-3 text-left text-[16px] leading-snug transition-colors hover:bg-paper-2 md:px-7"
						aria-pressed={ticked[i]}
						onclick={() => (ticked[i] = !ticked[i])}
					>
						<span
							class="mt-0.5 flex size-5 shrink-0 items-center justify-center rounded border-2 transition-colors {ticked[
								i
							]
								? 'border-signal bg-signal text-white'
								: 'border-print-3 bg-paper'}"
						>
							{#if ticked[i]}<Icon name="check" size={14} stroke={3} />{/if}
						</span>
						<span>{nbsp(flag)}</span>
					</button>
				</li>
			{/each}
		</ol>
		<p
			class="px-5 py-4 text-[17px] leading-snug md:px-7 {anyTicked
				? 'bg-mark font-semibold text-signal-deep'
				: 'text-print-2'}"
			aria-live="polite"
		>
			{nbsp(check.rule3z)}
		</p>
	{/if}
</section>
