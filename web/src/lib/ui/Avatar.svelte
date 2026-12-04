<!--
  Avatar art for every id in content/avatars.json. Drawn by hand in SVG (64×64), no emoji, no images.
  Skins are little blob characters with an accessory; animals are flat geometric faces.
  The eyes blink every few seconds (off with reduced motion).
-->
<script lang="ts">
	import type { Avatar } from '$lib/api/types';
	import { cosmeticLabel } from '$lib/content/catalog';

	interface Props {
		avatar: Avatar | { kind: 'photo' } | null | undefined;
		size?: number;
		cosmetics?: string[];
		class?: string;
		title?: string;
		blink?: boolean;
	}
	let { avatar, size = 48, cosmetics = [], class: klass = '', title, blink = true }: Props = $props();

	const id = $derived(avatar && 'id' in avatar ? avatar.id : 'default-1');
	const kind = $derived(avatar?.kind ?? 'skin');

	const blob: Record<string, string> = {
		'default-1': '#4ea8ff',
		'default-2': '#3ddc84',
		'default-3': '#ff9f43',
		'cap-red': '#b69cff',
		'glasses-gold': '#2ec4b6',
		'hoodie-black': '#ffd23f',
		'crown-pixel': '#ff7eb6',
		'headset-neon': '#9be7c4'
	};
	const bg: Record<string, string> = {
		catfish: '#20404c',
		mole: '#3a2e26',
		tapir: '#2b3640',
		badger: '#2f3a3a',
		lemur: '#2c3b44',
		lynx: '#3b2f22',
		carp: '#1f3b46',
		owl: '#3a3024'
	};
	const badge = $derived(cosmetics[0]);
	// Stagger blinking so a lobby full of avatars doesn't blink in sync.
	const delay = $derived(((id.charCodeAt(0) * 7 + id.length * 13) % 50) / 10);
</script>

