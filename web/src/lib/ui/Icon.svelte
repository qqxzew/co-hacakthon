<!--
  Small hand-drawn icon set (24×24, 2px strokes, round caps). Keep it small: add a path only when a
  screen needs it.
-->
<script lang="ts" module>
	export type IconName =
		| 'close'
		| 'arrow-right'
		| 'arrow-left'
		| 'check'
		| 'cross'
		| 'shield'
		| 'bolt'
		| 'chest'
		| 'phone'
		| 'lock'
		| 'wifi-off'
		| 'search'
		| 'refresh'
		| 'pause'
		| 'play'
		| 'skip'
		| 'eye'
		| 'question'
		| 'hand'
		| 'users'
		| 'trophy'
		| 'coin'
		| 'gift'
		| 'message'
		| 'upload'
		| 'printer'
		| 'download'
		| 'external'
		| 'stop'
		| 'hook'
		| 'chat'
		| 'sparkle-off'
		| 'volume'
		| 'menu'
		| 'expand'
		| 'shrink'
		| 'volume-off'
		| 'plus'
		| 'chevron-up'
		| 'chevron-down';
</script>

<script lang="ts">
	interface Props {
		name: IconName;
		size?: number | string;
		class?: string;
		label?: string;
		stroke?: number;
	}
	let { name, size = 24, class: klass = '', label, stroke = 2 }: Props = $props();
</script>

<svg
	width={size}
	height={size}
	viewBox="0 0 24 24"
	fill="none"
	stroke="currentColor"
	stroke-width={stroke}
	stroke-linecap="round"
	stroke-linejoin="round"
	class="shrink-0 {klass}"
	role={label ? 'img' : undefined}
	aria-label={label}
	aria-hidden={label ? undefined : 'true'}
