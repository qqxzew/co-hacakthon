// Unknown admin paths get the admin 404 inside the admin shell instead of Kit's bare English page.
import { error } from '@sveltejs/kit';
import { admin } from '$lib/i18n/cs/admin';

export const load = () => error(404, admin.errorPage.notFound);
