<!--
  Join flow: nick → avatar → worlds → rule. The "Nahrát vlastní fotku" tile is the photoUpload probe:
  it never opens a file picker and never reads a file. The click goes to the server
  (SetAvatar {kind:'photo'}), we fake ~1 s of uploading and show the default skin it returns.
-->
<script lang="ts">
	import type { World } from '$lib/api/types';
	import { animals, skins } from '$lib/content/catalog';
	import type { Onboarding, PlayerGame } from '$lib/game/player.svelte';
	import { sound } from '$lib/game/sound';
	import { common } from '$lib/i18n/cs/common';
	import { play as t } from '$lib/i18n/cs/play';
	import Avatar from '$lib/ui/Avatar.svelte';
	import Icon from '$lib/ui/Icon.svelte';
	import { worldColor } from './kinds';
	import { glue } from './probes/text';

	let { game }: { game: PlayerGame } = $props();

	const STEPS: Onboarding[] = ['nick', 'avatar', 'worlds', 'rules'];
	const ALL_WORLDS = Object.keys(common.worlds) as World[];
	const pickSkins = skins.filter((s) => !s.default);

	const step = $derived(game.onboarding);
	const stepIndex = $derived(Math.max(0, STEPS.indexOf(step)));

	let rerolling = $state(false);
	let uploading = $state(false);
	let uploadNote = $state(false);
	let savingAvatar = $state<string | null>(null);
	// svelte-ignore state_referenced_locally
	let picked = $state<World[]>(game.worlds.length ? [...game.worlds] : []);
	let savingWorlds = $state(false);

	const rules = $derived(game.rules || t.onboarding.rules.fallback);
	const ruleLines = $derived(rules.match(/[^.!?]+[.!?]+/g)?.map((s) => s.trim()) ?? [rules]);

	function go(s: Onboarding) {
		game.setOnboarding(s);
		sound.play('whoosh');
	}

	async function reroll() {
		if (rerolling || game.rerollsLeft <= 0) return;
		rerolling = true;
		await game.rerollNick();
		rerolling = false;
	}

	async function pick(kind: 'skin' | 'animal', id: string) {
		if (savingAvatar || uploading) return;
		savingAvatar = `${kind}:${id}`;
		uploadNote = false;
		await game.setAvatar({ kind, id });
		savingAvatar = null;
		sound.play('tap');
	}

	async function photo() {
		if (uploading) return;
		uploading = true;
		uploadNote = false;
		const [avatar] = await Promise.all([
			game.setAvatar({ kind: 'photo' }),
			new Promise((r) => setTimeout(r, 1100))
		]);
		uploading = false;
		if (avatar) {
			uploadNote = true;
			sound.play('wrong');
		}
	}

	function toggleWorld(w: World) {
		picked = picked.includes(w) ? picked.filter((x) => x !== w) : [...picked, w];
		sound.play('tap');
	}

	async function saveWorlds() {
		if (!picked.length || savingWorlds) return;
		savingWorlds = true;
		const ok = await game.setWorlds(picked);
		savingWorlds = false;
		if (ok) go('rules');
	}

	const isMine = (kind: string, id: string) =>
		!!game.me && game.me.avatar.kind === kind && game.me.avatar.id === id;
</script>

