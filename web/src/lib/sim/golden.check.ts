/**
 * Tiny self-check, no test runner needed:  node src/lib/sim/golden.check.ts   (Node ≥ 23, from web/)
 * 1. contracts/fixtures/engine-golden.json: updates and picks must match (same fixture as Rust + .NET).
 * 2. Sanity: on a synthetic class, Thompson beats random targeting (parity with WASM: parity.check.ts).
 */
import { readFileSync } from 'node:fs';
import { ARMS, OUTCOME_VALUE, freshArms, pick, update, type Outcome } from './core.ts';
import { Simulator } from './simulator.ts';

interface Golden {
	armOrder: string[];
	outcomeValue: Record<string, number | null>;
	updates: {
		start: { alpha: number; beta: number };
		steps: { arm: string; outcome: Outcome; weight: number }[];
		expected: Record<string, { alpha: number; beta: number; touched: boolean }>;
	};
	picks: { name: string; touched: boolean[]; theta: number[]; lastPicks: string[]; expected: string }[];
}

const golden = JSON.parse(
	readFileSync(new URL('../../../../contracts/fixtures/engine-golden.json', import.meta.url), 'utf8')
) as Golden;

let failures = 0;
const check = (ok: boolean, label: string) => {
	console.log(`${ok ? 'ok  ' : 'FAIL'} ${label}`);
	if (!ok) failures++;
};
const idx = (arm: string) => ARMS.indexOf(arm as (typeof ARMS)[number]);

check(JSON.stringify(golden.armOrder) === JSON.stringify(ARMS), 'arm order');
for (const [k, v] of Object.entries(golden.outcomeValue))
	check(OUTCOME_VALUE[k as Outcome] === v, `outcome value ${k} = ${v}`);

const arms = freshArms(golden.updates.start.alpha, golden.updates.start.beta);
for (const s of golden.updates.steps) update(arms, idx(s.arm), s.outcome, s.weight);
for (const [arm, e] of Object.entries(golden.updates.expected)) {
	const a = idx(arm);
	check(
		arms.alpha[a] === e.alpha && arms.beta[a] === e.beta && arms.touched[a] === e.touched,
		`update ${arm} → α ${arms.alpha[a]}, β ${arms.beta[a]}, touched ${arms.touched[a]}`
	);
}

for (const p of golden.picks) {
	const got = ARMS[pick(p.touched, p.theta, p.lastPicks.map(idx))];
	check(got === p.expected, `pick: ${p.name} → ${got}`);
}

const run = (policy: 'thompson' | 'random') => Simulator.new({ kids: 2000, policy, seed: 42 }).step(13);
const t = run('thompson');
const r = run('random');
console.log(
	`     one lesson, 2000 kids: main trick found ${pct(t.weakFoundPct)} vs ${pct(r.weakFoundPct)}, weakest hit ${pct(t.hitWeakestCumPct)} vs ${pct(r.hitWeakestCumPct)}`
);
check(t.weakFoundPct > r.weakFoundPct, 'Thompson finds the main trick more often than random');
check(t.hitWeakestCumPct > r.hitWeakestCumPct, 'Thompson hits the weakest trick more often than random');

function pct(x: number) {
	return `${Math.round(x)} %`;
}

if (failures) {
	console.error(`${failures} check(s) failed`);
	process.exit(1);
}
console.log('all engine checks passed');
