<!-- A number that counts up to `value` (from `from`). Instant with reduced motion. -->
<script lang="ts">
	import { onMount } from 'svelte';

	interface Props {
		value: number;
		from?: number;
		duration?: number;
		delay?: number;
		prefix?: string;
	}
	let { value, from = 0, duration = 1400, delay = 0, prefix = '' }: Props = $props();

	let shown = $state(0);
	let raf = 0;
	let timer: ReturnType<typeof setTimeout> | null = null;

	function run(to: number, start: number) {
		cancelAnimationFrame(raf);
		if (timer) clearTimeout(timer);
		if (matchMedia('(prefers-reduced-motion: reduce)').matches || to === start) {
			shown = to;
			return;
		}
		shown = start;
		timer = setTimeout(() => {
			const t0 = performance.now();
			const step = (now: number) => {
				const k = Math.min(1, (now - t0) / duration);
				const eased = 1 - Math.pow(1 - k, 4);
				shown = Math.round(start + (to - start) * eased);
				if (k < 1) raf = requestAnimationFrame(step);
			};
			raf = requestAnimationFrame(step);
		}, delay);
	}

	let last: number | null = null;
	$effect(() => {
		const to = value;
		run(to, last ?? from);
		last = to;
	});
	onMount(() => () => {
		cancelAnimationFrame(raf);
		if (timer) clearTimeout(timer);
	});
</script>

<span class="num">{prefix}{shown.toLocaleString('cs-CZ')}</span>