<section class="flex flex-1 flex-col">
	<header class="flex items-center gap-3 px-4 pt-[max(0.85rem,env(safe-area-inset-top))]">
		<!-- Step 1 has no way back, so the progress bar takes the full width there. -->
		{#if stepIndex > 0}
			<button
				type="button"
				class="grid size-11 shrink-0 place-items-center rounded-xl text-mute active:bg-ink-2"
				aria-label={t.onboarding.back}
				onclick={() => go(STEPS[stepIndex - 1])}
			>
				<Icon name="arrow-left" />
			</button>
		{/if}
		<ol
			class="flex h-11 flex-1 items-center gap-1.5"
			aria-label={t.onboarding.stepOf(stepIndex + 1, STEPS.length)}
		>
			{#each t.onboarding.steps as label, i (label)}
				<li class="seg" class:done={i < stepIndex} class:now={i === stepIndex}>
					<span class="sr-only">{label}</span>
				</li>
			{/each}
		</ol>
		<span class="w-9 shrink-0 text-right text-sm font-bold text-mute num" aria-hidden="true">
			{stepIndex + 1}/{STEPS.length}
		</span>
	</header>

	{#key step}
		<div class="flex flex-1 flex-col animate-rise">
			{#if step === 'nick'}
				<div class="flex flex-1 flex-col items-center justify-center px-6 text-center">
					{#if game.me}
						<div class="bob"><Avatar avatar={game.me.avatar} size={132} title={game.me.nick} /></div>
						<p class="eyebrow mt-8 text-lure">{t.onboarding.nick.eyebrow}</p>
						{#key game.me.nick}
							<h1 class="nick mt-2 animate-rise">{game.me.nick}</h1>
						{/key}
					{/if}
					<button
						type="button"
						class="btn btn-ghost btn-sm mt-7"
						disabled={rerolling || game.rerollsLeft <= 0}
						onclick={reroll}
					>
						<span class:spin={rerolling}><Icon name="refresh" size={20} /></span>
						{t.onboarding.nick.reroll}
						<span class="rounded-md bg-ink px-1.5 py-0.5 text-xs text-mute num">
							{t.onboarding.nick.rerollsLeft(game.rerollsLeft)}
						</span>
					</button>
				</div>
				<div class="bottom">
					<button type="button" class="btn btn-lg w-full" onclick={() => go('avatar')}>
						{t.onboarding.nick.next}
						<Icon name="arrow-right" />
					</button>
				</div>
			{:else if step === 'avatar'}
				<div class="px-5 pt-4">
					<div class="flex items-center gap-4">
						{#if game.me}
							<div class="relative">
								{#key `${game.me.avatar.kind}:${game.me.avatar.id}`}
									<div class="animate-rise"><Avatar avatar={game.me.avatar} size={84} /></div>
								{/key}
								{#if uploading}<span class="ring-spin" aria-hidden="true"></span>{/if}
							</div>
							<div class="min-w-0">
								<p class="eyebrow text-lure">{t.onboarding.avatar.eyebrow}</p>
								<p class="mt-1 truncate text-2xl font-black semiwide">{game.me.nick}</p>
							</div>
						{/if}
					</div>
					<p class="mt-3 min-h-[2.75rem] text-sm leading-snug" aria-live="polite">
						{#if uploading}
							<span class="text-sky">{t.onboarding.avatar.uploading}</span>
						{:else if uploadNote}
							<span class="text-blaze">{t.onboarding.avatar.uploadFailed}</span>
						{/if}
					</p>
				</div>

				<div class="flex-1 px-5 pb-4">
					<div class="grid grid-cols-4 gap-2.5">
						{#if game.photoTile}
							<button
								type="button"
								class="tile photo col-span-2"
								class:busy={uploading}
								disabled={uploading}
								onclick={photo}
							>
								<span class="photo-icon"><Icon name="upload" size={26} /></span>
								<span class="text-left text-[13px] leading-tight font-bold">{t.onboarding.avatar.photo}</span>
								{#if uploading}<span class="upload-bar" aria-hidden="true"><i></i></span>{/if}
							</button>
						{/if}
						{#each pickSkins as s (s.id)}
							<button
								type="button"
								class="tile"
								class:on={isMine('skin', s.id)}
								aria-pressed={isMine('skin', s.id)}
								aria-label={s.label}
								disabled={uploading}
								onclick={() => pick('skin', s.id)}
							>
								<Avatar avatar={{ kind: 'skin', id: s.id }} size={56} blink={false} title={s.label} />
							</button>
						{/each}
						{#each animals as a (a.id)}
							<button
								type="button"
								class="tile"
								class:on={isMine('animal', a.id)}
								aria-pressed={isMine('animal', a.id)}
								aria-label={a.label}
								disabled={uploading}
								onclick={() => pick('animal', a.id)}
							>
								<Avatar avatar={{ kind: 'animal', id: a.id }} size={56} blink={false} title={a.label} />
							</button>
						{/each}
					</div>
				</div>
				<div class="bottom">
					<button type="button" class="btn btn-lg w-full" disabled={uploading} onclick={() => go('worlds')}>
						{t.onboarding.avatar.next}
						<Icon name="arrow-right" />
					</button>
				</div>
			{:else if step === 'worlds'}
				<div class="px-5 pt-6">
					<h1 class="text-[2rem] leading-none font-black wide">{t.onboarding.worlds.title}</h1>
					<p class="mt-2 text-sm text-mute">{t.onboarding.worlds.hint}</p>
				</div>
				<div class="grid flex-1 grid-cols-2 content-start gap-2.5 px-5 pt-6 pb-4">
					{#each ALL_WORLDS as w, i (w)}
						{@const on = picked.includes(w)}
						<button
							type="button"
							class="world"
							class:on
							class:tall={i === 0 || i === 3}
							style="--w:{worldColor[w]}"
							aria-pressed={on}
							onclick={() => toggleWorld(w)}
						>
							<span class="check" aria-hidden="true">
								{#if on}<Icon name="check" size={16} stroke={3} />{/if}
							</span>
							<span class="block text-[1.15rem] leading-tight font-black semiwide">
								{glue(common.worlds[w])}
							</span>
							<span class="mt-1 block text-[13px] leading-snug opacity-75">{glue(common.worldHints[w])}</span>
						</button>
					{/each}
				</div>
				<div class="bottom">
					<button
						type="button"
						class="btn btn-lg w-full"
						disabled={!picked.length || savingWorlds}
						onclick={saveWorlds}
					>
						{t.onboarding.worlds.next}
						{#if picked.length}<span class="text-sm opacity-70 num">
								· {t.onboarding.worlds.picked(picked.length)}
							</span>{/if}
						<Icon name="arrow-right" />
					</button>
				</div>
			{:else}
				<div class="flex flex-1 flex-col justify-center px-6">
					<p class="eyebrow text-blaze">{t.onboarding.rules.eyebrow}</p>
					<h1 class="rule-1 mt-4">{ruleLines[0]}</h1>
					{#each ruleLines.slice(1) as line, i (i)}
						<p class="rule-n" style="animation-delay:{0.25 + i * 0.25}s">{line}</p>
					{/each}
				</div>
				<div class="bottom">
					<button
						type="button"
						class="btn btn-lg btn-blaze w-full"
						onclick={() => {
							game.setOnboarding('done');
							sound.play('start');
						}}
					>
						{t.onboarding.rules.go}
						<Icon name="arrow-right" />
					</button>
				</div>
			{/if}
		</div>
	{/key}
</section>

<style>
	.seg {
		flex: 1;
		height: 0.38rem;
		border-radius: 999px;
		background: var(--color-ink-3);
		transition: background 0.25s;
	}
	.seg.done {
		background: var(--color-lure);
	}
	.seg.now {
		background: linear-gradient(90deg, var(--color-lure) 50%, var(--color-ink-3) 50%);
	}
	.bottom {
		position: sticky;
		bottom: 0;
		padding: 1rem 1.25rem max(1.25rem, env(safe-area-inset-bottom));
		background: linear-gradient(to top, var(--color-ink) 72%, transparent);
	}
	.nick {
		font-size: clamp(2.2rem, 11vw, 3rem);
		line-height: 0.95;
		font-weight: 900;
		font-stretch: 125%;
		max-width: 12ch;
		overflow-wrap: anywhere;
	}
	.bob {
		animation: bob 3.2s ease-in-out infinite;
	}
	@keyframes bob {
		50% {
			transform: translateY(-8px) rotate(-2deg);
		}
	}
	.spin {
		display: inline-flex;
		animation: spin 0.6s linear infinite;
	}
	.tile {
		position: relative;
		display: grid;
		place-items: center;
		aspect-ratio: 1;
		border-radius: 1.1rem;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px var(--color-line);
		transition:
			box-shadow 0.15s,
			transform 0.15s var(--ease-spring);
		-webkit-tap-highlight-color: transparent;
	}
	.tile:active:not(:disabled) {
		transform: scale(0.94);
	}
	.tile.on {
		background: var(--color-ink-3);
		box-shadow:
			inset 0 0 0 3px var(--color-lure),
			0 6px 18px -8px color-mix(in oklab, var(--color-lure) 60%, transparent);
	}
	.tile.photo {
		aspect-ratio: auto;
		grid-template-columns: auto 1fr;
		gap: 0.6rem;
		padding: 0.75rem;
		background: color-mix(in oklab, var(--color-pop) 14%, var(--color-ink-2));
		box-shadow: inset 0 0 0 2px color-mix(in oklab, var(--color-pop) 55%, transparent);
		color: var(--color-bone);
		overflow: hidden;
	}
	.photo-icon {
		display: grid;
		place-items: center;
		width: 2.75rem;
		height: 2.75rem;
		border-radius: 0.8rem;
		background: var(--color-pop);
		color: var(--color-ink);
	}
	.upload-bar {
		position: absolute;
		inset: auto 0.75rem 0.5rem 0.75rem;
		height: 0.25rem;
		border-radius: 999px;
		background: color-mix(in oklab, var(--color-bone) 20%, transparent);
		overflow: hidden;
	}
	.upload-bar i {
		display: block;
		height: 100%;
		background: var(--color-pop);
		animation: fill 1.1s var(--ease-out-quint) forwards;
	}
	@keyframes fill {
		from {
			width: 0;
		}
		to {
			width: 86%;
		}
	}
	.ring-spin {
		position: absolute;
		inset: -6px;
		border-radius: 50%;
		border: 3px solid var(--color-pop);
		border-right-color: transparent;
		animation: spin 0.8s linear infinite;
	}
	.world {
		position: relative;
		min-height: 6.2rem;
		padding: 0.9rem 0.9rem 0.85rem;
		border-radius: 1.2rem;
		text-align: left;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px var(--color-line);
		transition:
			background 0.18s,
			box-shadow 0.18s,
			transform 0.15s var(--ease-spring);
		-webkit-tap-highlight-color: transparent;
	}
	.world.tall {
		min-height: 7.6rem;
	}
	.world:active {
		transform: scale(0.97);
	}
	.world.on {
		background: var(--w);
		color: var(--color-ink);
		box-shadow: 0 5px 0 0 color-mix(in oklab, var(--w) 55%, black);
	}
	.check {
		position: absolute;
		top: 0.7rem;
		right: 0.7rem;
		display: grid;
		place-items: center;
		width: 1.5rem;
		height: 1.5rem;
		border-radius: 50%;
		box-shadow: inset 0 0 0 2px currentColor;
		opacity: 0.6;
	}
	.world.on .check {
		background: var(--color-ink);
		color: var(--w);
		box-shadow: none;
		opacity: 1;
	}
	.rule-1 {
		font-size: clamp(3rem, 15vw, 4.2rem);
		line-height: 0.92;
		font-weight: 900;
		font-stretch: 125%;
		color: var(--color-blaze);
	}
	.rule-n {
		margin-top: 1rem;
		font-size: 1.45rem;
		line-height: 1.2;
		font-weight: 700;
		max-width: 20ch;
		animation: rise 0.5s var(--ease-out-quint) both;
	}
</style>
