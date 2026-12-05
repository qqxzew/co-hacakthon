<!--
  Follow-up chat about one check result. Stateless on the server: every request carries the result and
  the last ≤ 10 messages. Answers stream in word by word; "Zastavit" aborts the stream.
-->
<script lang="ts">
	import { PUBLIC_API_URL } from '$app/env/public';
	import { RestError } from '$lib/api/errors';
	import { getRestClient } from '$lib/api/rest-client';
	import type { CheckAskRequest, CheckResult } from '$lib/api/types';
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';
	import { nbsp } from '$lib/ui/portal/nbsp';

	type ErrKey = keyof typeof check.chat.errors;
	interface Msg {
		role: 'user' | 'assistant';
		content: string;
		status: 'streaming' | 'done' | 'stopped' | 'error';
		error?: ErrKey;
		sources?: string[];
		/** The question that produced this answer, for "Zkusit znovu". */
		question?: string;
	}

	let { context }: { context: CheckResult } = $props();

	let messages = $state<Msg[]>([]);
	let titles = $state<Record<string, string>>({});
	let draft = $state('');
	let controller: AbortController | null = null;
	const streaming = $derived(messages.some((m) => m.status === 'streaming'));
	const asked = $derived(new Set(messages.filter((m) => m.role === 'user').map((m) => m.content)));
	const suggestions = $derived(check.chat.suggestions.filter((s) => !asked.has(s)));

	function history(): CheckAskRequest['messages'] {
		return messages
			.filter((m) => m.content.trim() && (m.role === 'user' || m.status === 'done' || m.status === 'stopped'))
			.map((m) => ({ role: m.role, content: m.content.slice(0, 1000) }));
	}

	async function ask(question: string, retryOf?: Msg) {
		const q = question.trim().slice(0, 1000);
		if (!q || streaming) return;
		if (retryOf) {
			messages = messages.filter((m) => m !== retryOf);
		} else {
			messages.push({ role: 'user', content: q, status: 'done' });
			draft = '';
		}
		const req: CheckAskRequest = { context, messages: history().slice(-10) };
		messages.push({ role: 'assistant', content: '', status: 'streaming', question: q });
		const msg = messages[messages.length - 1];
		controller = new AbortController();
		const signal = controller.signal;
		try {
			const client = await getRestClient(fetch, PUBLIC_API_URL);
			for await (const chunk of client.checkAsk(req, signal)) {
				if (signal.aborted) break;
				msg.content += chunk.delta;
				if (chunk.done) {
					if (chunk.error) {
						msg.status = 'error';
						msg.error = chunk.error;
					} else {
						msg.status = 'done';
						msg.sources = chunk.sources;
					}
				}
			}
		} catch (err) {
			if (!signal.aborted) {
				msg.status = 'error';
				msg.error =
					err instanceof RestError
						? err.status === 0
							? 'network'
							: err.status === 429
								? 'rateLimited'
								: err.status === 503
									? 'aiUnavailable'
									: 'generic'
						: 'generic';
			}
		} finally {
			if (msg.status === 'streaming') msg.status = signal.aborted ? 'stopped' : 'done';
			controller = null;
		}
	}

	// Source slugs are shown as article titles when the article list is reachable.
	$effect(() => {
		let alive = true;
		getRestClient(fetch, PUBLIC_API_URL)
			.then((c) => c.listArticles())
			.then((list) => {
				if (alive) titles = Object.fromEntries(list.map((a) => [a.slug, a.title]));
			})
			.catch(() => {});
		return () => (alive = false);
	});

	function stop() {
		controller?.abort();
	}

	function onKeydown(e: KeyboardEvent) {
		if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
			e.preventDefault();
			ask(draft);
		}
	}
</script>

