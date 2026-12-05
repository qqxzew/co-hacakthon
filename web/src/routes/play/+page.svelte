<!--
  /play: room code entry. A room code isn't a secret, so a plain input (autocomplete off) restricted
  to the code alphabet sits invisibly over six tiles. /play?code=K7M2QX fills it in and goes.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { page } from '$app/state';
	import { PUBLIC_API_URL } from '$app/env/public';
	import { RestError } from '$lib/api/errors';
	import { getRestClient } from '$lib/api/rest-client';
	import { common } from '$lib/i18n/cs/common';
	import { play as t } from '$lib/i18n/cs/play';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	type EntryError = keyof typeof t.entry.errors;
	const ALLOWED = /^[A-HJ-NP-Z2-9]$/;
	const LEN = 6;

	let value = $state('');
	let error = $state<EntryError | null>(null);
	let checking = $state(false);
	let focused = $state(false);
	let wobble = $state(false);
	let input: HTMLInputElement | undefined = $state();

	function clean(raw: string): { code: string; bad: boolean } {
		const chars = [...raw.toUpperCase()].filter((c) => !/[\s-]/.test(c));
		const ok = chars.filter((c) => ALLOWED.test(c));
		return { code: ok.join('').slice(0, LEN), bad: ok.length !== chars.length };
	}

	function onInput(e: Event & { currentTarget: HTMLInputElement }) {
		const { code, bad } = clean(e.currentTarget.value);
		e.currentTarget.value = code;
		value = code;
		if (bad) {
			error = 'badChar';
			shakeIt();
		} else if (error === 'badChar' || code.length < LEN) error = null;
		if (code.length === LEN) void check();
	}

	async function check() {
		if (value.length !== LEN || checking) return;
		checking = true;
		error = null;
		try {
			const rest = await getRestClient(fetch, PUBLIC_API_URL);
			const room = await rest.getRoom(value);
			if (room.phase === 'ended') error = 'ended';
			else {
				// Not accepting new players? A returning player (known sessionId) can still resume, so let Join decide.
				await goto(`/play/${value}`);
				return;
			}
		} catch (e) {
			error = e instanceof RestError && e.status === 404 ? 'notFound' : 'network';
		} finally {
			checking = false;
		}
		shakeIt();
		// The input stays readonly (not disabled) while checking, so it keeps focus and the phone
		// keyboard stays up for the retry. Put the caret back in case something else took focus.
		input?.focus();
	}

	function shakeIt() {
		wobble = false;
		requestAnimationFrame(() => (wobble = true));
	}

	onMount(() => {
		const pre = page.url.searchParams.get('code');
		if (pre) {
			const { code } = clean(pre);
			value = code;
			if (input) input.value = code;
			if (code.length === LEN) void check();
		}
		if (!pre && window.matchMedia('(pointer: fine)').matches) input?.focus();
	});
</script>

<svelte:head><title>{common.brand} · {t.entry.title}</title></svelte:head>

