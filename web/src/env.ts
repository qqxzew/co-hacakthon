/** Environment variables (SvelteKit 3 explicit env). Public ones are inlined at build time. */
import { defineEnvVars } from '@sveltejs/kit/env';

export const variables = defineEnvVars({
	PUBLIC_MOCK: {
		public: true,
		static: true,
		description: '"true" replays contracts/fixtures instead of talking to the API.',
		schema: (v) => v === 'true'
	},
	PUBLIC_API_URL: {
		public: true,
		static: true,
		description: 'Browser base for /api and /hub, e.g. "/".',
		schema: (v) => v || '/'
	},
	PRIVATE_API_URL: {
		description: 'Server → API base inside the cluster.',
		schema: (v) => v || 'http://localhost:5080'
	},
	PRIVATE_ADMIN_TOKEN: {
		description: 'Sent as X-Admin-Token by the admin BFF. Never reaches a browser.',
		schema: (v) => v ?? ''
	},
	PRIVATE_ADMIN_PASSWORD: {
		description: 'Password for /admin login.',
		schema: (v) => v ?? ''
	}
});
