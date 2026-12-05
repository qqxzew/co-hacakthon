import { redirect } from '@sveltejs/kit';
import type { PageLoad } from './$types';

/** The game is client-only: the browser talks to the hub directly. */
export const ssr = false;

export const load: PageLoad = ({ params, url }) => {
	const code = params.code.toUpperCase();
	if (code !== params.code) redirect(307, `/play/${code}${url.search}`);
	return { code };
};