<section aria-labelledby="kontrola-chat" class="border-t border-rule pt-8">
	<h2 id="kontrola-chat" class="text-2xl leading-tight font-semibold">{check.chat.title}</h2>
	<p class="mt-1.5 max-w-[60ch] text-[15px] text-print-2">{nbsp(check.chat.lead)}</p>

	{#if messages.length}
		<ol class="mt-6 space-y-4" role="log" aria-busy={streaming} aria-label={check.chat.title}>
			{#each messages as m, i (i)}
				{#if m.role === 'user'}
					<li class="flex justify-end">
						<p
							class="max-w-[85%] rounded-2xl rounded-br-sm bg-signal px-4 py-2.5 text-[16px] leading-snug whitespace-pre-wrap text-white"
						>
							<span class="sr-only">{check.chat.you}:</span>{m.content}
						</p>
					</li>
				{:else}
					<li class="max-w-[92%]">
						<div
							class="rounded-2xl rounded-bl-sm border border-rule bg-paper-2 px-4 py-3 text-[16px] leading-relaxed text-print"
						>
							<span class="sr-only">{check.chat.ai}:</span>
							{#if m.content}<span class="whitespace-pre-wrap">
									{m.content}
								</span>{/if}{#if m.status === 'streaming'}<span class="caret" aria-hidden="true"></span>{/if}
							{#if m.status === 'stopped'}
								<span class="mt-1 block text-sm text-print-3">{check.chat.stopped}</span>
							{/if}
							{#if m.status === 'error' && m.error}
								<span
									class="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px] text-print"
									role="alert"
								>
									<Icon name="wifi-off" size={18} class="text-warn" />
									{check.chat.errors[m.error]}
									{#if m.question}
										<button
											type="button"
											class="plink min-h-11 font-semibold"
											onclick={() => m.question && ask(m.question, m)}
										>
											{check.chat.retry}
										</button>
									{/if}
								</span>
							{/if}
						</div>
						{#if m.sources?.length}
							<p class="mt-1.5 pl-1 text-[13px] text-print-3">
								{check.chat.sources}:
								{#each m.sources as slug, j (slug)}
									<a href="/clanky/{slug}" class="plink text-print-2">{titles[slug] ?? slug}</a>{j <
									m.sources.length - 1
										? ', '
										: ''}
								{/each}
							</p>
						{/if}
					</li>
				{/if}
			{/each}
		</ol>
		<p class="mt-3 flex items-center gap-1.5 text-[13px] font-medium text-print-3">
			<Icon name="question" size={16} />
			{check.result.disclaimer}
		</p>
	{/if}

	{#if suggestions.length}
		<ul class="mt-5 flex flex-wrap gap-2" aria-label={check.chat.suggestionsLabel}>
			{#each suggestions as s (s)}
				<li>
					<button
						type="button"
						class="min-h-11 rounded-md border border-rule bg-paper px-3.5 py-2 text-left text-[15px] text-signal shadow-[0_1px_2px_rgb(15_29_54/0.06)] transition-colors hover:border-signal hover:bg-mark/50 disabled:opacity-40"
						disabled={streaming}
						onclick={() => ask(s)}
					>
						{s}
					</button>
				</li>
			{/each}
		</ul>
	{/if}

	<div class="ask card mt-4 flex items-end gap-2 p-2 pl-4 transition-shadow">
		<label for="kontrola-otazka" class="sr-only">{check.chat.inputLabel}</label>
		<textarea
			id="kontrola-otazka"
			bind:value={draft}
			onkeydown={onKeydown}
			rows="1"
			maxlength="1000"
			spellcheck="false"
			autocomplete="off"
			placeholder={check.chat.placeholder}
			class="max-h-40 min-h-11 flex-1 resize-none bg-transparent py-2.5 text-[16px] leading-snug placeholder:text-print-3 focus-visible:outline-none"
		></textarea>
		{#if streaming}
			<button type="button" class="pbtn pbtn-outline !min-h-11 shrink-0 !px-4 !py-2" onclick={stop}>
				<Icon name="stop" size={18} />
				{check.chat.stop}
			</button>
		{:else}
			<button
				type="button"
				class="pbtn !min-h-11 shrink-0 !px-4 !py-2"
				disabled={!draft.trim()}
				onclick={() => ask(draft)}
			>
				{check.chat.send}
				<Icon name="arrow-right" size={18} />
			</button>
		{/if}
	</div>
</section>

<style>
	.caret {
		display: inline-block;
		width: 0.5em;
		height: 1.05em;
		margin-left: 2px;
		vertical-align: -0.15em;
		background: var(--color-print);
		animation: blink 1s steps(1) infinite;
	}
	@keyframes blink {
		50% {
			opacity: 0;
		}
	}
	.ask:has(textarea:focus-visible) {
		border-color: var(--color-signal);
		box-shadow: 0 0 0 3px color-mix(in oklab, var(--color-signal) 22%, transparent);
	}
</style>