<main class="flex flex-1 flex-col px-5 pt-[max(1.25rem,env(safe-area-inset-top))]">
	<header class="flex items-center justify-between lg:hidden">
		<Logo short class="text-xl" />
	</header>

	<section class="relative mt-[12vh] lg:mt-16">
		<!-- a line with a hook hangs into the headline -->
		<svg class="line" viewBox="0 0 40 200" aria-hidden="true">
			<path d="M20 0 V150" stroke="currentColor" stroke-width="1.5" />
			<path
				d="M20 150 v18 a9 9 0 0 1 -18 0 v-5 l5 4"
				stroke="var(--color-lure)"
				stroke-width="3"
				fill="none"
				stroke-linecap="round"
				stroke-linejoin="round"
			/>
		</svg>

		<h1 class="max-w-[11ch] text-[2.9rem] leading-[0.95] font-black wide">{t.entry.title}</h1>

		<label class="tiles mt-9" class:animate-wobble={wobble} onanimationend={() => (wobble = false)}>
			<span class="sr-only">{t.entry.ariaInput}</span>
			<input
				bind:this={input}
				class="ghost"
				type="text"
				inputmode="text"
				autocomplete="off"
				autocapitalize="characters"
				spellcheck="false"
				enterkeyhint="go"
				maxlength={LEN + 2}
				aria-invalid={error ? 'true' : undefined}
				aria-describedby="code-help"
				readonly={checking}
				aria-busy={checking}
				oninput={onInput}
				onfocus={() => (focused = true)}
				onblur={() => (focused = false)}
				onkeydown={(e) => e.key === 'Enter' && check()}
			/>
			{#each { length: LEN } as _, i (i)}
				{@const ch = value[i] ?? ''}
				<span
					class="tile num"
					class:filled={!!ch}
					class:active={focused && i === Math.min(value.length, LEN - 1) && !checking}
					class:gap={i === 3}
					class:bad={!!error && error !== 'badChar'}
					aria-hidden="true"
				>
					{ch}
				</span>
			{/each}
		</label>

		<p id="code-help" class="mt-4 min-h-[3rem] text-[15px] leading-snug" aria-live="polite">
			{#if error}
				<span class="font-semibold text-alarm">{t.entry.errors[error]}</span>
			{:else}
				<span class="text-mute">{t.entry.hint}</span>
			{/if}
		</p>
	</section>

	<div class="sticky bottom-0 mt-auto -mx-5 px-5 pt-6 pb-[max(1.25rem,env(safe-area-inset-bottom))] bar">
		<button
			type="button"
			class="btn btn-lg w-full"
			disabled={value.length !== LEN || checking}
			onclick={check}
		>
			{#if checking}
				<span class="spinner" aria-hidden="true"></span>{t.entry.checking}
			{:else}
				{t.entry.go} <Icon name="arrow-right" />
			{/if}
		</button>
	</div>
</main>

<style>
	/* The hook hangs beside the heading and ends above the code tiles. */
	.line {
		position: absolute;
		right: 0.5rem;
		top: -14vh;
		width: 2.5rem;
		height: calc(14vh + 4.2rem);
		color: color-mix(in oklab, var(--color-bone) 35%, transparent);
		transform-origin: 50% 0;
		animation: sway 5s ease-in-out infinite;
		pointer-events: none;
	}
	@media (min-width: 1024px) {
		.line {
			top: -4rem;
			height: 8.4rem;
		}
	}
	@keyframes sway {
		0%,
		100% {
			transform: rotate(-2.5deg);
		}
		50% {
			transform: rotate(2.5deg);
		}
	}
	.tiles {
		position: relative;
		display: flex;
		gap: 0.4rem;
		cursor: text;
	}
	.ghost {
		position: absolute;
		inset: 0;
		width: 100%;
		opacity: 0;
		font-size: 16px; /* no iOS zoom */
		caret-color: transparent;
		color: transparent;
		background: transparent;
		border: 0;
		z-index: 1;
	}
	.tile {
		display: grid;
		place-items: center;
		flex: 1 1 0;
		max-width: 3.5rem;
		height: 4.1rem;
		border-radius: 0.9rem;
		background: var(--color-ink-2);
		box-shadow: inset 0 0 0 2px var(--color-line);
		font-size: 1.9rem;
		font-weight: 900;
		font-stretch: 125%;
		color: var(--color-bone);
		transition:
			box-shadow 0.15s,
			transform 0.15s var(--ease-spring),
			background 0.15s;
	}
	.tile.gap {
		margin-left: 0.55rem;
	}
	.tile.filled {
		background: var(--color-ink-3);
		box-shadow: inset 0 0 0 2px var(--color-ink-4);
		animation: pop 0.22s var(--ease-spring);
	}
	.tile.active {
		box-shadow: inset 0 0 0 2.5px var(--color-lure);
	}
	.tile.active:not(.filled)::after {
		content: '';
		width: 2px;
		height: 1.8rem;
		background: var(--color-lure);
		animation: caret 1s steps(1) infinite;
	}
	.tile.bad {
		box-shadow: inset 0 0 0 2px var(--color-alarm);
	}
	@keyframes pop {
		from {
			transform: scale(0.86);
		}
	}
	@keyframes caret {
		50% {
			opacity: 0;
		}
	}
	.bar {
		background: linear-gradient(to top, var(--color-ink) 70%, transparent);
	}
	.spinner {
		width: 1.1rem;
		height: 1.1rem;
		border-radius: 50%;
		border: 2.5px solid currentColor;
		border-right-color: transparent;
		animation: spin 0.7s linear infinite;
	}
</style>
