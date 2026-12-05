import adapter from '@sveltejs/adapter-node';
import { sveltekit } from '@sveltejs/kit/vite';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';
import tailwindcss from '@tailwindcss/vite';
import { defineConfig } from 'vite';
import { fileURLToPath } from 'node:url';

const repoRoot = fileURLToPath(new URL('..', import.meta.url));
const api = process.env.PRIVATE_API_URL ?? 'http://localhost:5080';

export default defineConfig({
	plugins: [
		tailwindcss(),
		sveltekit({
			adapter: adapter(),
			preprocess: vitePreprocess(),
			compilerOptions: { runes: true },
			alias: {
				$lib: 'src/lib',
				$contracts: '../contracts/realtime.ts',
				$fixtures: '../contracts/fixtures',
				$content: '../content',
				$engine: '../engine/pkg'
			},
			csp: {
				mode: 'auto',
				directives: {
					'default-src': ['self'],
					'script-src': ['self', 'wasm-unsafe-eval'],
					'style-src': ['self', 'unsafe-inline'],
					'img-src': ['self', 'data:', 'blob:'],
					'font-src': ['self'],
					'media-src': ['self', 'blob:'],
					'connect-src': ['self', 'ws:', 'wss:'],
					'frame-src': ['self', 'https://www.youtube-nocookie.com', 'https://www.youtube.com'],
					'frame-ancestors': ['none'],
					'base-uri': ['self'],
					'form-action': ['self']
				}
			}
		})
	],
	build: {
		// CSP font-src is 'self' only, so never inline fonts as data: URIs.
		assetsInlineLimit: (file) => (/\.(woff2?|ttf|otf)$/.test(file) ? false : undefined)
	},
	server: {
		port: 5173,
		strictPort: false,
		fs: { allow: [repoRoot] },
		proxy: {
			'/api': { target: api, changeOrigin: true },
			'/hub': { target: api, ws: true, changeOrigin: true }
		}
	}
});
