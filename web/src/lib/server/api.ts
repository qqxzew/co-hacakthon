/** Server-side REST access: talks to the API over the cluster-internal PRIVATE_API_URL. */
import { PRIVATE_API_URL } from '$app/env/private';
import { getRestClient, type RestClient } from '$lib/api/rest-client';

export function serverRest(fetchFn: typeof fetch): Promise<RestClient> {
	return getRestClient(fetchFn, PRIVATE_API_URL);
}