<span class="relative inline-block shrink-0 {klass}" style="width:{size}px;height:{size}px">
	<svg
		viewBox="0 0 64 64"
		width={size}
		height={size}
		role="img"
		aria-label={title ?? 'avatar'}
		class:blinky={blink}
		style="--blink-delay:{delay}s"
	>
		{#if kind === 'animal'}
			<circle cx="32" cy="32" r="32" fill={bg[id] ?? '#22495a'} />
			{#if id === 'catfish'}
				<ellipse cx="32" cy="36" rx="20" ry="15" fill="#6c8ea4" />
				<ellipse cx="32" cy="40" rx="13" ry="5" fill="#2b3e4a" />
				<path
					d="M19 41 Q10 44 7 52 M45 41 Q54 44 57 52 M22 43 Q16 49 15 56 M42 43 Q48 49 49 56"
					stroke="#c9d6dd"
					stroke-width="1.8"
					fill="none"
					stroke-linecap="round"
				/>
				<g class="eyes">
					<circle cx="24" cy="29" r="3.2" fill="#0b1a1f" /><circle cx="40" cy="29" r="3.2" fill="#0b1a1f" />
				</g>
				<circle cx="25" cy="28" r="1" fill="#fff" /><circle cx="41" cy="28" r="1" fill="#fff" />
			{:else if id === 'mole'}
				<circle cx="32" cy="35" r="20" fill="#6b5442" />
				<path
					d="M14 50 l4-6 M20 53 l2-7 M50 50 l-4-6 M44 53 l-2-7"
					stroke="#f2e6d6"
					stroke-width="2.4"
					stroke-linecap="round"
				/>
				<g class="eyes">
					<circle cx="25" cy="30" r="1.8" fill="#0b1a1f" /><circle cx="39" cy="30" r="1.8" fill="#0b1a1f" />
				</g>
				<ellipse cx="32" cy="38" rx="6.5" ry="5" fill="#ff8fa3" />
				<circle cx="30" cy="37.5" r="1.1" fill="#b4526a" /><circle cx="34" cy="37.5" r="1.1" fill="#b4526a" />
			{:else if id === 'tapir'}
				<path
					d="M14 30 Q14 16 32 16 Q50 16 50 30 L50 34 Q50 42 40 44 L40 52 Q40 57 34 57 Q30 57 30 53 L30 44 Q14 42 14 34 Z"
					fill="#48545e"
				/>
				<path d="M15 31 Q32 38 49 31 L49 34 Q32 41 15 34 Z" fill="#e8e6df" />
				<circle cx="19" cy="17" r="5" fill="#48545e" /><circle cx="45" cy="17" r="5" fill="#48545e" />
				<g class="eyes">
					<circle cx="24" cy="26" r="2.4" fill="#0b1a1f" /><circle cx="40" cy="26" r="2.4" fill="#0b1a1f" />
				</g>
			{:else if id === 'badger'}
				<path d="M12 34 Q12 14 32 14 Q52 14 52 34 Q52 52 32 54 Q12 52 12 34 Z" fill="#e9e6de" />
				<path
					d="M18 22 Q22 30 23 44 L27 44 Q27 28 24 18 Z M46 22 Q42 30 41 44 L37 44 Q37 28 40 18 Z"
					fill="#26302f"
				/>
				<path d="M28 14 L36 14 L34.5 40 L29.5 40 Z" fill="#e9e6de" />
				<g class="eyes">
					<circle cx="25" cy="33" r="2.2" fill="#e9e6de" /><circle cx="39" cy="33" r="2.2" fill="#e9e6de" />
				</g>
				<ellipse cx="32" cy="46" rx="3.6" ry="2.6" fill="#26302f" />
			{:else if id === 'lemur'}
				<path d="M12 22 L20 12 L26 22 M52 22 L44 12 L38 22" fill="#7b8a93" />
				<ellipse cx="32" cy="35" rx="21" ry="19" fill="#7b8a93" />
				<path d="M22 50 Q32 30 42 50 Q32 58 22 50 Z" fill="#eef0ea" />
				<circle cx="24" cy="32" r="7.5" fill="#1e2428" /><circle cx="40" cy="32" r="7.5" fill="#1e2428" />
				<g class="eyes">
					<circle cx="24" cy="32" r="4.6" fill="#ffb02e" /><circle cx="40" cy="32" r="4.6" fill="#ffb02e" />
					<circle cx="24" cy="32" r="2" fill="#0b1a1f" /><circle cx="40" cy="32" r="2" fill="#0b1a1f" />
				</g>
				<ellipse cx="32" cy="44" rx="2.5" ry="1.8" fill="#1e2428" />
			{:else if id === 'lynx'}
				<path d="M13 30 L16 9 L27 19 Z M51 30 L48 9 L37 19 Z" fill="#d9a066" />
				<path d="M16 9 L15 3 M48 9 L49 3" stroke="#1e1a16" stroke-width="2.6" stroke-linecap="round" />
				<path d="M10 40 Q10 18 32 18 Q54 18 54 40 Q48 54 32 55 Q16 54 10 40 Z" fill="#d9a066" />
				<path d="M10 40 L4 46 L13 46 M54 40 L60 46 L51 46" fill="#d9a066" />
				<path d="M22 44 Q32 52 42 44 Q38 54 32 54 Q26 54 22 44 Z" fill="#f4e3cc" />
				<g class="eyes">
					<ellipse cx="24" cy="33" rx="3" ry="3.4" fill="#2b5d2b" /><ellipse
						cx="40"
						cy="33"
						rx="3"
						ry="3.4"
						fill="#2b5d2b"
					/>
					<ellipse cx="24" cy="33" rx="1" ry="2.6" fill="#0b1a1f" /><ellipse
						cx="40"
						cy="33"
						rx="1"
						ry="2.6"
						fill="#0b1a1f"
					/>
				</g>
				<path d="M30 41 L34 41 L32 43.5 Z" fill="#8a4b3a" />
			{:else if id === 'carp'}
				<ellipse cx="32" cy="34" rx="21" ry="18" fill="#ff8a3d" />
				<path
					d="M20 30 q4 -4 8 0 M28 30 q4 -4 8 0 M36 30 q4 -4 8 0 M24 38 q4 -4 8 0 M32 38 q4 -4 8 0"
					stroke="#d9601a"
					stroke-width="1.6"
					fill="none"
					stroke-linecap="round"
				/>
				<ellipse cx="32" cy="47" rx="6" ry="4.4" fill="#7a2e10" /><ellipse
					cx="32"
					cy="47"
					rx="3.6"
					ry="2.4"
					fill="#3d1508"
				/>
				<g class="eyes">
					<circle cx="21" cy="25" r="4" fill="#fff" /><circle cx="43" cy="25" r="4" fill="#fff" />
					<circle cx="22" cy="25.5" r="2.1" fill="#0b1a1f" /><circle
						cx="42"
						cy="25.5"
						r="2.1"
						fill="#0b1a1f"
					/>
				</g>
			{:else if id === 'owl'}
				<path d="M14 22 L20 10 L26 18 M50 22 L44 10 L38 18" fill="#8c6a4f" />
				<path d="M12 34 Q12 15 32 15 Q52 15 52 34 Q52 54 32 56 Q12 54 12 34 Z" fill="#8c6a4f" />
				<path
					d="M20 46 q3 3 6 0 M29 49 q3 3 6 0 M38 46 q3 3 6 0"
					stroke="#e7d6bf"
					stroke-width="1.6"
					fill="none"
					stroke-linecap="round"
				/>
				<circle cx="23.5" cy="31" r="8.5" fill="#f4ead8" /><circle cx="40.5" cy="31" r="8.5" fill="#f4ead8" />
				<g class="eyes">
					<circle cx="23.5" cy="31" r="4.2" fill="#0b1a1f" /><circle
						cx="40.5"
						cy="31"
						r="4.2"
						fill="#0b1a1f"
					/>
					<circle cx="25" cy="29.5" r="1.3" fill="#fff" /><circle cx="42" cy="29.5" r="1.3" fill="#fff" />
				</g>
				<path d="M29.5 37 L34.5 37 L32 42 Z" fill="#ffb02e" />
			{:else}
				<circle cx="32" cy="34" r="18" fill="#7b8a93" />
			{/if}
		{:else}
			<circle cx="32" cy="32" r="32" fill="#173540" />
			{#if id === 'hoodie-black'}
				<path d="M8 64 Q8 20 32 14 Q56 20 56 64 Z" fill="#1c1f22" />
				<path d="M24 56 L22 64 M40 56 L42 64" stroke="#e9e6de" stroke-width="2" stroke-linecap="round" />
			{/if}
			<rect x="15" y="17" width="34" height="38" rx="16" fill={blob[id] ?? '#4ea8ff'} />
			<path
				d="M19 42 Q32 49 45 42"
				stroke="#0b1a1f"
				stroke-opacity=".18"
				stroke-width="7"
				fill="none"
				stroke-linecap="round"
			/>
			{#if id !== 'glasses-gold'}
				<g class="eyes">
					<ellipse cx="26" cy="34" rx="2.6" ry="3.4" fill="#0b1a1f" /><ellipse
						cx="38"
						cy="34"
						rx="2.6"
						ry="3.4"
						fill="#0b1a1f"
					/>
				</g>
			{/if}
			<path d="M28 43 Q32 46 36 43" stroke="#0b1a1f" stroke-width="2.2" fill="none" stroke-linecap="round" />
			{#if id === 'cap-red'}
				<path d="M15 27 Q15 13 32 13 Q49 13 49 27 Z" fill="#ff5a5f" />
				<path d="M30 27 L58 27 Q58 31 50 31 L30 31 Z" fill="#d93a3f" />
				<circle cx="32" cy="13.5" r="2" fill="#d93a3f" />
			{:else if id === 'glasses-gold'}
				<path
					d="M17 31 h12 v4 q0 5 -6 5 q-6 0 -6 -5 z M35 31 h12 v4 q0 5 -6 5 q-6 0 -6 -5 z"
					fill="#ffc83d"
				/>
				<path
					d="M17 31 h12 v4 q0 5 -6 5 q-6 0 -6 -5 z M35 31 h12 v4 q0 5 -6 5 q-6 0 -6 -5 z"
					fill="#0b1a1f"
					fill-opacity=".55"
				/>
				<path d="M29 32.5 h6" stroke="#ffc83d" stroke-width="2" />
				<path
					d="M19 33 l4 -1.5"
					stroke="#fff"
					stroke-opacity=".7"
					stroke-width="1.4"
					stroke-linecap="round"
				/>
			{:else if id === 'hoodie-black'}
				<path d="M15 30 Q15 17 32 17 Q49 17 49 30 L49 22 Q49 12 32 12 Q15 12 15 22 Z" fill="#1c1f22" />
			{:else if id === 'crown-pixel'}
				<path d="M19 20 V10 h4 v4 h4 v-6 h4 v-0 h2 v6 h4 v-4 h4 v4 h0 v6 Z" fill="#ffd23f" />
				<rect x="19" y="18" width="26" height="4" fill="#e0a800" />
				<rect x="30" y="12" width="4" height="4" fill="#ff5a5f" />
			{:else if id === 'headset-neon'}
				<path
					d="M13 36 V30 Q13 12 32 12 Q51 12 51 30 V36"
					stroke="#d6f33d"
					stroke-width="4"
					fill="none"
					stroke-linecap="round"
				/>
				<rect x="9" y="30" width="8" height="13" rx="3" fill="#d6f33d" />
				<rect x="47" y="30" width="8" height="13" rx="3" fill="#d6f33d" />
				<path
					d="M13 43 Q14 51 24 50"
					stroke="#d6f33d"
					stroke-width="2.2"
					fill="none"
					stroke-linecap="round"
				/>
			{/if}
		{/if}
	</svg>
	{#if badge}
		<span
			class="absolute -right-1 -bottom-1 grid place-items-center rounded-full bg-lure text-ink ring-2 ring-ink"
			style="width:{Math.max(16, size * 0.36)}px;height:{Math.max(16, size * 0.36)}px"
			title={cosmeticLabel(badge)}
		>
			<svg viewBox="0 0 16 16" width="70%" height="70%" aria-label={cosmeticLabel(badge)} role="img">
				{#if badge === 'detectiveHat'}
					<path
						d="M2 11 h12 M4 11 Q4 4 8 4 Q12 4 12 11"
						fill="currentColor"
						stroke="currentColor"
						stroke-width="1.2"
					/>
				{:else if badge === 'goldenLens'}
					<circle cx="7" cy="7" r="4" fill="none" stroke="currentColor" stroke-width="2" /><path
						d="M10 10 l4 4"
						stroke="currentColor"
						stroke-width="2.2"
						stroke-linecap="round"
					/>
				{:else if badge === 'shieldPin'}
					<path
						d="M8 1.5 l5.5 2 v4 c0 3.4 -2.3 6 -5.5 7 c-3.2 -1 -5.5 -3.6 -5.5 -7 v-4 z"
						fill="currentColor"
					/>
				{:else}
					<path
						d="M3 8.5 l3 3 l7 -7"
						fill="none"
						stroke="currentColor"
						stroke-width="2.4"
						stroke-linecap="round"
						stroke-linejoin="round"
					/>
				{/if}
			</svg>
		</span>
	{/if}
</span>

<style>
	.blinky :global(.eyes) {
		transform-box: fill-box;
		transform-origin: center;
		animation: blink 5.5s infinite;
		animation-delay: var(--blink-delay);
	}
	@keyframes blink {
		0%,
		94%,
		100% {
			transform: scaleY(1);
		}
		96.5% {
			transform: scaleY(0.1);
		}
	}
</style>
