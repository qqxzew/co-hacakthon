<!--
  QR code as inline SVG (qrcode-generator, bundled, no CDN). Dark modules on a light card, because
  phone cameras read that best, also off a washed-out projector.
-->
<script lang="ts">
	import qrcode from 'qrcode-generator';

	interface Props {
		text: string;
		label: string;
		class?: string;
		/** Error correction: M is plenty for a URL; H if something covers the middle. */
		ecc?: 'L' | 'M' | 'Q' | 'H';
		fg?: string;
	}
	let { text, label, class: klass = '', ecc = 'M', fg = 'var(--color-ink)' }: Props = $props();

	const qr = $derived.by(() => {
		const q = qrcode(0, ecc);
		q.addData(text);
		q.make();
		const n = q.getModuleCount();
		let d = '';
		for (let r = 0; r < n; r++) {
			for (let c = 0; c < n; c++) {
				if (q.isDark(r, c)) d += `M${c} ${r}h1v1h-1z`;
			}
		}
		return { n, d };
	});
</script>

<svg
	viewBox="-2 -2 {qr.n + 4} {qr.n + 4}"
	class="block {klass}"
	role="img"
	aria-label={label}
	shape-rendering="crispEdges"
>
	<path d={qr.d} fill={fg} />
</svg>
