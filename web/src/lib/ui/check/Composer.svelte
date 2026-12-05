<!--
  Message composer for /kontrola: text and/or one screenshot (pick, drag & drop, or paste).
  Images are checked in the browser first (PNG/JPEG, ≤ 5 MB) and never leave it until "Zkontrolovat".
  Spellcheck is off so a pasted message isn't sent to a cloud spellchecker either.
-->
<script lang="ts">
	import { check } from '$lib/i18n/cs/check';
	import Icon from '$lib/ui/Icon.svelte';
	import { MAX_TEXT, formatBytes, validateImage, type CheckErrorKind } from './check';

	interface Props {
		text: string;
		image: File | null;
		busy?: boolean;
		onsubmit: () => void;
	}
	let { text = $bindable(), image = $bindable(), busy = false, onsubmit }: Props = $props();

	let fileInput: HTMLInputElement | undefined = $state();
	let dragging = $state(false);
	let fileError = $state<CheckErrorKind | null>(null);
	let previewUrl = $state<string | null>(null);

	const canSubmit = $derived(!busy && (text.trim().length > 0 || image !== null));

	$effect(() => {
		if (!image) {
			previewUrl = null;
			return;
		}
		const url = URL.createObjectURL(image);
		previewUrl = url;
		return () => URL.revokeObjectURL(url);
	});

	function take(file: File | null | undefined) {
		if (!file) return;
		const err = validateImage(file);
		fileError = err;
		if (!err) image = file;
	}

	function onPick(e: Event) {
		const input = e.currentTarget as HTMLInputElement;
		take(input.files?.[0]);
		input.value = '';
	}

	function onDrop(e: DragEvent) {
		e.preventDefault();
		dragging = false;
		take(e.dataTransfer?.files?.[0]);
	}

	function onDragOver(e: DragEvent) {
		if (!e.dataTransfer?.types.includes('Files')) return;
		e.preventDefault();
		dragging = true;
	}

	function onPaste(e: ClipboardEvent) {
		const file = [...(e.clipboardData?.files ?? [])].find((f) => f.type.startsWith('image/'));
		if (!file) return;
		e.preventDefault();
		take(file);
	}

	function onKeydown(e: KeyboardEvent) {
		if (e.key === 'Enter' && (e.ctrlKey || e.metaKey) && canSubmit) {
			e.preventDefault();
			onsubmit();
		}
	}

	function remove() {
		image = null;
		fileError = null;
	}
</script>

<svelte:window onpaste={onPaste} />

<div
	class="composer card relative transition-shadow"
	class:dragging
	role="group"
	aria-label={check.input.composerLabel}
	ondragover={onDragOver}
	ondragleave={() => (dragging = false)}
	ondrop={onDrop}
>
	<label for="kontrola-text" class="block px-4 pt-3.5 text-sm font-semibold text-print-2 md:px-5">
		{check.input.textLabel}
	</label>
	<textarea
		id="kontrola-text"
		bind:value={text}
		onkeydown={onKeydown}
		rows="6"
		maxlength={MAX_TEXT}
		spellcheck="false"
		autocomplete="off"
		autocapitalize="off"
		placeholder={check.input.textPlaceholder}
		class="block min-h-36 w-full resize-y bg-transparent px-4 pt-1.5 pb-3 font-phone text-[17px] leading-relaxed text-print placeholder:text-print-3 focus-visible:outline-none md:px-5"
	></textarea>

	<div class="border-t border-rule bg-paper-2/60 px-4 py-3.5 md:px-5">
		<p class="mb-2 text-sm font-semibold text-print-2">{check.input.imageLabel}</p>
		{#if image && previewUrl}
			<div class="flex items-center gap-4">
				<img
					src={previewUrl}
					alt={check.input.preview}
					class="h-20 w-auto max-w-28 rounded border border-rule object-cover object-top"
				/>
				<div class="min-w-0 flex-1 text-sm">
					<p class="truncate font-semibold">{image.name}</p>
					<p class="num text-print-3">{formatBytes(image.size)}</p>
				</div>
				<button
					type="button"
					class="flex min-h-11 items-center gap-1.5 rounded px-2 text-sm font-semibold text-signal hover:text-signal-deep"
					onclick={remove}
				>
					<Icon name="close" size={18} />
					<span class="max-sm:sr-only">{check.input.remove}</span>
				</button>
			</div>
		{:else}
			<div class="flex flex-wrap items-center gap-x-4 gap-y-2">
				<button
					type="button"
					class="pbtn pbtn-outline !min-h-11 !py-2 text-[15px]"
					onclick={() => fileInput?.click()}
				>
					<Icon name="upload" size={18} />
					{check.input.pick}
				</button>
				<p class="text-sm text-print-3">
					{check.input.limits}<span class="hidden md:block">{check.input.drop}</span>
				</p>
			</div>
		{/if}
		{#if fileError}
			{@const msg = fileError === 'tooLarge' ? check.errors.tooLarge : check.errors.unsupported}
			<p
				class="mt-3 flex gap-2 rounded-md border border-warn/30 bg-warn/5 px-3 py-2 text-sm text-print"
				role="alert"
			>
				<Icon name="cross" size={18} class="mt-0.5 text-warn" />
				<span><strong>{msg.title}.</strong> {msg.text}</span>
			</p>
		{/if}
		<input
			bind:this={fileInput}
			type="file"
			accept="image/png,image/jpeg"
			class="sr-only"
			tabindex="-1"
			aria-hidden="true"
			onchange={onPick}
		/>
	</div>

	<div class="flex items-center justify-between gap-4 border-t border-rule px-4 py-3 md:px-5">
		<p class="num text-[13px] text-print-3">
			{text.length ? check.input.counter(text.length, MAX_TEXT) : ''}
		</p>
		<button type="button" class="pbtn" disabled={!canSubmit} onclick={onsubmit}>
			{busy ? check.input.submitting : check.input.submit}
			{#if !busy}<Icon name="arrow-right" size={20} />{/if}
		</button>
	</div>

	{#if dragging}
		<div
			class="pointer-events-none absolute inset-0 flex items-center justify-center rounded-lg bg-mark/90 text-2xl font-semibold text-signal-deep"
		>
			{check.input.dropActive}
		</div>
	{/if}
</div>

<style>
	.composer:has(textarea:focus-visible) {
		border-color: var(--color-signal);
		box-shadow: 0 0 0 3px color-mix(in oklab, var(--color-signal) 22%, transparent);
	}
	.dragging {
		border-style: dashed;
		border-color: var(--color-signal);
	}
</style>
