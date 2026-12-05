<!--
  Approve / unapprove. A native <details> opens a sign-off with required checkboxes, so the confirm
  works without JavaScript too; the server checks the boxes again. Posts to `?/approve`.
  From sm up it is a popover next to the button; on a phone it is a bottom sheet, so it never runs off
  the left edge.
-->
<script lang="ts">
	import { enhance } from '$app/forms';
	import { admin as t } from '$lib/i18n/cs/admin';

	interface Props {
		/** Where approval shows: scenarios in the game, articles and stats on the web. */
		kind: 'scenario' | 'article' | 'stat';
		approved: boolean;
		checks: string[];
		dirty?: boolean;
		/** Extra hidden fields, e.g. the stat id on the stats list. */
		hidden?: Record<string, string>;
		action?: string;
		placement?: 'up' | 'down';
		compact?: boolean;
	}
	let {
		kind,
		approved,
		checks,
		dirty = false,
		hidden = {},
		action = '?/approve',
		placement = 'up',
		compact = false
	}: Props = $props();

	let open = $state(false);
	let pending = $state(false);
</script>

<details class="relative" bind:open>
	<summary
		class="list-none [&::-webkit-details-marker]:hidden {approved ? 'abtn' : 'pbtn'} {compact
			? '!min-h-9 pointer-coarse:!min-h-11 !px-3 !py-1 text-[13.5px]'
			: '!min-h-11'} cursor-pointer select-none"
	>
		{approved ? t.approve.unapprove : t.approve.open}
	</summary>
	<form
		method="post"
		{action}
		class="card absolute right-0 z-40 w-[min(22rem,calc(100vw-2rem))] p-4 text-[14px] max-sm:fixed max-sm:inset-x-4 max-sm:top-auto max-sm:bottom-[calc(1rem+env(safe-area-inset-bottom))] max-sm:m-0 max-sm:w-auto {placement ===
		'up'
			? 'bottom-full mb-2'
			: 'top-full mt-2'}"
		use:enhance={() => {
			pending = true;
			return async ({ update }) => {
				await update();
				pending = false;
				open = false;
			};
		}}
	>
		{#each Object.entries(hidden) as [k, v] (k)}<input type="hidden" name={k} value={v} />{/each}
		<input type="hidden" name="approved" value={approved ? 'false' : 'true'} />
		{#if approved}
			<p class="font-semibold">{t.approve.unapproveTitle[kind]}</p>
			<p class="mt-1 text-print-2">{t.approve.unapproveLead}</p>
			<div class="mt-4 flex justify-end gap-2">
				<button type="button" class="abtn" onclick={() => (open = false)}>{t.approve.cancel}</button>
				<button type="submit" class="abtn !border-warn/50 !text-warn" disabled={pending}>
					{t.approve.unapproveSubmit}
				</button>
			</div>
		{:else}
			<p class="font-semibold">{t.approve.title}</p>
			<div class="mt-2 grid gap-2">
				{#each checks as c, i (i)}
					<label class="flex items-start gap-2.5 leading-snug">
						<input type="checkbox" name="_check{i}" required class="mt-0.5 size-4 shrink-0 accent-signal" />
						<span>{c}</span>
					</label>
				{/each}
			</div>
			{#if dirty}<p class="aerr">{t.approve.dirty}</p>{/if}
			<div class="mt-4 flex justify-end gap-2">
				<button type="button" class="abtn" onclick={() => (open = false)}>{t.approve.cancel}</button>
				<button type="submit" class="pbtn !min-h-10 !py-1.5" disabled={dirty || pending}>
					{t.approve.submit[kind]}
				</button>
			</div>
		{/if}
	</form>
</details>
