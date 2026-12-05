<!--
  Avatar art for every id in content/avatars.json, inline SVG on a 64×64 grid. No images, no emoji.
  Skins share one character (torso, ears, head, face) and differ in colour, expression, hair and what
  they wear. Animals are separate drawings in the same sticker style (ink outline, one shade tone).
  Cosmetics are drawn onto the avatar at per-character anchors: hat on the head (a badge when the skin
  already wears headwear), lens on the right eye, pin on the shoulder, gold ring around the disc.
  Eyes blink (off with reduced motion).

  Art is written one part per line:  paint[/width] path [| inner]
    paint  '#hex' fill + ink outline · '-#hex' fill only · '~#hex' round stroke · '=#hex' butt stroke
    inner  (filled parts only, clipped to the part) a shade path, or 'fill:path; fill:path' details;
           an empty fill = the shade tone
-->
<script module lang="ts">
	interface S {
		d: string;
		f: string;
		s?: string;
		w?: number;
		cap?: 'round' | 'butt';
		inner?: string[][];
	}
	/** x, y, scale; for the lens also 1 when it magnifies the eye under it, and a rotation */
	type Anchor = [number, number, number, number?, number?];
	interface Art {
		disc: string;
		under: string;
		eyes: string;
		over?: string;
		hw?: string;
		brow?: string;
		hat: Anchor;
		eye: Anchor;
		pin: Anchor;
	}
	type Layer = 'under' | 'eyes' | 'over' | 'hw' | 'brow';
	type Built = Omit<Art, Layer> & Record<Layer, S[]>;

	export const INK = '#0b1238';
	const BONE = '#f7f5f0';
	const HOODIE = '#3a4170';
	const DARK = '#1d2347';
	const BROWN = '#6b3f2a';

	// Hand-picked shade per base colour; mixing with ink turns yellows and greens muddy.
	const SH: Record<string, string> = {
		'#4ea8ff': '#2f7fe6',
		'#3ddc84': '#1fb36a',
		'#ff9f43': '#f07a1f',
		'#b69cff': '#9179f0',
		'#34d6c4': '#1fb0a6',
		'#ffd23f': '#f5a623',
		'#ff7eb6': '#f0559a',
		'#7fe0ff': '#45bdf0',
		'#4cc3ff': '#1fa3e8',
		'#c6ff3a': '#8fd61a',
		[BONE]: '#d9dcef',
		[HOODIE]: '#2a3058',
		[DARK]: '#10142c',
		[BROWN]: '#4e2c1d',
		'#f4ecd8': '#d6c7a2',
		'#ff3d4f': '#d92843',
		'#ff7a1a': '#e05a00',
		'#ff4757': '#d92e40',
		'#ff2e4d': '#d61a3a',
		'#2f6bff': '#1f4fd1',
		'#e0a458': '#c27c32',
		'#7b9cff': '#5a78e6',
		'#7f74d6': '#6157b8',
		'#3f4a85': '#2e3768',
		'#f2f4ff': '#d3d9f5',
		'#9aa6d6': '#7d89bd',
		'#f7f7fb': '#dfe2f2',
		'#b4bce0': '#959ec8',
		'#f2a94e': '#d98a2e',
		'#ff8a3d': '#e8681c',
		'#e8924a': '#c87332'
	};

	const n = (v: number) => +v.toFixed(2);
	const e = (x: number, y: number, rx: number, ry: number) =>
		`M${n(x - rx)} ${y}A${rx} ${ry} 0 1 0 ${n(x + rx)} ${y}A${rx} ${ry} 0 1 0 ${n(x - rx)} ${y}Z`;
	const c = (x: number, y: number, r: number) => e(x, y, r, r);
	/** Circles from (x, y, r) triples. */
	const dots = (...v: number[]) => v.reduce((d, _, i) => (i % 3 ? d : d + c(v[i], v[i + 1], v[i + 2])), '');
	/** Map the points of an absolute path (M L C Q H V A Z); `flip` mirrors arc sweeps. */
	const tf = (d: string, X: (v: number) => number, Y: (v: number) => number, flip = 0) =>
		d.replace(
			/([MLCQHVAZ])([^MLCQHVAZ]*)/g,
			(_, k: string, a: string) =>
				k +
				(a.match(/-?\d*\.?\d+/g) ?? [])
					.map((s, i) => {
						const v = +s;
						if (k === 'H') return X(v);
						if (k === 'V') return Y(v);
						if (k === 'A') return [v, v, v, v, flip ? 1 - v : v, X(v), Y(v)][i % 7];
						return i % 2 ? Y(v) : X(v);
					})
					.join(' ')
		);
	/** Mirror across x = 32. */
	const mx = (d: string) =>
		tf(
			d,
			(x) => n(64 - x),
			(y) => y,
			1
		);
	const ty = (d: string, dy: number) =>
		tf(
			d,
			(x) => x,
			(y) => n(y + dy)
		);
	const sym = (d: string) => d + mx(d);
	const cc = (x: number, y: number, r: number) => c(x, y, r) + c(64 - x, y, r);
	const ee = (x: number, y: number, rx: number, ry: number) => e(x, y, rx, ry) + e(64 - x, y, rx, ry);
	const star = (x: number, y: number, r: number, q = r * 0.2) =>
		`M${x} ${y - r}Q${x + q} ${y - q} ${x + r} ${y}Q${x + q} ${y + q} ${x} ${y + r}Q${x - q} ${y + q} ${x - r} ${y}Q${x - q} ${y - q} ${x} ${y - r}Z`;
	/** Vertical bars (for stripes and ribs; clipped by the part they sit in). */
	const bars = (x: number, step: number, k: number, w: number) =>
		[...Array(k)].map((_, i) => `M${n(x + i * step)} 0h${w}V64h-${w}Z`).join('');
	/** Checkerboard of s-sized squares from (x, y). */
	const checks = (x: number, y: number, cols: number, rows: number, s: number) => {
		let d = '';
		for (let r = 0; r < rows; r++)
			for (let q = r % 2; q < cols; q += 2) d += `M${x + q * s} ${n(y + r * s)}h${s}v${s}h-${s}Z`;
		return d;
	};
	/** Paisley drop with its tail up and to the right. */
	const drop = (x: number, y: number, r: number) =>
		`M${n(x + r)} ${y}A${r} ${r} 0 1 1 ${x} ${n(y - r)}Q${n(x + r * 0.5)} ${n(y - r * 2.2)} ${n(x + r * 1.7)} ${n(y - r * 2.3)}Q${n(x + r * 1.3)} ${n(y - r)} ${n(x + r)} ${y}Z`;

	function parse(src = ''): S[] {
		return src
			.split('\n')
			.map((l) => l.trim())
			.filter(Boolean)
			.map((l): S => {
				const [head, inner] = l.split('|');
				const t = head.trim();
				const i = t.indexOf(' ');
				const [k, w] = t.slice(0, i).split('/');
				const d = t.slice(i + 1);
				const p = k[0];
				if (p === '~' || p === '=')
					return { d, f: 'none', s: k.slice(1), w: +(w ?? 2.2), cap: p === '=' ? 'butt' : 'round' };
				if (p === '-') return { d, f: k.slice(1) };
				const dets = inner?.includes(':')
					? inner.split(';').map((q) => q.trim().split(':'))
					: inner
						? [['', inner.trim()]]
						: undefined;
				return { d, f: k, s: INK, w: +(w ?? 2), inner: dets?.map(([f, dd]) => [f || SH[k] || k, dd]) };
			});
	}

	/* ---------- the shared skin character ---------- */
	const HEAD = 'M32 11C46 11 52 18 52 31C52 44 45 51 32 51C19 51 12 44 12 31C12 18 18 11 32 11Z';
	const HEAD_SH =
		'M43.8 13.5C49 16.6 52 22.6 52 31C52 44 45 51 32 51C30.5 51 29 50.9 27.7 50.6C38.5 49.6 46.5 42.5 46.5 31C46.5 22.6 45.6 17.2 43.8 13.5Z';
	const TORSO = 'M4 66C4 56 13 50.5 24 50H40C51 50.5 60 56 60 66Z';
	const TORSO_SH = 'M46.3 50.9C54.2 52.9 60 58 60 66H51C51 60 49.6 55 46.3 50.9Z';
	const NECK = 'M22 50.2H42C40 54.5 36.5 56 32 56C27.5 56 24 54.5 22 50.2Z';
	const OPEN = `
#fff/1.8 ${ee(24.5, 31, 3.8, 4.5)}
-${INK} ${dots(25.3, 31.8, 2.4, 40.3, 31.8, 2.4)}
-#fff ${dots(26.3, 30.6, 0.95, 41.3, 30.6, 0.95)}`;
	const BROWS: Record<string, string> = {
		up: sym('M20.6 24.4Q24 22.2 27.8 23.4'),
		flat: sym('M20.8 23.6L27.8 23.2'),
		det: sym('M20.8 22.2L28 24.4'),
		smug: 'M20.8 23Q24.2 20.2 27.8 21.8M36.2 23.6L43.2 23.8'
	};
	const MOUTHS: Record<string, string> = {
		smile: `~${INK}/2.3 M28 41.2Q32 45 36 41.2`,
		grin: `${INK} M26.8 40.4Q32 42 37.2 40.4Q36.6 47 32 47Q27.4 47 26.8 40.4Z | #ff6b8a:M29 45.3Q32 43.3 35 45.3Q34 47 32 47Q30 47 29 45.3Z`,
		smirk: `~${INK}/2.3 M28.4 42.6Q32.6 44.2 36.6 40.4`,
		teeth: `${INK} M26.6 40.4Q32 41.6 37.4 40.4Q36.4 46.6 32 46.6Q27.6 46.6 26.6 40.4Z | #fff:M28 41.2Q32 42.2 36 41.2L35.6 43H28.4Z`,
		o: `${INK}/1.2 ${e(32, 43, 2.4, 2.9)}`
	};
	// Hair sits on the head; its shade is clipped to the hair, so one shade region serves every style.
	const HAIR_SH = 'M40.5 9C46.5 12.6 48.6 20 48.6 31V40H60V5Z';
	const FRINGE =
		'M12.2 29C10.8 17 18.6 9.2 32 9.2C45.4 9.2 53.2 17 51.8 29H49.4C49.2 24.4 48 21 45.6 18.6Q41.6 19.2 39.6 21.4L38.4 19.2Q33 19.6 30.4 21.8L29.6 19.4Q22 20.8 18.6 24.6L15.6 23.6L14.6 29Z';
	const BUZZ =
		'M13.2 25C12.6 15.4 20.4 10 32 10C43.6 10 51.4 15.4 50.8 25C48.6 21.8 41.6 18.8 32 18.8C22.4 18.8 15.4 21.8 13.2 25Z';
	const HAIRS: Record<string, string> = {
		fringe: FRINGE,
		swoop: mx(FRINGE),
		fringeLock: 'M44 12.8C38.6 14.4 33.4 16.8 29 20',
		swoopLock: mx('M44 12.8C38.6 14.4 33.4 16.8 29 20'),
		buzz: BUZZ,
		bun: BUZZ,
		spikes:
			'M12.4 26C11.4 18.6 13.6 13.6 17.4 11L22.4 5.8L24.6 9.6L30.4 3.8L32.6 8.8L39 4.6L40.4 9.8L47.4 8.2L46.4 12.6C49.8 15.8 51.6 20 51.4 26C48 21.4 41 18.8 32 18.8C23 18.8 16 21.4 12.4 26Z',
		// Sideburns under a hat.
		sides: sym('M12.4 28C11.8 24 12.6 20.6 15.2 18.6L18.6 21.2C16.6 23.2 16 25.6 16.2 28Z')
	};

	/* ---------- wearables (skin coordinates) ---------- */
	const CAP = `
#ff3d4f M11 24.3C10.5 11.8 19 4.3 32 4.3C45 4.3 53.5 11.8 53 24.3C40 21 24 21 11 24.3Z | M43.5 6.6C49.5 9.8 53.2 15.8 53 24.3C50.8 23.7 48.5 23.2 46 22.8C46.8 16.8 46 10.8 43.5 6.6Z
~#b81d33/1.3 M32 4.8V7.8M32 17.4V21.4M22.5 6.6C20 10.8 19.3 16.3 19.8 22.1
~#fff/1.8 M29.6 8.8V16A2.6 2.6 0 0 0 34.8 16V14.2L33.2 15.6
#ff3d4f/1.3 ${c(32, 4.6, 1.7)}
#d92843 M36 20C42.4 17.4 52.6 17.2 59.5 20.8C59.7 23.8 53.5 25.2 46.1 24.5C41.5 24 37.7 22.8 36 20Z | #a3122b:M37.5 21.6C42.4 23 50.7 24 59.6 22V26H37Z`;
	const LENS =
		'M16.8 28C16.8 26.6 18.2 26 20.6 26H28.4C30.2 26 31 27 30.6 28.8C29.8 33 28 36.2 24.4 36.2C19.8 36.2 16.8 32.6 16.8 28Z';
	const FRAME = sym(LENS) + 'M30.6 27.2H33.4M28.4 26H35.6' + sym('M16.8 27.8H12.4');
	const GLASSES = `
-#7fe0ff2e ${sym(LENS)}
~${INK}/5.2 ${FRAME}
~#ffc83d/2 ${FRAME}
~#ffffffd9/1.5 M19.2 29.8L22.6 27.8M34.8 29.8L38.2 27.8`;
	// One hood: the back is the silhouette, the front rim shares its colour and only the face opening is inked.
	const HOOD_BACK = `${HOODIE} M6 58C3.6 30 14.5 6 32 6C49.5 6 60.4 30 58 58C50 61 14 61 6 58Z | M47.6 10.2C54.4 17.6 57 32 56 60H64V0Z`;
	const OPENING =
		'M14.4 48C13 38 14 31 16 26C19 18.6 25 14.6 32 14.6C39 14.6 45 18.6 48 26C50 31 51 38 49.6 48';
	const STRINGS = 'M27 53.6V61M37 53.6V62';
	const HOOD = `
~#0b123859/5 M13.9 40C13.8 34 14.6 29.6 16 26C19 18.6 25 14.6 32 14.6C39 14.6 45 18.6 48 26C49.4 29.6 50.2 34 50.1 40
-${HOODIE} M9.8 44C8.4 24.5 18 9.6 32 9.6C46 9.6 55.6 24.5 54.2 44L49.6 48C51 38 50 31 48 26C45 18.6 39 14.6 32 14.6C25 14.6 19 18.6 16 26C14 31 13 38 14.4 48Z
~${INK}/2 ${OPENING}
~${INK}/5.1 ${STRINGS}
~${BONE}/1.9 ${STRINGS}
~#c6ff3a/2 M27 60.2V61.4M37 61.2V62.4`;
	const CROWN = `
#ffd23f M18.5 21.4L16.3 10.8L20.8 9.8L21.2 12.1L23.5 11.6L24 13.9L26.2 13.4L25.7 11.1L28 10.7L27 6.2L31.5 5.2L32.5 9.7L34.7 9.2L35.2 11.5L37.5 11L37 8.8L39.2 8.3L38.8 6L43.3 5.1L45.5 15.6Z | #f5a623:M34.9 -1.5L41.7 -3L45.7 15.6L38.8 17ZM17.6 18.1L45 12.3L45.7 15.6L18.3 21.4Z; #fff3b0:M17.7 11.7L19 11.4L20.1 16.3L18.7 16.6ZM28.4 7.1L29.8 6.8L30.8 11.6L29.5 11.9Z
#ff3d71/1.2 M28 9.3L31.9 8.5L32.8 12.4L28.8 13.2Z
-#c77d00 M23.3 17.9L25.2 17.5L25.6 19L23.6 19.5ZM30.5 16.4L32.5 15.9L32.8 17.5L30.9 17.9ZM37.8 14.8L39.7 14.4L40.1 16L38.1 16.4Z`;
	const BAND = 'M10.6 30V27C10.6 15 20 7.6 32 7.6C44 7.6 53.4 15 53.4 27V30';
	const CUP =
		'M8.5 26.5H13A3 3 0 0 1 16 29.5V39.5A3 3 0 0 1 13 42.5H8.5A3 3 0 0 1 5.5 39.5V29.5A3 3 0 0 1 8.5 26.5Z';
	const BOOM = 'M10.4 42C10.8 47 16 47.8 23.4 45.8';
	const HEADSET = `
~${INK}/6.8 ${BAND}
~#c6ff3a/3.6 ${BAND}
#2a3050 ${sym(CUP)} | #c6ff3a:${sym('M7.6 29.4H10.6V39.6H7.6Z')}
~${INK}/5.4 ${BOOM}
~#2a3050/2.2 ${BOOM}
#c6ff3a/1.5 ${c(25.2, 45.4, 2.4)}`;
	const BEANIE = `
#ff7a1a M13 20C12.6 11.6 20.6 6.6 32 6.6C43.4 6.6 51.4 11.6 51 20Z | :M43.4 8.6C48.6 11.4 51.2 15.4 51 20H46.4C46.4 15.4 45.4 11.4 43.4 8.6Z; #d65a00:${bars(20, 6, 5, 1.3)}
#ff7a1a M10.8 18C19 15.8 45 15.8 53.2 18L52.7 24C45 22 19 22 11.3 24Z | :M46.6 16.6C49.4 16.9 51.7 17.4 53.2 18L52.7 24C50.9 23.4 48.6 23 46.2 22.6Z; #d65a00:${bars(14.6, 5, 8, 1.2)}
#c6ff3a/1.2 M42 18.4H47.2V22.2H42Z
#fff3d6/1.4 ${c(29.8, 7.6, 2.6)}
#fff3d6/1.4 ${c(34.2, 7.4, 2.6)} | #ecd3a0:M35.6 5.6H38V10H35.6Z
#fff3d6/1.4 ${c(32, 6, 2.5)} | #ecd3a0:M33.6 3H36V9H33.6Z`;
	const SCARF_RED = '#ff4757';
	const SCARF = `
${SCARF_RED} M22 53.6L30.2 54L31 59.4L22.6 59.8Z | #fff6e5:M0 55.6H64V57.4H0Z
~#fff6e5/1.3 M23.8 60.4V61.2M26.4 60.4V61.2M29 60.2V61
${SCARF_RED} M12.5 49.5C20 45 44 45 51.5 49.5C53 52.5 51.6 56 48.5 57C40 54.2 24 54.2 15.5 57C12.4 56 11 52.5 12.5 49.5Z | :M44.4 46.8C48 47.4 50.2 48.4 51.5 49.5C53 52.5 51.6 56 48.5 57C46.6 56.4 44.6 55.9 42.6 55.5Z; #fff6e5:${bars(17.4, 8, 5, 3.6)}
${SCARF_RED} ${e(25.4, 53.2, 4.4, 3.4)} | M27.6 48H31V58H27.6Z`;
	const SHADES = `
#141829 M30 26.6H34V29.2H30Z
~${INK}/2.6 ${sym('M15 27.4H12.2')}
#141829 ${sym('M14.8 25.6H31V30.6C31 34.2 28.6 36.4 24.8 36.4H22.4C18 36.4 15.4 34 15.2 30Z')} | #3b4472:M19 35.9L25.6 25.8H28.4L21.8 36.3ZM36.6 35.9L43.2 25.8H46L39.4 36.3Z
~#ffffffd9/1.4 M18 29.2L19.8 27.8M35.6 29.2L37.4 27.8`;
	const BUCKET = `
#c6ff3a M15.4 16C15.4 9.6 22.4 5.2 32 5.2C41.6 5.2 48.6 9.6 48.6 16Z | :M40.6 6.6C45.6 8.6 48.6 12 48.6 16H44.6C44.6 12 43.2 8.8 40.6 6.6Z; #ff6b35:M0 10.6H64V14.2H0Z; ${INK}:M0 10H64V11H0ZM0 13.8H64V14.8H0Z
#c6ff3a M9 22C10.6 17.2 18 14.6 32 14.6C46 14.6 53.4 17.2 55 22C55.2 24.4 50.6 24.8 47.6 23.4C42 21.4 22 21.4 16.4 23.4C13.4 24.8 8.8 24.4 9 22Z | :M46.6 15.8C50.6 17 53.6 19.4 55 22C55.2 24.4 50.6 24.8 47.6 23.4C48.6 21 48.2 18.2 46.6 15.8Z
~#7fb800/1.2 M13 20.6C17 18.2 24 17.4 32 17.4C40 17.4 47 18.2 51 20.6
~#ffd23f/1.4 M42.4 11.4L39.6 8.6M43.4 11L44.6 7.8
#ff3d71/1.2 ${e(42.6, 12.4, 1.7, 2.2)}
~${INK}/1.3 M42.6 14.8V16.4A1.2 1.2 0 0 1 40.2 16.4`;
	const BANDANA = `
#ff2e4d M54.2 20.6C55.6 19 57 18.6 57.8 18.8C58 20.8 57 22.2 55.4 23ZM54.4 24.6C57.4 25.4 59 27 59.8 29.4C57.4 30 55.2 28.8 53.8 26.6Z
#ff2e4d M11.6 25C11 12.5 19.5 6 32 6C44.5 6 53 12.5 52.4 25C41 20.6 23 20.6 11.6 25Z | :M44.4 8.6C49.6 11.8 52.7 17.6 52.4 25C50.4 24.2 48.2 23.6 46 23.1C46.8 17.6 46.2 12.4 44.4 8.6Z; #fff:${drop(20.4, 15.6, 1.8)}${drop(30.6, 11.8, 1.9)}${drop(41, 14.4, 1.8)}${drop(26.4, 18.6, 1.1)}${drop(36, 18.4, 1.1)}
~#fff/1.6 M14.4 22.4C24 19.2 40 19.2 49.6 22.4
#ff2e4d ${c(52.6, 22.8, 3.2)}`;
	const BERET = `
#2f6bff M12.6 21.2C10.6 13.7 19 7.2 32 6.7C45 6.2 56.4 10.7 56.2 17.6C56.1 21.6 52 23.6 47 22.6C39 21 24 21 17 23C14.6 23.6 13 22.6 12.6 21.2Z | M44.6 7.9C51.6 9.7 56.3 13.1 56.2 17.6C56.1 21.6 52 23.6 47 22.6C49.5 19.2 48.6 12.4 44.6 7.9Z
~${INK}/2.4 M30.6 6.8Q30 4.6 31.4 3`;
	const BRETON = `#24306e:M0 58.6Q32 55.4 64 58.6V60.8Q32 57.6 0 60.8ZM0 63.4Q32 60.2 64 63.4V65.6Q32 62.4 0 65.6Z`;

	/** disc, body, 'shirt [inner]', 'eyes brows mouth hair? hairColour?', headwear, other wearables, behind-the-body part */
	type Skin = [string, string, string, string, string?, string?, string?];
	const SKINS: Record<string, Skin> = {
		'default-1': ['#ffd23f', '#4ea8ff', BONE, `open up smile fringe ${DARK}`],
		'default-2': ['#ff5cc8', '#3ddc84', '#ffd23f', `open det grin spikes ${DARK}`],
		'default-3': ['#4cc3ff', '#ff9f43', BONE, `happy - grin bun ${BROWN}`],
		'cap-red': ['#2ee6a6', '#b69cff', BONE, `open flat grin sides ${DARK}`, CAP],
		'glasses-gold': ['#ff6b35', '#34d6c4', '#4cc3ff', 'open up smirk swoop #f4ecd8', '', GLASSES],
		'hoodie-black': ['#c6ff3a', '#ffd23f', HOODIE, 'chill flat smile', '', HOOD, HOOD_BACK],
		'crown-pixel': ['#7c6cff', '#ff7eb6', BONE, `open smug smirk buzz ${DARK}`, CROWN],
		'headset-neon': ['#ff3d71', '#7fe0ff', HOODIE, `open flat teeth buzz ${BROWN}`, '', HEADSET],
		'beanie-orange': ['#1fd1e0', '#3ddc84', BONE, `open up grin sides ${DARK}`, BEANIE],
		'scarf-striped': ['#ff9f43', '#34d6c4', HOODIE, 'open flat smirk fringe #ff7a1a', '', SCARF],
		'shades-black': ['#c6ff3a', '#ff7eb6', BONE, 'none smug smirk spikes #ffd23f', '', SHADES],
		'bucket-hat': ['#9b8cff', '#4ea8ff', BONE, `open up o sides ${DARK}`, BUCKET],
		'bandana-red': ['#ffd23f', '#7fe0ff', BONE, `chill det grin sides ${DARK}`, BANDANA],
		'beret-blue': ['#2ee6a6', '#ff9f43', `${BONE} ${BRETON}`, `open det smirk sides ${BROWN}`, BERET]
	};

	function skinArt([disc, body, shirt, face, hw = '', acc = '', back = '']: Skin): Art {
		const [eyes, brows, mouth, hair = '', hc = DARK] = face.split(' ');
		const [col, pat] = shirt.split(/ (.*)/);
		const EYES: Record<string, string> = {
			open: OPEN,
			chill: `${OPEN}
-${body} ${sym('M20.2 30.2C20.2 24.6 28.8 24.6 28.8 30.2Z')}
~${INK}/1.8 ${sym('M20.6 30.1Q24.5 31 28.4 30.1')}`,
			happy: `~${INK}/2.6 ${sym('M20.8 32.4Q24.5 27.6 28.2 32.4')}`
		};
		const hairPart = (d: string) => `${hc} ${d} | ${SH[hc]}:${HAIR_SH}`;
		return {
			disc,
			under: [
				back,
				`${col} ${TORSO} | :${TORSO_SH}${pat ? '; ' + pat : ''}`,
				`-${SH[col]} ${NECK}`,
				`${body} ${cc(12.5, 33, 4.6)}`,
				`${body} ${HEAD} | ${HEAD_SH}`,
				'~#ffffff73/2.6 M17.4 24.4C17.8 19.4 20.8 15.6 25.4 14.6',
				hair === 'bun' ? hairPart(c(32, 8.4, 4.4)) : '',
				hair ? hairPart(HAIRS[hair]) : '',
				hair === 'bun' ? `#ff3d71/1.2 ${e(32, 10.6, 3.4, 1.3)}` : '',
				hair && hair !== 'sides' ? '~#ffffff38/1.4 M18.4 17.2C21 13.6 25.4 11.6 30 11.2' : '',
				hair === 'fringe' || hair === 'swoop' ? `~${SH[hc]}/1.3 ${HAIRS[hair + 'Lock']}` : '',
				`~${INK}/1.8 M32.6 34.4Q34.8 37.2 31.8 37.6`
			].join('\n'),
			eyes: EYES[eyes] ?? '',
			over: [MOUTHS[mouth], acc].join('\n'),
			hw,
			// Brows go on top of headwear, a little lower under a brim.
			brow: BROWS[brows] ? `~${INK}/2.4 ${ty(BROWS[brows], hw ? 0.6 : 0)}` : '',
			hat: [32, 24, 1],
			// With a headset the handle swings down so it clears the ear cup.
			eye: [39.5, 31, 1, 1, acc === HEADSET ? 24 : 0],
			pin: [45.5, 51.5, 1.05]
		};
	}

	/* ---------- animals ---------- */
	const STRIPE =
		'M17.2 18.4C20.2 15.6 23 14.6 24.6 14.4C27 19 28.4 25 28.6 31C28.8 36.6 28.8 41.6 30 46C27 46.4 24.4 43.4 23 39.4C21 34.4 18.4 27.4 16.6 22.6C16 21 16.2 19.4 17.2 18.4Z';
	const TAIL = 'M47 64L53 59.5L56.5 53.5L58.3 46.5L58.8 39.5L58.2 32.5L56.6 25.5L53.8 19.5L49.5 14.5';

	const ANIMALS: Record<string, Art> = {
		catfish: {
			disc: '#c6ff3a',
			under: `
#5a78e6 ${sym('M11 44C5 43 2.5 48 3.5 52C7 51.5 10 49 12.5 46.5Z')}
#7b9cff M7.5 40C7.5 27 18 18.5 32 18.5C46 18.5 56.5 27 56.5 40C56.5 49.5 46.5 55.5 32 55.5C17.5 55.5 7.5 49.5 7.5 40Z | :M45 21.4C52 25 56.5 31.4 56.5 40C56.5 45 53.6 49 48.6 51.8C51 47.6 51.8 43.4 51.6 39C51.2 31.4 49 25.6 45 21.4Z; #dfe8ff:M9 44C14 49.5 22 51 32 51C42 51 50 49.5 55 44C54 51 45 55.5 32 55.5C19 55.5 10 51 9 44Z
-#5a78e6 ${dots(17.6, 28, 1.4, 21.6, 24.4, 1, 44.6, 25, 1.2, 47.4, 29.4, 1.5, 40.4, 22.4, 0.9)}
~${INK}/2.4 M17 41.5C23 45.8 41 45.8 47 41.5
~${INK}/2.2 ${sym('M17.5 41.4C11.4 40.8 6.6 43.4 4 48.8M26.6 45.6C25.6 49 23.8 51.4 21.4 53M25.4 38.6C21 36 15.6 35.8 11.6 38.4')}`,
			eyes: `
#fff/1.6 ${ee(20.5, 30.5, 3.6, 3.8)}
-${INK} ${dots(21.2, 31, 2.1, 44.2, 31, 2.1)}
-#fff ${dots(22, 30.2, 0.8, 45, 30.2, 0.8)}`,
			hat: [32, 22.5, 0.85],
			eye: [43.5, 30.5, 0.7],
			pin: [44, 50.5, 1]
		},
		mole: {
			disc: '#ffd23f',
			under: `
#7f74d6 M9.5 46C9.5 28 19 16 32 16C45 16 54.5 28 54.5 46C54.5 58 44.5 64 32 64C19.5 64 9.5 58 9.5 46Z | M44.4 19.8C50.8 25.4 54.5 34.4 54.5 46C54.5 53 51 58 45 61C49 54 50 46 49.6 38C49.2 30.4 47.4 24.4 44.4 19.8Z
~${INK}/2 M29 16.4C29.6 13.6 31 12.4 32.6 12M33.4 16.2C34.2 14 35.6 13.2 37 13.4
-#ff8fb166 ${cc(19.5, 37.5, 2.8)}
~${INK}/1.3 ${sym('M24.5 40.5L17.5 39.2M24.8 42.6L18 44.2')}
#fff6e5/1.4 M29.8 45H34.2V48.4C34.2 49.2 33.6 49.6 32.9 49.6H31.1C30.4 49.6 29.8 49.2 29.8 48.4Z
~${INK}/1.2 M32 45.4V49.4
#ff8fb1 M32 34C37 34 39.6 37 39.6 40C39.6 43.4 36 45.4 32 45.4C28 45.4 24.4 43.4 24.4 40C24.4 37 27 34 32 34Z | #c2456e:${cc(29.4, 40, 1.3)}
#ffb3c7 ${sym('M7.5 60C6 53.5 10 49 15 49.5C19.5 50 21 54 19.6 57.6C18.2 61.4 9.5 64 7.5 60Z')}
#fff6e5/1.2 ${sym('M10 50.6L9 46.6L12.4 49.4ZM13.6 49.6L13.6 45.4L16.4 49.2ZM17.2 50.2L18.6 46.4L19.6 51Z')}`,
			eyes: `
-${INK} ${ee(24, 30.5, 2.1, 2.5)}
-#fff ${dots(24.8, 29.6, 0.75, 40.8, 29.6, 0.75)}`,
			over: `~${INK}/1.6 ${sym('M21 26.4Q24 24.8 27 25.8')}`,
			hat: [32, 23.5, 0.88],
			eye: [40, 30.5, 0.62],
			pin: [32, 54.6, 0.95]
		},
		tapir: {
			disc: '#ff6b35',
			under: `
#f2f4ff M1 66C2 57 11 52 22 51.4H42C53 52 62 57 63 66Z | M50 53.4C57 55.8 62 60 63 66H54C54 61 52.6 56.6 50 53.4Z
#3f4a85 ${cc(17, 17.6, 6.2)} | #2e3768:${cc(17.6, 18.4, 3.4)}
~#f2f4ff/1.6 ${sym('M12.7 15.9A4.6 4.6 0 0 1 16.7 13')}
#3f4a85 M14 31C14 19.5 22 13 32 13C42 13 50 19.5 50 31C50 37.5 47 41.5 42.4 43.6L41.6 51.4C41.4 55.4 37.6 57.4 32 57.4C26.4 57.4 22.6 55.4 22.4 51.4L21.6 43.6C17 41.5 14 37.5 14 31Z | M42.5 15.6C47.4 19 50 24.4 50 31C50 37.5 47 41.5 42.4 43.6L41.6 51.4C41.4 55.4 37.6 57.4 32 57.4C35.6 56.4 37.6 54.6 37.8 51.2L38.6 43C43 40.8 45.6 36.8 45.6 30.6C45.6 24.6 44.6 19.6 42.5 15.6Z
~#ffffff2e/2 M19 22C21 17.5 25 15.5 29 15
~#232a55/1.3 M25.2 46.8C29.4 48.2 34.6 48.2 38.8 46.8M25.6 50.4C29.4 51.6 34.6 51.6 38.4 50.4
-#151a3a ${e(29.2, 55, 1.4, 1)}${e(34.8, 55, 1.4, 1)}`,
			eyes: `
#fff/1.4 ${ee(24, 29, 3, 3.2)}
-${INK} ${dots(24.4, 29.6, 1.7, 40.4, 29.6, 1.7)}
-#fff ${dots(25.1, 28.7, 0.65, 41.1, 28.7, 0.65)}`,
			hat: [32, 21.5, 0.82],
			eye: [40, 29, 0.6],
			pin: [45.5, 51.5, 1]
		},
		badger: {
			disc: '#ff5cc8',
			under: `
#9aa6d6 ${TORSO} | ${TORSO_SH}
#1d2347 ${cc(15, 19.5, 5.2)} | #9aa6d6:${cc(15.4, 19.8, 2.4)}
#f7f7fb M11 34C11 20.5 20 12.5 32 12.5C44 12.5 53 20.5 53 34C53 46.5 43.5 55.5 32 55.5C20.5 55.5 11 46.5 11 34Z | :M44.6 16.2C50 20.4 53 26.6 53 34C53 46.5 43.5 55.5 32 55.5C30.4 55.5 28.8 55.3 27.4 55C38.6 53 47.6 44.6 47.6 33.4C47.6 26 46.6 20.4 44.6 16.2Z; #1d2347:${sym(STRIPE)}
#1d2347/1.4 M28 46.2C28 44.2 30 43.2 32 43.2C34 43.2 36 44.2 36 46.2C36 48.4 34 50.2 32 50.2C30 50.2 28 48.4 28 46.2Z
-#ffffff80 ${e(30.8, 45.1, 1.2, 0.7)}
~#1d2347/1.4 M32 50.2V51.6M32 51.6Q30 53.4 28.4 52.2M32 51.6Q34 53.4 35.6 52.2`,
			eyes: `
#fff/1.2 ${ee(24.2, 32, 2.8, 3.1)}
-${INK} ${dots(24.6, 32.5, 1.7, 40.2, 32.5, 1.7)}
-#fff ${dots(25.3, 31.6, 0.65, 40.9, 31.6, 0.65)}`,
			hat: [32, 21, 0.9],
			eye: [39.8, 32, 0.6],
			pin: [45, 51.5, 1]
		},
		lemur: {
			disc: '#ff3d71',
			under: `
~${INK}/9.6 ${TAIL}
~#f7f7fb/7 ${TAIL}
=#1d2347/7 M53 59.5L56.5 53.5M58.3 46.5L58.8 39.5M58.2 32.5L56.6 25.5M53.8 19.5L49.5 14.5
#b4bce0 ${sym('M15.4 25L13.2 10.4L25.6 17Z')} | #1d2347:${sym('M16.4 21.8L15 13.6L21.8 17.4Z')}
#b4bce0 ${TORSO} | ${TORSO_SH}
#b4bce0 M11 34C11 21 20 14 32 14C44 14 53 21 53 34C53 46.5 44 55 32 55C20 55 11 46.5 11 34Z | #f7f7fb:M15.4 30C16.4 22 23.6 18.6 32 18.6C40.4 18.6 47.6 22 48.6 30C48.6 36.4 42.6 40.4 39.6 44.2C37.4 47.6 35.2 51.6 32 51.6C28.8 51.6 26.6 47.6 24.4 44.2C21.4 40.4 15.4 36.4 15.4 30Z; #1d2347:${sym('M16.8 29.4C17.6 25.6 21.6 25 25.8 25.8C29.8 26.8 31 30.8 30.2 34.8C28.8 38.2 25.2 39.2 22 37.4C19 35.6 16.4 32.6 16.8 29.4Z')}M30.2 36H33.8L34.6 45C34.2 47.6 29.8 47.6 29.4 45Z
#1d2347/1.2 M29.4 45.4C29.4 44 30.6 43.4 32 43.4C33.4 43.4 34.6 44 34.6 45.4C34.6 46.8 33.4 47.8 32 47.8C30.6 47.8 29.4 46.8 29.4 45.4Z
~#1d2347/1.3 M32 47.8V49.2M32 49.2Q30.4 50.6 29 49.6M32 49.2Q33.6 50.6 35 49.6`,
			eyes: `
#ffb02e/1.4 ${ee(23.8, 31.8, 3.7, 3.7)}
-${INK} ${dots(24.2, 32.2, 1.9, 40.6, 32.2, 1.9)}
-#fff ${dots(25, 31.2, 0.8, 41.4, 31.2, 0.8)}`,
			hat: [32, 22, 0.9],
			eye: [40.2, 31.8, 0.75],
			pin: [45, 51.5, 1]
		},
		lynx: {
			disc: '#4cc3ff',
			under: `
#f2a94e ${sym('M15 27L17 8.6L29 17.6Z')} | #2a2f55:${sym('M16.4 23L17.6 13L24.6 18.2Z')}
~${INK}/2.6 ${sym('M17 8.8L16.8 5.6')}
#f2a94e ${TORSO} | :${TORSO_SH}; #fff1dc:M24 50H40C38 56 35 58 32 58C29 58 26 56 24 50Z
#f2a94e M10.6 34C10.6 21 20 14 32 14C44 14 53.4 21 53.4 34L59.2 43.6L52 44.6C48 51.6 41 55.8 32 55.8C23 55.8 16 51.6 12 44.6L4.8 43.6Z | :M45 17.4C50.4 21.4 53.4 27 53.4 34L59.2 43.6L52 44.6C48 51.6 41 55.8 32 55.8C30.6 55.8 29.2 55.7 27.8 55.5C38.6 53.6 46.4 46 47.6 36.6C48.4 29.4 47.6 22.4 45 17.4Z; #fff1dc:M21.6 42.6C21.6 37.6 26.6 35.4 32 37.4C37.4 35.4 42.4 37.6 42.4 42.6C42.4 48.6 37.4 52.6 32 52.6C26.6 52.6 21.6 48.6 21.6 42.6Z${sym('M12.6 44.4L6.6 43.6L12 39.2Z')}
-#c66f1a ${dots(24, 21, 1.3, 40, 21, 1.3, 28.4, 18.8, 1, 35.6, 18.8, 1)}${cc(17.8, 30, 1.1)}${cc(16.6, 35, 0.9)}
~#c66f1a/1.4 M30.2 16.6V21.4M33.8 16.6V21.4
~#ffffffb3/1.2 ${sym('M21.4 43.4L14.6 42.4M21.8 45.4L15.6 47')}
#e8687a/1.3 M29.2 38.6H34.8L32 41.8Z
~${INK}/1.5 M32 41.8V43.6M32 43.6C30.6 45.2 28.6 45.2 27.6 44M32 43.6C33.4 45.2 35.4 45.2 36.4 44`,
			eyes: `
#d4f05a/1.5 ${sym('M19.4 31C21 27.6 27.4 27.6 29 31C27.4 34.4 21 34.4 19.4 31Z')}
-${INK} ${e(24.2, 31, 1.1, 2.8)}${e(39.8, 31, 1.1, 2.8)}
-#fff ${dots(25.4, 29.8, 0.7, 41, 29.8, 0.7)}`,
			over: `~${INK}/1.4 ${sym('M19.4 31L16.6 29.4')}`,
			hat: [32, 22.5, 0.9],
			eye: [39.8, 31, 0.75],
			pin: [45, 51.5, 1]
		},
		carp: {
			disc: '#2ee6a6',
			under: `
#f2721f ${sym('M9.4 41C3.4 39.6 1.6 45 3 49C6.4 48.6 9 46.6 10.6 44.4Z')}
#f2721f M24.6 15.4C26.4 7.4 33.6 4 41.4 6.6C38.8 9.6 37.8 12.6 37.6 15.4Z
~#c4500f/1.2 M28.6 13.6L30 8.4M33 13.4L34.6 7.4
#ff8a3d M8 35C8 21 19 13 32 13C45 13 56 21 56 35C56 48.5 45 56.5 32 56.5C19 56.5 8 48.5 8 35Z | :M45 16.4C51.6 21 56 27.6 56 35C56 48.5 45 56.5 32 56.5C30.6 56.5 29.2 56.4 27.8 56.2C40.6 54.4 50.4 46.2 50.4 34.4C50.4 27.2 48.4 21 45 16.4Z; #ffc38a:M14.6 46C19 51.2 25 53.6 32 53.6C39 53.6 45 51.2 49.4 46C46.6 52.6 39.8 56.5 32 56.5C24.2 56.5 17.4 52.6 14.6 46Z
~#d4560f/1.3 M18 23.4Q21.4 20 24.8 23.4Q28.4 19.8 32 23.4Q35.6 19.8 39.2 23.4Q42.6 20 46 23.4M21.4 18.4Q24.8 15 28.2 18.4Q32 14.6 35.8 18.4Q39.2 15 42.6 18.4
~#d4560f/1.4 ${sym('M16.4 37C18 42.4 21.6 46.4 26 48.4')}
~${INK}/1.8 ${sym('M26 44.6C23.4 45.4 21.8 47.6 21.6 50.6')}
#ff5e6c ${e(32, 45, 6.2, 4.6)} | #7a1f3d:${e(32, 45.6, 3.4, 2.4)}`,
			eyes: `
#fff/1.6 ${ee(19.6, 30, 4.6, 4.8)}
-#ffb02e ${dots(20.2, 30.4, 3.3, 44.8, 30.4, 3.3)}
-${INK} ${dots(20.4, 30.6, 2.2, 45, 30.6, 2.2)}
-#fff ${dots(21.4, 29.4, 1, 46, 29.4, 1)}`,
			hat: [32, 20.5, 0.92],
			eye: [44.4, 30, 0.88],
			pin: [43, 51, 1]
		},
		owl: {
			disc: '#7c6cff',
			under: `
#e8924a ${sym('M14.4 25L14 9.6L25.6 16.4Z')} | #c87332:${sym('M15.6 21.8L15.4 13L21.6 17.2Z')}
#e8924a M10 37C10 22 19.5 13.5 32 13.5C44.5 13.5 54 22 54 37C54 52 44.5 62 32 62C19.5 62 10 52 10 37Z | :${sym('M10.6 42C11.6 50 16 56.6 22 59.8C17.6 53.6 16 46.6 16.6 40.6C14 41.4 12 41.8 10.6 42Z')}; #fff1dc:M22 50C24 46 28 44 32 44C36 44 40 46 42 50C43 54.6 38.6 60.6 32 62C25.4 60.6 21 54.6 22 50Z
~#c87332/1.3 M27.2 51.4L29.6 53.4L32 51.4L34.4 53.4L36.8 51.4M29.6 56.4L32 58.4L34.4 56.4
#fff1dc M32 25C29 22.4 26.6 21.8 23.6 21.8C18 21.8 13.8 26.4 13.8 32C13.8 37.6 18 42.2 23.6 42.2C27 42.2 30 40.6 32 38.2C34 40.6 37 42.2 40.4 42.2C46 42.2 50.2 37.6 50.2 32C50.2 26.4 46 21.8 40.4 21.8C37.4 21.8 35 22.4 32 25Z
-#c87332 M19.4 23.4L32 27.6L44.6 23.4L45.2 26L32 30.8L18.8 26Z
#ffd23f/1.4 M29.4 37L34.6 37L32 43.2Z`,
			eyes: `
#ffb02e/1.6 ${ee(23.6, 32, 5, 5)}
-${INK} ${dots(24, 32.4, 2.9, 40.8, 32.4, 2.9)}
-#fff ${dots(25.2, 31, 1.1, 42, 31, 1.1)}`,
			hat: [32, 21.5, 0.92],
			eye: [40.4, 32, 1],
			pin: [40, 53, 1]
		}
	};

	/* ---------- cosmetics ---------- */
	// Deerstalker in skin coordinates, anchored at the brim centre (32, 24): ear flaps, plaid, front peak.
	const PLAID = `#b8783a:${checks(8, 1.8, 12, 9, 4)}`;
	const DHAT = parse(`
#e0a458 ${sym('M12.2 22.4C11 27 11.6 31.6 14.4 34.6L18.2 33.2C16.8 29.8 16.8 26 17.8 22.4Z')} | ${PLAID}
#e0a458 M12 24C11 13 20 5.8 32 5.8C44 5.8 53 13 52 24C42 21.4 22 21.4 12 24Z | ${PLAID}; #7a3f0a33:M43.8 8.2C50 11.6 53 17 52 24C50 23.5 48 23.1 45.8 22.8C46.4 17.4 45.8 12 43.8 8.2Z
#c98a3e M19.5 22.6C25 21.2 39 21.2 44.5 22.6C43.8 25 38.5 25.6 32 25.6C25.5 25.6 20.2 25 19.5 22.6Z | #a8682a:M19 24H45V26H19Z
#c98a3e/1.3 ${c(32, 6, 1.6)}`);
	// Magnifying glass centred on (0, 0): handle behind, the eye it magnifies, then the ring.
	const MAG_H = parse(`
~${INK}/6.6 M5 5L12.6 12.6
~#2a3050/3.4 M8.4 8.4L12.6 12.6
~#ffc83d/3.4 M5 5L8.4 8.4`);
	const MAG_EYE = parse(`
-#fff ${c(0, 0, 5)}
-${INK} ${c(0.9, 0.9, 3.1)}
-#fff ${c(2.2, -0.5, 1.2)}`);
	const MAG = parse(`
-#fff2a833 ${c(0, 0, 6)}
~${INK}/5.8 ${c(0, 0, 7)}
~#ffc83d/2.6 ${c(0, 0, 7)}
~#ffffffd9/1.4 M-3 -1.2A3.2 3.2 0 0 1 -1.2 -3`);
	const SHIELD = 'M0 -6L5.2 -4V0.6C5.2 3.9 3 6.1 0 7.2C-3 6.1 -5.2 3.9 -5.2 0.6V-4Z';
	const PIN = parse(`
~#fff/4.4 ${SHIELD}
#ffc83d ${SHIELD} | #2f6bff:M0 -3.4L3 -2.3V0.6C3 2.6 1.8 4 0 4.7C-1.8 4 -3 2.6 -3 0.6V-2.3Z
~#fff/1.6 M-1.6 0.5L-0.4 1.8L1.8 -0.8`);
	const STARS = parse(`#ffe066/1.4 ${star(53.5, 10.5, 6.4)}\n#ffe066/1.4 ${star(9.5, 51, 4)}`);

	const cache: Record<string, Built> = {};
	function build(kind: string, id: string): Built {
		const key = kind + ':' + id;
		if (!cache[key]) {
			// Unknown ids (e.g. a skin the catalogue added later) get one of the default skins.
			const fallback = `default-${([...id].reduce((s, ch) => s + ch.charCodeAt(0), 0) % 3) + 1}`;
			const a = (kind === 'animal' && ANIMALS[id]) || skinArt(SKINS[id] ?? SKINS[fallback]);
			cache[key] = {
				...a,
				under: parse(a.under),
				eyes: parse(a.eyes),
				over: parse(a.over),
				hw: parse(a.hw),
				brow: parse(a.brow)
			};
		}
		return cache[key];
	}