>
	{#if name === 'close'}
		<path d="M6 6l12 12M18 6L6 18" />
	{:else if name === 'arrow-right'}
		<path d="M4 12h15M13 6l6 6-6 6" />
	{:else if name === 'arrow-left'}
		<path d="M20 12H5M11 6l-6 6 6 6" />
	{:else if name === 'check'}
		<path d="M4.5 12.5l5 5L19.5 6.5" />
	{:else if name === 'cross'}
		<path d="M6.5 6.5l11 11M17.5 6.5l-11 11" />
	{:else if name === 'shield'}
		<path d="M12 3l7.5 3v5.5c0 4.6-3.1 8.2-7.5 9.5-4.4-1.3-7.5-4.9-7.5-9.5V6L12 3z" />
	{:else if name === 'bolt'}
		<path d="M13.5 2.5L5 13.5h6.5l-1 8 8.5-11h-6.5l1-8z" />
	{:else if name === 'chest'}
		<path d="M3.5 10.5h17v9h-17zM3.5 10.5c0-3.3 2.7-6 6-6h5c3.3 0 6 2.7 6 6M10.5 10.5v3h3v-3" />
	{:else if name === 'phone'}
		<path
			d="M6.6 3.5h2.6l1.4 4.1-2 1.3a12 12 0 0 0 6.5 6.5l1.3-2 4.1 1.4v2.6c0 1-.9 2-2 2C10.6 19.4 4.6 13.4 4.6 5.5c0-1.1.9-2 2-2z"
		/>
	{:else if name === 'lock'}
		<path d="M6 10.5h12v10H6zM8.5 10.5V8a3.5 3.5 0 0 1 7 0v2.5" />
	{:else if name === 'wifi-off'}
		<path
			d="M3 3l18 18M8.5 16.5a5 5 0 0 1 7 0M5 12.6a10 10 0 0 1 4-2.3M19 12.6a10 10 0 0 0-3.6-2.2M12 20h.01"
		/>
	{:else if name === 'search'}
		<path d="M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13zM15.5 15.5L20 20" />
	{:else if name === 'refresh'}
		<path d="M20 11a8 8 0 0 0-14.6-4.5M4 4v4h4M4 13a8 8 0 0 0 14.6 4.5M20 20v-4h-4" />
	{:else if name === 'pause'}
		<path d="M8 5v14M16 5v14" />
	{:else if name === 'play'}
		<path d="M7 4.5v15l12-7.5-12-7.5z" />
	{:else if name === 'skip'}
		<path d="M5 5l9 7-9 7V5zM18 5v14" />
	{:else if name === 'eye'}
		<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z" /><circle
			cx="12"
			cy="12"
			r="2.8"
		/>
	{:else if name === 'question'}
		<path d="M9.2 9a2.9 2.9 0 0 1 5.6 1c0 2-2.8 2.6-2.8 4.5M12 18.5h.01" />
	{:else if name === 'hand'}
		<path
			d="M8 11V5.5a1.5 1.5 0 0 1 3 0V11M11 10V4.5a1.5 1.5 0 0 1 3 0V10M14 10.5V6a1.5 1.5 0 0 1 3 0v8c0 4-2.5 6.5-6 6.5-2.6 0-4.2-1.3-5.5-3.5L3.6 13.4a1.5 1.5 0 0 1 2.5-1.6L8 14"
		/>
	{:else if name === 'users'}
		<path
			d="M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7zM2.5 20c.6-3.4 3.2-5.5 6.5-5.5s5.9 2.1 6.5 5.5M16 4.3a3.5 3.5 0 0 1 0 6.4M18 14.8c1.9.7 3.2 2.5 3.5 5.2"
		/>
	{:else if name === 'trophy'}
		<path
			d="M7 4h10v5a5 5 0 0 1-10 0V4zM7 6H4v1.5A3.5 3.5 0 0 0 7.5 11M17 6h3v1.5a3.5 3.5 0 0 1-3.5 3.5M12 14v4M8 20.5h8"
		/>
	{:else if name === 'coin'}
		<circle cx="12" cy="12" r="8.5" /><path
			d="M14.5 9.2c-.6-.8-1.5-1.2-2.6-1.2-1.6 0-2.7.8-2.7 2s1.1 1.6 2.8 2 2.8.9 2.8 2.1-1.2 2-2.8 2c-1.2 0-2.2-.5-2.8-1.3M12 6.5V8M12 16v1.5"
		/>
	{:else if name === 'gift'}
		<path
			d="M4 10h16v10.5H4zM3 7h18v3H3zM12 7v13.5M12 7c-1.5-3.5-5.5-3.5-5.5-1S9.5 7 12 7zM12 7c1.5-3.5 5.5-3.5 5.5-1S14.5 7 12 7z"
		/>
	{:else if name === 'message'}
		<path d="M4 5.5h16v11H9l-5 4v-15z" />
	{:else if name === 'upload'}
		<path d="M12 15.5V4M7 9l5-5 5 5M4.5 15v4.5h15V15" />
	{:else if name === 'printer'}
		<path d="M7 9V3.5h10V9M7 17H4.5V9h15v8H17M7 14h10v6.5H7z" />
	{:else if name === 'download'}
		<path d="M12 4v11.5M7 10.5l5 5 5-5M4.5 19.5h15" />
	{:else if name === 'external'}
		<path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6" />
	{:else if name === 'stop'}
		<path d="M8.2 3h7.6L21 8.2v7.6L15.8 21H8.2L3 15.8V8.2L8.2 3z" /><path d="M8 12h8" />
	{:else if name === 'hook'}
		<path d="M12 2.5v11a4.5 4.5 0 0 1-9 0V11l2.5 2" /><circle cx="12" cy="2.8" r=".3" />
	{:else if name === 'chat'}
		<path
			d="M20.5 11.5c0 4.1-3.8 7.5-8.5 7.5-1.2 0-2.3-.2-3.3-.6L3.5 20l1.6-4A7 7 0 0 1 3.5 11.5C3.5 7.4 7.3 4 12 4s8.5 3.4 8.5 7.5z"
		/>
	{:else if name === 'sparkle-off'}
		<path d="M3 3l18 18M12 3v4M12 17v4M3 12h4M17 12h4" />
	{:else if name === 'volume'}
		<path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4v-5zM15.5 9a4 4 0 0 1 0 6M18 6.5a7.5 7.5 0 0 1 0 11" />
	{:else if name === 'menu'}
		<path d="M4 7h16M4 12h16M4 17h10" />
	{:else if name === 'expand'}
		<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5" />
	{:else if name === 'shrink'}
		<path d="M9 4v5H4M15 4v5h5M9 20v-5H4M15 20v-5h5" />
	{:else if name === 'volume-off'}
		<path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4v-5zM16 9.5l5 5M21 9.5l-5 5" />
	{:else if name === 'plus'}
		<path d="M12 5v14M5 12h14" />
	{:else if name === 'chevron-up'}
		<path d="M6 15l6-6 6 6" />
	{:else if name === 'chevron-down'}
		<path d="M6 9l6 6 6-6" />
	{/if}
</svg>
