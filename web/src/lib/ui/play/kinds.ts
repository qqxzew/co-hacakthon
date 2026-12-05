/** Colour coding for the phone UI. Tokens only (see app.css); each round kind has its own accent. */
import type { ChainOutcome, RoundKind, TeamColor, World } from '$lib/api/types';

export const kindColor: Record<RoundKind, string> = {
	tapFlag: 'var(--color-lure)',
	liveChat: 'var(--color-ok)',
	var: 'var(--color-alarm)',
	domain: 'var(--color-sky)',
	blitz: 'var(--color-blaze)',
	bet: 'var(--color-pop)',
	team: 'var(--color-sky)'
};

export const teamColor: Record<TeamColor, string> = {
	red: 'var(--color-team-red)',
	blue: 'var(--color-team-blue)',
	green: 'var(--color-team-green)',
	yellow: 'var(--color-team-yellow)'
};

export const worldColor: Record<World, string> = {
	gaming: 'var(--color-pop)',
	marketplace: 'var(--color-blaze)',
	social: 'var(--color-sky)',
	family: 'var(--color-ok)',
	easyMoney: 'var(--color-lure)',
	sms: 'var(--color-team-yellow)'
};

export const outcomeColor: Record<ChainOutcome, string> = {
	fell: 'var(--color-alarm)',
	resisted: 'var(--color-ok)',
	verified: 'var(--color-sky)',
	ignored: 'var(--color-mute)'
};