</script>

<script lang="ts">
	import type { Avatar } from '$lib/api/types';
	import { cosmeticLabel } from '$lib/content/catalog';

	interface Props {
		avatar: Avatar | { kind: 'photo' } | null | undefined;
		size?: number;
		cosmetics?: string[];
		class?: string;
		title?: string;
		blink?: boolean;
	}
	let { avatar, size = 48, cosmetics = [], class: klass = '', title, blink = true }: Props = $props();
	const uid = $props.id();

	const id = $derived(avatar && 'id' in avatar ? avatar.id : 'default-1');
	const a = $derived(build(avatar?.kind ?? 'skin', id));
	const has = (k: string) => cosmetics.includes(k);
	// Without a title the avatar sits next to a nickname, so it stays decorative for screen readers.
	const label = $derived([title, ...cosmetics.map(cosmeticLabel)].filter(Boolean).join(', '));
	// Stagger blinking so a lobby full of avatars doesn't blink in sync.
	const delay = $derived(((id.charCodeAt(0) * 7 + id.length * 13) % 50) / 10);
</script>

<span class="relative inline-block shrink-0 {klass}" style="width:{size}px;height:{size}px">
	<svg
		viewBox="0 0 64 64"
		width={size}
		height={size}
		role={label ? 'img' : undefined}
		aria-label={label || undefined}
		aria-hidden={label ? undefined : 'true'}
		class="block"
		class:blinky={blink}
		style="--blink-delay:{delay}s"
	>
		{#snippet draw(list: S[], k: string)}
			{#each list as p, i (i)}
				{#if p.inner}
					<path d={p.d} fill={p.f} />
					<clipPath id="{uid}{k}{i}"><path d={p.d} /></clipPath>
					<g clip-path="url(#{uid}{k}{i})">
						{#each p.inner as [f, d], j (j)}<path {d} fill={f} />{/each}
					</g>
					<path d={p.d} fill="none" stroke={INK} stroke-width={p.w} />
				{:else}
					<path d={p.d} fill={p.f} stroke={p.s} stroke-width={p.w} stroke-linecap={p.cap} />
				{/if}
			{/each}
		{/snippet}
		<defs><clipPath id={uid}><circle cx="32" cy="32" r="32" /></clipPath></defs>
		<circle cx="32" cy="32" r="32" fill={a.disc} />
		<circle cx="32" cy="32" r="25.5" fill="none" stroke="#fff" stroke-opacity=".22" stroke-width="2" />
		<g clip-path="url(#{uid})" stroke-linejoin="round" fill-rule="evenodd">
			{@render draw(a.under, 'u')}
			<g class="eyes">{@render draw(a.eyes, 'e')}</g>
			{@render draw(a.over, 'o')}
			{@render draw(a.hw, 'w')}
			{@render draw(a.brow, 'b')}
			{#if has('detectiveHat') && !a.hw.length}
				<g transform="translate({a.hat[0]} {a.hat[1]}) scale({a.hat[2]}) translate(-32 -24)">
					{@render draw(DHAT, 'h')}
				</g>
			{/if}
			{#if has('goldenLens')}
				<g transform="translate({a.eye[0]} {a.eye[1]}) rotate({a.eye[4] ?? 0}) scale({a.eye[2]})">
					{@render draw(MAG_H, 'm')}
					{#if a.eye[3]}<g class="eyes">{@render draw(MAG_EYE, 'g')}</g>{/if}
					{@render draw(MAG, 'l')}
				</g>
			{/if}
		</g>
		<!-- Edge line so a white shirt doesn't melt into a white page. -->
		<circle cx="32" cy="32" r="31.2" fill="none" stroke={INK} stroke-width="1.6" />
		{#if has('cleanSheet')}
			<g fill="none">
				<circle cx="32" cy="32" r="29.4" stroke={INK} stroke-width="6.2" />
				<circle cx="32" cy="32" r="29.4" stroke="#ffc83d" stroke-width="3" />
				<circle cx="32" cy="32" r="29.4" stroke="#c77d00" stroke-width="3" stroke-dasharray="1.2 4" />
				<circle cx="32" cy="32" r="31.2" stroke={INK} stroke-width="1.6" />
			</g>
			<g class="twinkle" stroke-linejoin="round">{@render draw(STARS, 's')}</g>
		{/if}
		{#if has('detectiveHat') && a.hw.length}
			<!-- The skin already wears something on its head: the hat becomes a badge on the rim. -->
			<circle cx="11" cy="11" r="9.6" fill="#fff" stroke={INK} stroke-width="1.6" />
			<g stroke-linejoin="round" transform="translate(11 12.4) scale(.36) translate(-32 -20)">
				{@render draw(DHAT, 'h')}
			</g>
		{/if}
		{#if has('shieldPin')}
			<g stroke-linejoin="round" transform="translate({a.pin[0]} {a.pin[1]}) scale({a.pin[2]})">
				{@render draw(PIN, 'p')}
			</g>
		{/if}
	</svg>
</span>

<style>
	.blinky .eyes {
		transform-box: fill-box;
		transform-origin: center;
		animation: blink 5.5s infinite;
		animation-delay: var(--blink-delay);
	}
	.twinkle {
		animation: twinkle 2.4s ease-in-out infinite;
	}
	@keyframes blink {
		0%,
		94%,
		100% {
			transform: scaleY(1);
		}
		96.5% {
			transform: scaleY(0.1);
		}
	}
	@keyframes twinkle {
		50% {
			opacity: 0.4;
		}
	}
	@media (prefers-reduced-motion: reduce) {
		.blinky .eyes,
		.twinkle {
			animation: none;
		}
	}
</style>
