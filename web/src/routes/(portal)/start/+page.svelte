<script lang="ts">
	import { goto } from '$app/navigation';
	import { PUBLIC_API_URL } from '$app/env/public';
	import { RestError } from '$lib/api/errors';
	import { getRestClient } from '$lib/api/rest-client';
	import { hostToken, teacherToken } from '$lib/game/session';
	import { portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';

	const t = portal.start;

	let grade = $state<7 | 8 | 9>(8);
	let quizMinutes = $state(20);
	let trapsEnabled = $state(true);
	let sound = $state(true);
	let dpaAccepted = $state(false);
	let busy = $state(false);
	let error = $state<string | null>(null);
	let dpaError = $state(false);

	const plan = $derived([
		{ k: 'lobby', min: 3 },
		{ k: 'video', min: 2 },
		{ k: 'quiz', min: quizMinutes },
		{ k: 'reveal', min: 8 },
		{ k: 'warm', min: 5 },
		{ k: 'buffer', min: Math.max(0, 45 - 18 - quizMinutes) }
	] as const);

	async function submit(e: SubmitEvent) {
		e.preventDefault();
		error = null;
		dpaError = !dpaAccepted;
		if (!dpaAccepted) return;
		busy = true;
		try {
			const rest = await getRestClient(fetch, PUBLIC_API_URL);
			const room = await rest.createRoom({ grade, quizMinutes, trapsEnabled, sound, dpaAccepted });
			hostToken.set(room.code, room.hostToken);
			teacherToken.set(room.code, room.teacherToken);
			await goto(`/host/${room.code}`);
		} catch (err) {
			if (err instanceof RestError) {
				if (err.code === 'dpaRequired') dpaError = true;
				else error = err.status === 400 ? t.errors.invalid : t.errors.unknown;
			} else error = t.errors.network;
			busy = false;
		}
	}
</script>

<svelte:head>
	<title>{t.title}</title>
	<meta name="robots" content="noindex" />
</svelte:head>

<section class="mx-auto max-w-7xl px-5 pt-10 pb-10 md:px-8 md:pt-16">
	<p class="eyebrow text-print-3">{t.eyebrow}</p>
	<h1 class="mt-4 max-w-3xl font-serif text-[2.5rem] leading-[1.05] font-medium md:text-6xl">{t.h1}</h1>
	<p class="mt-5 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{t.lead}</p>
</section>

<form class="mx-auto grid max-w-7xl gap-12 px-5 md:px-8 lg:grid-cols-12" onsubmit={submit} novalidate>
	<div class="space-y-12 lg:col-span-7">
		<!-- Grade -->
		<fieldset>
			<legend class="eyebrow text-print-3">{t.grade.label}</legend>
			<div class="mt-4 grid grid-cols-3 gap-3">
				{#each t.grade.options as g (g)}
					<label
						class="tile relative flex min-h-24 cursor-pointer flex-col justify-end rounded-md border-2 border-print p-4 transition-transform has-[:checked]:bg-print has-[:checked]:text-paper has-[:focus-visible]:outline-3 has-[:focus-visible]:outline-signal"
					>
						<input class="sr-only" type="radio" name="grade" value={g} bind:group={grade} />
						<span class="wide num text-5xl leading-none font-black">{g}</span>
						<span class="mt-1 text-sm font-semibold opacity-80">třída</span>
					</label>
				{/each}
			</div>
		</fieldset>

		<!-- Quiz length + live 45-minute plan -->
		<fieldset>
			<div class="flex items-baseline justify-between gap-4">
				<legend class="eyebrow text-print-3">{t.minutes.label}</legend>
				<p class="num font-mono text-sm text-print-3" aria-hidden="true">10–25 {t.minutes.unit}</p>
			</div>
			<div class="mt-3 flex items-end gap-5">
				<output for="minutes" class="wide num w-28 text-6xl leading-none font-black">{quizMinutes}</output>
				<span class="pb-1 font-mono">{t.minutes.unit}</span>
			</div>
			<input
				id="minutes"
				class="range mt-5 w-full"
				type="range"
				min="10"
				max="25"
				step="1"
				bind:value={quizMinutes}
				aria-label={t.minutes.label}
			/>
			<div
				class="mt-6 flex h-11 overflow-hidden rounded-md border-2 border-print text-xs font-bold"
				aria-hidden="true"
			>
				{#each plan as p, i (p.k)}
					{#if p.min > 0}
						<div
							class="flex items-center overflow-hidden border-print px-1.5 whitespace-nowrap transition-[width] duration-300"
							class:border-l-2={i > 0}
							class:bg-print={p.k === 'quiz'}
							class:text-lure={p.k === 'quiz'}
							class:bg-mark={p.k === 'reveal'}
							style="width: {(p.min / 45) * 100}%"
							title="{t.plan[p.k]} · {p.min} min"
						>
							{p.min >= 5 ? `${t.plan[p.k]} ${p.min}′` : ''}
						</div>
					{/if}
				{/each}
			</div>
			<p class="mt-3 max-w-[60ch] text-[15px] text-print-2">{t.minutes.hint}</p>
		</fieldset>

		<!-- Toggles -->
		<div class="grid gap-8 sm:grid-cols-2">
			<fieldset>
				<legend class="eyebrow text-print-3">{t.traps.label}</legend>
				<label class="mt-4 flex min-h-12 cursor-pointer items-center gap-4">
					<input type="checkbox" class="switch" bind:checked={trapsEnabled} />
					<span class="text-lg font-semibold">{trapsEnabled ? t.traps.on : t.traps.off}</span>
				</label>
				<p class="mt-2 text-[15px] leading-snug text-print-2">
					{trapsEnabled ? t.traps.hintOn : t.traps.hintOff}
				</p>
			</fieldset>
			<fieldset>
				<legend class="eyebrow text-print-3">{t.sound.label}</legend>
				<label class="mt-4 flex min-h-12 cursor-pointer items-center gap-4">
					<input type="checkbox" class="switch" bind:checked={sound} />
					<span class="text-lg font-semibold">{sound ? t.sound.on : t.sound.off}</span>
				</label>
			</fieldset>
		</div>

		<!-- DPA -->
		<div class="rounded-md border-2 p-5 {dpaError ? 'border-signal bg-signal/5' : 'border-rule'}">
			<label class="flex cursor-pointer items-start gap-4">
				<input
					type="checkbox"
					class="box mt-0.5"
					bind:checked={dpaAccepted}
					onchange={() => (dpaError = false)}
					aria-describedby="dpa-detail"
					aria-invalid={dpaError}
				/>
				<span>
					<span class="block font-semibold">{t.dpa.label}</span>
					<span id="dpa-detail" class="mt-1 block text-[15px] leading-snug text-print-2">
						{t.dpa.detail} <a class="plink" href="/pro-skoly#zpracovani">{t.dpa.link}</a>
					</span>
				</span>
			</label>
			{#if dpaError}
				<p class="mt-3 flex items-center gap-2 text-sm font-semibold text-signal" role="alert">
					<Icon name="cross" size={16} />{t.dpa.required}
				</p>
			{/if}
		</div>

		{#if error}
			<p class="rounded-md bg-print px-4 py-3 text-paper" role="alert">{error}</p>
		{/if}

		<button type="submit" class="pbtn w-full justify-center py-4 text-lg sm:w-auto" disabled={busy}>
			{busy ? t.submitting : t.submit}
			{#if !busy}<Icon name="arrow-right" />{/if}
		</button>
	</div>

	<aside class="lg:col-span-4 lg:col-start-9">
		<div class="lg:sticky lg:top-28">
			<div class="rounded-md bg-print p-6 text-paper">
				<p class="eyebrow text-paper/50">{t.summary}</p>
				<dl class="mt-4 space-y-2.5 text-[15px]">
					<div class="flex justify-between gap-4 border-b border-paper/15 pb-2.5">
						<dt class="text-paper/60">{t.grade.label}</dt>
						<dd class="font-semibold">{grade}{t.grade.suffix}</dd>
					</div>
					<div class="flex justify-between gap-4 border-b border-paper/15 pb-2.5">
						<dt class="text-paper/60">{t.minutes.label}</dt>
						<dd class="num font-semibold">{quizMinutes} {t.minutes.unit}</dd>
					</div>
					<div class="flex justify-between gap-4 border-b border-paper/15 pb-2.5">
						<dt class="text-paper/60">{t.traps.label}</dt>
						<dd class="font-semibold" class:text-mark={trapsEnabled}>
							{trapsEnabled ? t.traps.on : t.traps.off}
						</dd>
					</div>
					<div class="flex justify-between gap-4">
						<dt class="text-paper/60">{t.sound.label}</dt>
						<dd class="font-semibold">{sound ? t.sound.on : t.sound.off}</dd>
					</div>
				</dl>
			</div>
			<div class="mt-8">
				<p class="font-bold">{t.checklist.title}</p>
				<ol class="mt-3 space-y-3">
					{#each t.checklist.items as it, i (it)}
						<li class="flex gap-3 text-[15px] leading-snug text-print-2">
							<span class="num font-mono text-xs text-print-3">{i + 1}</span>{it}
						</li>
					{/each}
				</ol>
			</div>
		</div>
	</aside>
</form>

<style>
	.tile:hover {
		transform: translate(-1px, -1px);
		box-shadow: 3px 3px 0 0 var(--color-mark);
	}
	.range {
		appearance: none;
		height: 2.75rem;
		background: transparent;
		cursor: pointer;
	}
	.range::-webkit-slider-runnable-track {
		height: 6px;
		border-radius: 3px;
		background: var(--color-print);
	}
	.range::-moz-range-track {
		height: 6px;
		border-radius: 3px;
		background: var(--color-print);
	}
	.range::-webkit-slider-thumb {
		appearance: none;
		width: 30px;
		height: 30px;
		margin-top: -12px;
		border: 3px solid var(--color-print);
		border-radius: 50%;
		background: var(--color-mark);
	}
	.range::-moz-range-thumb {
		width: 26px;
		height: 26px;
		border: 3px solid var(--color-print);
		border-radius: 50%;
		background: var(--color-mark);
	}
	.switch {
		appearance: none;
		position: relative;
		flex-shrink: 0;
		width: 3.4rem;
		height: 2rem;
		border: 2px solid var(--color-print);
		border-radius: 999px;
		background: var(--color-paper);
		cursor: pointer;
		transition: background 0.15s;
	}
	.switch::after {
		content: '';
		position: absolute;
		top: 3px;
		left: 3px;
		width: 1.35rem;
		height: 1.35rem;
		border-radius: 50%;
		background: var(--color-print);
		transition: transform 0.2s var(--ease-spring);
	}
	.switch:checked {
		background: var(--color-mark);
	}
	.switch:checked::after {
		transform: translateX(1.4rem);
	}
	.box {
		appearance: none;
		flex-shrink: 0;
		width: 1.6rem;
		height: 1.6rem;
		border: 2px solid var(--color-print);
		border-radius: 4px;
		background: var(--color-paper) center / 70% no-repeat;
		cursor: pointer;
	}
	.box:checked {
		background-color: var(--color-mark);
		background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%2314211f' stroke-width='3.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 12.5l5 5L20 6.5'/%3E%3C/svg%3E");
	}
	.pbtn:disabled {
		opacity: 0.6;
		transform: none;
	}
</style>
