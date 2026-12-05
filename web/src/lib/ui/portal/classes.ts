/**
 * Shared type and layout classes for paper pages (portal, admin, report), so every page head and
 * section has the same sizes. Page heads use `PageHead.svelte`; use these for anything else.
 */

/** Page title: 32 px, 40 px from md. */
export const h1 =
	'text-[2rem] leading-[1.15] font-semibold tracking-[-0.015em] text-balance md:text-[2.5rem]';

/** Section heading: 24 px, 28 px from md. */
export const h2 = 'text-2xl leading-[1.2] font-semibold tracking-[-0.01em] md:text-[1.75rem]';

/** A section on the 12-column grid: heading in `lg:col-span-4`, content in `lg:col-span-8`. */
export const section = 'mx-auto grid max-w-7xl gap-5 px-5 py-12 md:px-8 md:py-16 lg:grid-cols-12 lg:gap-10';

/** A one-column section, centred: heading, lead and content stacked under each other. */
export const section1 = 'mx-auto grid max-w-7xl gap-5 px-5 py-12 md:px-8 md:py-16';
