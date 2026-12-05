<!-- Slim bar for the between-round screens: you, your score, sound. `identity={false}` hides you when the
     screen itself shows your avatar and nick (lobby, getReady). -->
<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { PlayerGame } from '$lib/game/player.svelte';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import MuteButton from './MuteButton.svelte';

	let {
		game,
		score = true,
		identity = true,
		right
	}: { game: PlayerGame; score?: boolean; identity?: boolean; right?: Snippet } = $props();
</script>

<header class="flex items-center gap-3 px-4 pt-[max(0.85rem,env(safe-area-inset-top))] pb-2">
	{#if game.me && identity}
		<Avatar avatar={game.me.avatar} cosmetics={game.me.cosmetics} size={36} title={game.me.nick} />
		<span class="min-w-0 flex-1">
			<span class="block truncate text-[15px] leading-tight font-bold">{game.me.nick}</span>
			{#if game.isTeacher}
				<span class="eyebrow text-sky">{t.teacherBadge}</span>
			{/if}
		</span>
	{:else}
		<span class="flex-1">
			{#if game.isTeacher}<span class="eyebrow text-sky">{t.teacherBadge}</span>{/if}
		</span>
	{/if}
	{@render right?.()}
	{#if score && game.phase === 'quiz'}
		<span class="score num" aria-label={t.result.points(game.score)}>
			<Icon name="coin" size={18} />{game.score.toLocaleString('cs-CZ')}
		</span>
	{/if}
	<MuteButton {game} />
</header>

<style>
	.score {
		display: inline-flex;
		align-items: center;
		gap: 0.35rem;
		padding: 0.35rem 0.75rem 0.35rem 0.55rem;
		border-radius: 999px;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 1.5px var(--color-line);
		color: var(--color-team-yellow);
		font-weight: 800;
		font-size: 0.95rem;
	}
	.score :global(svg) {
		color: var(--color-team-yellow);
	}
</style>
