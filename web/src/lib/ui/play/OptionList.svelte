<!--
  Answer options (liveChat replies, team/bet choices, domain URLs). After the round, `correctId`
  marks the right one and `mineId` the player's pick.
-->
<script lang="ts">
	import type { Id, Option } from '$lib/api/types';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import { glue } from './probes/text';

	interface Props {
		options: Option[];
		variant?: 'chat' | 'card' | 'url';
		selected?: Id | null;
		correctId?: Id | null;
		mineId?: Id | null;
		disabled?: boolean;
		fog?: boolean;
		unfogged?: Id[];
		onPick?: (id: Id) => void;
		onUnfog?: (id: Id) => void;
	}
	let {
		options,
		variant = 'card',
		selected = null,
		correctId = null,
		mineId = null,
		disabled = false,
		fog = false,
		unfogged = [],
		onPick,
		onUnfog
	}: Props = $props();

	const reveal = $derived(correctId !== null);
	const letters = ['A', 'B', 'C', 'D', 'E'];
</script>

<ul class="list list-{variant}" class:reveal>
	{#each options as o, i (o.optionId)}
		{@const fogged = fog && !reveal && !unfogged.includes(o.optionId)}
		{@const isSel = selected === o.optionId}
		{@const isRight = reveal && correctId === o.optionId}
		{@const isMine = reveal && mineId === o.optionId}
		<li>
			<button
				type="button"
				class="opt"
				class:sel={isSel}
				class:right={isRight}
				class:wrong={isMine && !isRight}
				class:dim={reveal && !isRight && !isMine}
				aria-pressed={isSel}
				disabled={reveal || disabled}
				onclick={() => (fogged ? onUnfog?.(o.optionId) : onPick?.(o.optionId))}
			>
				{#if variant === 'url'}
					<Icon name="lock" size={16} class="opacity-60" />
				{:else if variant === 'card'}
					<span class="letter num" aria-hidden="true">{letters[i]}</span>
				{/if}
				<span class="text" class:fogged>{variant === 'url' ? o.text : glue(o.text)}</span>
				{#if isRight}
					<span class="tag tag-right">{t.result.right}</span>
				{:else if isMine}
					<span class="tag tag-mine">{t.result.yours}</span>
				{:else if isSel}
					<Icon name="check" size={20} stroke={3} />
				{/if}
			</button>
		</li>
	{/each}
</ul>

<style>
	.list {
		display: flex;
		flex-direction: column;
		gap: 0.55rem;
	}
	.opt {
		display: flex;
		align-items: center;
		gap: 0.75rem;
		width: 100%;
		min-height: 3.4rem;
		padding: 0.75rem 0.95rem;
		border-radius: 1.1rem;
		text-align: left;
		background: var(--color-ink-2);
		box-shadow:
			inset 0 0 0 2px var(--color-line),
			0 4px 0 0 color-mix(in oklab, var(--color-ink) 60%, black);
		font-weight: 650;
		line-height: 1.25;
		transition:
			transform 0.08s,
			box-shadow 0.15s,
			background 0.15s;
		-webkit-tap-highlight-color: transparent;
	}
	.opt:active:not(:disabled) {
		transform: translateY(3px);
		box-shadow: inset 0 0 0 2px var(--color-line);
	}
	.opt:disabled:not(.right):not(.wrong):not(.sel) {
		opacity: 0.6;
	}
	.text {
		flex: 1;
		transition: filter 0.3s;
	}
	.text.fogged {
		filter: blur(0.35em);
		user-select: none;
	}
	.letter {
		display: grid;
		place-items: center;
		flex-shrink: 0;
		width: 1.9rem;
		height: 1.9rem;
		border-radius: 0.6rem;
		background: var(--color-ink-3);
		font-weight: 900;
		font-size: 0.85rem;
		color: var(--k, var(--color-lure));
	}
	.opt.sel {
		background: var(--k, var(--color-lure));
		color: var(--color-ink);
		box-shadow: 0 4px 0 0 color-mix(in oklab, var(--k, var(--color-lure)) 55%, black);
	}
	.opt.sel .letter {
		background: var(--color-ink);
	}
	/* chat quick replies: bubbles aligned right, like the reply you'd send */
	.list-chat .opt {
		margin-left: auto;
		width: auto;
		max-width: 92%;
		border-radius: 1.3rem 1.3rem 0.4rem 1.3rem;
		font-family: var(--font-phone);
		font-weight: 500;
		font-size: 15px;
	}
	.list-url .opt {
		font-family: var(--font-mono);
		font-size: 0.95rem;
		font-weight: 600;
		letter-spacing: -0.01em;
		background: var(--color-bone);
		color: var(--color-ink);
		box-shadow: 0 4px 0 0 color-mix(in oklab, var(--color-bone) 50%, black);
	}
	.list-url .opt.sel {
		background: var(--k, var(--color-sky));
	}
	/* After the round: the right one is solid ok, your wrong pick keeps its text with an alarm outline
	   and a strike, the rest step back on ink-3. Nothing turns into a grey "disabled" slab. */
	.list.reveal .opt {
		background: var(--color-ink-3);
		color: var(--color-bone);
		box-shadow: none;
		opacity: 1;
	}
	.list.reveal .opt.dim {
		opacity: 0.6;
	}
	.list.reveal .opt.right {
		background: var(--color-ok);
		color: var(--color-ink);
		box-shadow: 0 4px 0 0 var(--color-ok-deep);
	}
	.list.reveal .opt.wrong {
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2.5px var(--color-alarm);
	}
	.list.reveal .opt.wrong .text {
		text-decoration: line-through;
		text-decoration-color: var(--color-alarm);
		text-decoration-thickness: 2px;
	}
	.list.reveal .opt.wrong .tag-mine {
		background: var(--color-alarm);
		color: var(--color-ink);
	}
	.tag {
		flex-shrink: 0;
		padding: 0.15rem 0.5rem;
		border-radius: 0.45rem;
		font-size: 0.7rem;
		font-weight: 800;
		letter-spacing: 0.08em;
		text-transform: uppercase;
		background: var(--color-ink);
		color: var(--color-bone);
	}
</style>
