import type { PageLoad } from './$types';

/** The game is client-only: the browser talks to the hub directly. */
export const ssr = false;

/** Codes are upper case. PlayerApp rewrites a lower-case URL in place, keeping the #t= fragment. */
export const load: PageLoad = ({ params }) => ({ code: params.code.toUpperCase() });
