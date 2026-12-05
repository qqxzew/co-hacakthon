/**
 * The only place the frontend gets contract types from.
 * Realtime types come from `$contracts` (../contracts/realtime.ts), REST types from the generated
 * `openapi.d.ts` (`pnpm gen:api`). Never redefine a contract shape locally.
 */
import type { components } from './openapi';

export type * from '$contracts';

type S = components['schemas'];
export type CreateRoom = S['CreateRoom'];
export type RoomCreated = S['RoomCreated'];
export type RoomInfo = S['RoomInfo'];
export type Report = S['Report'];
export type ArticleSummary = S['ArticleSummary'];
export type Article = S['Article'];
export type ArticleInput = S['ArticleInput'];
export type ArticleRecord = S['ArticleRecord'];
export type Stat = S['Stat'];
export type StatRecord = S['StatRecord'];
export type ScenarioInput = S['ScenarioInput'];
export type ScenarioRecord = S['ScenarioRecord'];
export type CheckResult = S['CheckResult'];
export type CheckFinding = S['CheckFinding'];
export type CheckAskRequest = S['CheckAskRequest'];
export type CheckAskChunk = S['CheckAskChunk'];
export type Problem = S['Problem'];
export type NewsItem = S['NewsItem'];
export type FaqItem = S['FaqItem'];
export type FaqAudience = S['FaqAudience'];
