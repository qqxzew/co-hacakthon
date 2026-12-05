<!-- A crankbait lure in our two lure colours, with treble hooks. Optional red notification badge:
     the lure that looks like a message. -->
<script lang="ts">
	let { badge = false, class: klass = '' }: { badge?: boolean; class?: string } = $props();
</script>

<svg viewBox="0 0 220 120" class={klass} aria-hidden="true">
	<defs>
		<linearGradient id="lure-body" x1="0" y1="0" x2="1" y2="1">
			<stop offset="0" style="stop-color: color-mix(in oklab, var(--color-lure) 55%, var(--color-bone))" />
			<stop offset="0.45" style="stop-color: var(--color-lure)" />
			<stop offset="1" style="stop-color: var(--color-blaze)" />
		</linearGradient>
		<linearGradient id="lure-belly" x1="0" y1="0" x2="0" y2="1">
			<stop offset="0" style="stop-color: var(--color-bone); stop-opacity: 0" />
			<stop offset="1" style="stop-color: var(--color-bone); stop-opacity: 0.35" />
		</linearGradient>
	</defs>
	<!-- lip (clear plastic) -->
	<path d="M44 58 L10 84 L20 92 L54 66 Z" style="fill: var(--color-bone)" opacity="0.28" />
	<!-- body -->
	<path
		d="M42 54 C40 30 100 18 160 32 C188 39 200 52 188 64 C172 80 104 86 58 72 C47 68 43 62 42 54 Z"
		fill="url(#lure-body)"
	/>
	<path d="M60 70 C100 82 160 78 186 64 C170 84 100 88 60 70 Z" fill="url(#lure-belly)" />
	<!-- scale marks -->
	<g
		fill="none"
		style="stroke: var(--color-ink)"
		stroke-opacity="0.22"
		stroke-width="2"
		stroke-linecap="round"
	>
		<path d="M98 34 q8 10 0 22" />
		<path d="M118 32 q8 11 0 25" />
		<path d="M138 34 q8 10 0 22" />
		<path d="M158 38 q6 8 0 17" />
	</g>
	<!-- tail -->
	<path d="M188 52 L214 36 L210 56 L216 74 L188 62 Z" style="fill: var(--color-blaze-deep)" />
	<!-- eye -->
	<circle cx="66" cy="46" r="10" style="fill: var(--color-bone)" />
	<circle cx="63" cy="46" r="5" style="fill: var(--color-ink)" />
	<circle cx="61" cy="44" r="1.6" style="fill: var(--color-bone)" />
	<!-- line tie -->
	<circle cx="44" cy="56" r="4" fill="none" style="stroke: var(--color-mute)" stroke-width="2.5" />
	<!-- treble hooks -->
	<g
		fill="none"
		style="stroke: var(--color-mute)"
		stroke-width="3"
		stroke-linecap="round"
		stroke-linejoin="round"
	>
		<path d="M96 78 v16 M96 94 q-10 10 -16 0 l4 -2 M96 94 q10 10 16 0 l-4 -2 M96 94 v12 q0 6 -6 4" />
		<path d="M156 74 v16 M156 90 q-10 10 -16 0 l4 -2 M156 90 q10 10 16 0 l-4 -2 M156 90 v12 q0 6 -6 4" />
	</g>
	{#if badge}
		<g class="badge">
			<circle
				cx="176"
				cy="24"
				r="17"
				style="fill: var(--color-alarm); stroke: var(--color-ink)"
				stroke-width="4"
			/>
			<text
				x="176"
				y="31"
				text-anchor="middle"
				font-family="var(--font-phone)"
				font-size="20"
				font-weight="700"
				style="fill: var(--color-bone)"
			>
				1
			</text>
		</g>
	{/if}
</svg>

<style>
	.badge {
		transform-box: fill-box;
		transform-origin: center;
		animation: badge-pop 0.5s var(--ease-spring) both;
	}
	@keyframes badge-pop {
		from {
			transform: scale(0);
		}
		to {
			transform: scale(1);
		}
	}
</style>
