<!--
  Typeset text mark for the end of the reveal: "Preventivní program pro Policii ČR".
  Deliberately type only: we don't draw or ship the official police emblem.
-->
<script lang="ts">
	import { host as t } from '$lib/i18n/cs/host';

	let { size = 'lg' }: { size?: 'sm' | 'lg' } = $props();
</script>

<p class="mark-type inline-flex items-center {size === 'lg' ? 't-md' : 't-xs'} font-bold text-bone">
	<span class="rule" aria-hidden="true"></span>
	<span class="semiwide tracking-[0.06em]">{t.reveal.brandLine}</span>
	<span class="rule" aria-hidden="true"></span>
</p>

<style>
	.mark-type {
		gap: 0.7em;
		font-variant-caps: all-small-caps;
		letter-spacing: 0.08em;
	}
	.rule {
		display: block;
		width: 2.2em;
		height: 2px;
		background: currentColor;
		opacity: 0.55;
	}
</style>
