<!-- A headline link that makes its whole `.group.relative` parent clickable. -->
<script lang="ts">
	import type { Snippet } from 'svelte';

	interface Props {
		href: string;
		children: Snippet;
		class?: string;
	}
	let { href, children, class: klass = '' }: Props = $props();
</script>

<a
	{href}
	class="decoration-signal decoration-2 underline-offset-[0.18em] group-hover:text-signal group-hover:underline after:absolute after:inset-0 after:rounded-lg focus-visible:underline focus-visible:outline-none focus-visible:after:outline-3 focus-visible:after:outline-offset-2 focus-visible:after:outline-signal {klass}"
>
	{@render children()}
</a>
