<!--
  Video phase: the room's video file if it has one, else the built-in cinematic. A file that 404s
  or never starts falls back to the cinematic too. When it ends, the quiz starts (onDone).
  Only same-origin paths ("/media/…") are played: the projector never pulls a third-party file.
-->
<script lang="ts">
	import { onMount } from 'svelte';
	import Cinematic from './Cinematic.svelte';

	interface Props {
		videoUrl: string | null;
		speed?: number;
		muted?: boolean;
		onDone: () => void;
	}
	let { videoUrl, speed = 1, muted = false, onDone }: Props = $props();

	let failed = $state(false);
	let started = false;
	let fired = false;
	const sameOrigin = (url: string | null): url is string =>
		!!url && url.startsWith('/') && !url.startsWith('//');
	const useVideo = $derived(sameOrigin(videoUrl) && !failed);

	function finish() {
		if (fired) return;
		fired = true;
		onDone();
	}

	onMount(() => {
		if (!sameOrigin(videoUrl)) return;
		// Nothing playing after 4 s (blocked autoplay, slow school network): use the cinematic.
		const t = setTimeout(() => {
			if (!started) failed = true;
		}, 4000);
		return () => clearTimeout(t);
	});
</script>

{#if useVideo}
	<video
		class="absolute inset-0 h-full w-full bg-black object-contain"
		src={videoUrl}
		autoplay
		playsinline
		{muted}
		onplaying={() => (started = true)}
		onended={finish}
		onerror={() => (failed = true)}
	></video>
{:else}
	<Cinematic {speed} onDone={finish} />
{/if}
