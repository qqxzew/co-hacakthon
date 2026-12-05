/** Read-only catalogues shared with the backend (content/*.json). */
import avatarsJson from '$content/avatars.json';
import brandsJson from '$content/brands.json';

export interface Brand {
	id: string;
	name: string;
	parodyOf: string;
	domain: string;
	fakeDomains: string[];
	currency?: string;
	premium?: string;
}
export interface CatalogItem {
	id: string;
	label: string;
	default?: boolean;
	awardedFor?: string;
}

export const brands: Brand[] = brandsJson.brands;
export const skins: CatalogItem[] = avatarsJson.skins;
export const animals: CatalogItem[] = avatarsJson.animals;
export const cosmetics: CatalogItem[] = avatarsJson.cosmetics;

export function brandByName(name: string | undefined | null): Brand | undefined {
	return name ? brands.find((b) => b.name === name) : undefined;
}

export function cosmeticLabel(id: string): string {
	return cosmetics.find((c) => c.id === id)?.label ?? id;
}
