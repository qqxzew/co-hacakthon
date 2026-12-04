import { error } from '@sveltejs/kit';
import { PUBLIC_MOCK } from '$app/env/public';

/** Dev pages exist only in mock mode. */
export function load() {
	if (!PUBLIC_MOCK) error(404, 'Not found');
}
