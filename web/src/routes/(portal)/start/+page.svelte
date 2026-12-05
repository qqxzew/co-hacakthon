<script lang="ts">
	import { goto } from '$app/navigation';
	import { PUBLIC_API_URL } from '$app/env/public';
	import { RestError } from '$lib/api/errors';
	import { getRestClient } from '$lib/api/rest-client';
	import { hostToken, teacherToken } from '$lib/game/session';
	import { portal } from '$lib/i18n/cs';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';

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

<div class="border-b border-rule bg-paper-2">
	<div class="mx-auto max-w-7xl px-5 py-8 md:px-8 md:py-10">
		<h1 class="text-[2rem] leading-tight font-semibold tracking-[-0.015em] md:text-[2.5rem]">{t.h1}</h1>
		<p class="mt-2 max-w-[60ch] text-[17px] leading-relaxed text-print-2">{nbsp(t.lead)}</p>
	</div>
</div>

<form
	class="mx-auto grid max-w-7xl gap-8 px-5 pt-8 md:px-8 md:pt-10 lg:grid-cols-12 lg:gap-10"
	onsubmit={submit}
	novalidate
>
	<div class="space-y-6 lg:col-span-8">
		<div class="card divide-y divide-rule">
			<!-- Grade -->
			<fieldset class="p-5 md:p-6">
				<legend class="float-left mb-3 w-full font-semibold">{t.grade.label}</legend>
				<div class="clear-left grid grid-cols-3 gap-3">
					{#each t.grade.options as g (g)}
						<label
							class="flex min-h-12 cursor-pointer items-center justify-center rounded-md border border-rule px-2 text-[15px] font-medium transition-colors hover:border-print-3 has-[:checked]:border-signal has-[:checked]:bg-mark has-[:checked]:text-signal-deep has-[:focus-visible]:outline-3 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-signal"
						>
							<input class="sr-only" type="radio" name="grade" value={g} bind:group={grade} />
							{g}{t.grade.suffix}
						</label>
					{/each}
				</div>
			</fieldset>

			<!-- Quiz length + live 45-minute plan -->
			<fieldset class="p-5 md:p-6">
				<div class="flex items-baseline justify-between gap-4">
					<legend class="font-semibold">{t.minutes.label}</legend>
					<output for="minutes" class="num text-lg font-semibold">{quizMinutes} {t.minutes.unit}</output>
				</div>
				<input
					id="minutes"
					class="range mt-2 w-full"
					type="range"
					min="10"
					max="25"
					step="1"
					bind:value={quizMinutes}
					aria-label={t.minutes.label}
					style="--fill: {((quizMinutes - 10) / 15) * 100}%"
				/>
				<div class="num -mt-1 flex justify-between text-xs text-print-3" aria-hidden="true">
					<span>10 {t.minutes.unit}</span><span>25 {t.minutes.unit}</span>
				</div>
				<p class="mt-5 text-[13px] text-print-3">{t.plan.label}</p>
				<div
					class="mt-1.5 hidden h-9 overflow-hidden rounded border border-rule text-xs font-medium sm:flex"
					aria-hidden="true"
				>
					{#each plan as p, i (p.k)}
						{#if p.min > 0}
							<div
								class="flex items-center overflow-hidden whitespace-nowrap transition-[width] duration-300 {p.min >=
								5
									? 'px-1.5'
									: 'num justify-center px-1 text-[11px]'} {i > 0 ? 'border-l border-rule' : ''} {p.k ===
								'quiz'
									? 'bg-mark text-signal-deep'
									: 'bg-paper text-print-2'}"
								style="width: {(p.min / 45) * 100}%"
								title="{t.plan[p.k]} · {p.min} min"
							>
								<span class="truncate">{p.min >= 5 ? `${t.plan[p.k]} ${p.min}` : p.min}</span>
							</div>
						{/if}
					{/each}
				</div>
				<ul class="num mt-1.5 flex flex-wrap gap-x-4 gap-y-1 text-[13px] text-print-2 sm:hidden">
					{#each plan as p (p.k)}
						{#if p.min > 0}
							<li class={p.k === 'quiz' ? 'font-semibold text-signal-deep' : ''}>
								{t.plan[p.k]}&nbsp;{p.min}
							</li>
						{/if}
					{/each}
				</ul>
				<p class="mt-3 max-w-[60ch] text-[15px] leading-relaxed text-print-2">{nbsp(t.minutes.hint)}</p>
			</fieldset>

			<!-- Toggles -->
			<div class="p-5 md:p-6">
				<label class="flex min-h-11 cursor-pointer items-center justify-between gap-4">
					<span class="font-semibold">{t.traps.label}</span>
					<span class="flex items-center gap-3">
						<span class="text-sm text-print-2">{trapsEnabled ? t.traps.on : t.traps.off}</span>
						<input type="checkbox" class="switch" bind:checked={trapsEnabled} />
					</span>
				</label>
				{#if !trapsEnabled}
					<p class="mt-1 max-w-[60ch] text-[15px] leading-relaxed text-print-2">{nbsp(t.traps.hintOff)}</p>
				{/if}
			</div>
			<div class="p-5 md:p-6">
				<label class="flex min-h-11 cursor-pointer items-center justify-between gap-4">
					<span class="font-semibold">{t.sound.label}</span>
					<span class="flex items-center gap-3">
						<span class="text-sm text-print-2">{sound ? t.sound.on : t.sound.off}</span>
						<input type="checkbox" class="switch" bind:checked={sound} />
					</span>
				</label>
			</div>

			<!-- DPA -->
			<div class="p-5 md:p-6 {dpaError ? 'bg-warn/5' : ''}">
				<label class="flex min-h-11 cursor-pointer items-start gap-3 py-1 text-[15px] leading-relaxed">
					<input
						id="dpa"
						type="checkbox"
						class="box mt-0.5"
						bind:checked={dpaAccepted}
						onchange={() => (dpaError = false)}
						aria-invalid={dpaError}
						aria-describedby={dpaError ? 'dpa-error' : undefined}
					/>
					<span class="font-medium">
						{nbsp(t.dpa.label)}
						<a
							class="plink inline-flex items-baseline gap-1"
							href="/pro-skoly#zpracovani"
							target="_blank"
							rel="noopener"
						>
							{t.dpa.link}<Icon name="external" size={13} class="self-center" /><span class="sr-only">
								({t.dpa.newTab})
							</span>
						</a>
					</span>
				</label>
				{#if dpaError}
					<p id="dpa-error" class="mt-3 flex items-center gap-2 text-sm font-medium text-warn" role="alert">
						<Icon name="cross" size={16} />{t.dpa.required}
					</p>
				{/if}
			</div>
		</div>

		{#if error}
			<p class="rounded-md border border-warn/30 bg-warn/5 px-4 py-3 text-[15px] text-warn" role="alert">
				{error}
			</p>
		{/if}

		<button type="submit" class="pbtn w-full text-base sm:w-auto" disabled={busy}>
			{busy ? t.submitting : t.submit}
			{#if !busy}<Icon name="arrow-right" size={18} />{/if}
		</button>
	</div>

	<aside class="lg:col-span-4">
		<div class="card p-5 md:p-6">
			<h2 class="font-semibold">{t.checklist.title}</h2>
			<ul class="mt-3 list-disc space-y-2 pl-5 text-[15px] leading-snug text-print-2 marker:text-print-3">
				{#each t.checklist.items as it (it)}
					<li>{nbsp(it)}</li>
				{/each}
			</ul>
		</div>
	</aside>
</form>

<style>
	.range {
		appearance: none;
		height: 2.75rem;
		background: transparent;
		cursor: pointer;
	}
	.range::-webkit-slider-runnable-track {
		height: 4px;
		border-radius: 2px;
		background: linear-gradient(
			to right,
			var(--color-signal) var(--fill, 0%),
			var(--color-paper-3) var(--fill, 0%)
		);
	}
	.range::-moz-range-track {
		height: 4px;
		border-radius: 2px;
		background: var(--color-paper-3);
	}
	.range::-moz-range-progress {
		height: 4px;
		border-radius: 2px;
		background: var(--color-signal);
	}
	.range::-webkit-slider-thumb {
		appearance: none;
		width: 22px;
		height: 22px;
		margin-top: -9px;
		border: 2px solid #fff;
		border-radius: 50%;
		background: var(--color-signal);
		box-shadow: 0 1px 3px rgb(15 29 54 / 0.35);
	}
	.range::-moz-range-thumb {
		width: 20px;
		height: 20px;
		border: 2px solid #fff;
		border-radius: 50%;
		background: var(--color-signal);
		box-shadow: 0 1px 3px rgb(15 29 54 / 0.35);
	}
	.switch {
		appearance: none;
		position: relative;
		flex-shrink: 0;
		width: 2.75rem;
		height: 1.5rem;
		border-radius: 999px;
		background: var(--color-print-3);
		cursor: pointer;
		transition: background 0.15s;
	}
	.switch::after {
		content: '';
		position: absolute;
		top: 2px;
		left: 2px;
		width: 1.25rem;
		height: 1.25rem;
		border-radius: 50%;
		background: #fff;
		box-shadow: 0 1px 2px rgb(15 29 54 / 0.3);
		transition: transform 0.15s ease;
	}
	.switch:checked {
		background: var(--color-signal);
	}
	.switch:checked::after {
		transform: translateX(1.25rem);
	}
	.box {
		appearance: none;
		flex-shrink: 0;
		width: 1.25rem;
		height: 1.25rem;
		border: 1.5px solid var(--color-print-3);
		border-radius: 3px;
		background: #fff center / 75% no-repeat;
		cursor: pointer;
	}
	.box:checked {
		border-color: var(--color-signal);
		background-color: var(--color-signal);
		background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23ffffff' stroke-width='3.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 12.5l5 5L20 6.5'/%3E%3C/svg%3E");
	}
	.box[aria-invalid='true'] {
		border-color: var(--color-warn);
	}
</style>
