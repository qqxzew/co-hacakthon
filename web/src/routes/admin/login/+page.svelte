<script lang="ts">
	import { enhance } from '$app/forms';
	import { admin as t } from '$lib/i18n/cs/admin';
	import Icon from '$lib/ui/Icon.svelte';
	import Logo from '$lib/ui/Logo.svelte';

	let { data, form } = $props();
	let pending = $state(false);
	let password = $state('');
	const locked = $derived(form?.error === 'rateLimited');
</script>

<svelte:head><title>{t.login.title} · {t.titleSuffix}</title></svelte:head>

<div class="paper flex min-h-screen flex-col bg-paper">
	<header class="border-b border-rule bg-paper">
		<!-- Same column as the form below (max-w-sm + px-4), so the wordmark lines up with the heading. -->
		<div class="mx-auto flex h-14 w-full max-w-[26rem] items-center px-4">
			<a href="/" aria-label={t.toPortal}><Logo tone="paper" class="text-[1.25rem]" /></a>
		</div>
	</header>

	<main class="flex flex-1 items-start justify-center px-4 pt-[12vh] pb-16">
		<div class="w-full max-w-sm">
			<h1 class="ah1">{t.login.title}</h1>

			{#if data.bye && !form}
				<p class="chip-ok mt-5 flex items-center gap-2 rounded-md px-3 py-2 text-[14px]" role="status">
					<Icon name="check" size={16} />{t.login.loggedOut}
				</p>
			{/if}

			<form
				method="post"
				class="card mt-5 p-5"
				use:enhance={() => {
					pending = true;
					return async ({ update }) => {
						await update();
						pending = false;
						password = '';
					};
				}}
			>
				<label for="password" class="alabel">{t.login.password}</label>
				<input
					id="password"
					name="password"
					type="password"
					autocomplete="current-password"
					required
					maxlength="256"
					bind:value={password}
					aria-invalid={form?.error === 'wrong' ? 'true' : undefined}
					aria-describedby="login-msg"
					class="ainput"
					disabled={locked}
				/>

				<div id="login-msg" aria-live="polite">
					{#if form?.error === 'wrong'}
						<p class="aerr">{t.login.wrong} {t.login.attemptsLeft(form.left)}</p>
					{:else if locked && form?.error === 'rateLimited'}
						<p class="mt-3 rounded-md border border-warn/30 bg-warn/5 px-3 py-2 text-[14px] text-warn">
							{t.login.rateLimited(form.retryMin)}
						</p>
					{:else if form?.error === 'notConfigured' || !data.configured}
						<p class="aerr">{t.login.notConfigured}</p>
					{/if}
				</div>

				<button class="pbtn mt-4 w-full" type="submit" disabled={pending || locked}>{t.login.submit}</button>
			</form>
		</div>
	</main>
</div>
