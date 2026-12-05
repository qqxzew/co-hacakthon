/**
 * The TS port must return exactly what the Rust/WASM build returns for the same config.
 *   node src/lib/sim/parity.check.ts      (Node ≥ 23, from web/; needs engine/pkg, skips without it)
 */
import { existsSync, readFileSync } from 'node:fs';
import { Simulator } from './simulator.ts';
import type { SimConfig, SimSnapshot, SimulatorClass } from './types.ts';

const pkg = new URL('../../../../engine/pkg/', import.meta.url);
if (!existsSync(new URL('hacek_engine.js', pkg))) {
	console.log('skip: engine/pkg not built');
	process.exit(0);
}
const wasm = (await import(new URL('hacek_engine.js', pkg).href)) as {
	default: (o: { module_or_path: Uint8Array }) => Promise<unknown>;
	Simulator: SimulatorClass;
	engineVersion: () => string;
};
await wasm.default({ module_or_path: readFileSync(new URL('hacek_engine_bg.wasm', pkg)) });

let failures = 0;
let cases = 0;
const configs: SimConfig[] = [];
for (const policy of ['thompson', 'random', 'rule'] as const)
	for (const kids of [1, 7, 30, 60, 1000])
		for (const seed of [0, 42, 2026, 99999]) configs.push({ kids, policy, seed, eventsPerKid: 40 });
configs.push({ kids: 200, policy: 'thompson', seed: 7, eventsPerKid: 40, classPrior: false });
configs.push({ kids: 200, policy: 'rule', seed: 7, eventsPerKid: 13, classPrior: false });

const strip = (s: SimSnapshot) => JSON.stringify(s);
for (const cfg of configs) {
	cases++;
	const a = wasm.Simulator.new(cfg);
	const b = Simulator.new(cfg);
	// step unevenly to cover step(n > 1) and stepping past the end
	let ok = strip(a.snapshot()) === strip(b.snapshot());
	for (const n of [1, 2, 3, 7, 13, 20]) ok &&= strip(a.step(n)) === strip(b.step(n));
	a.reset();
	b.reset();
	ok &&= strip(a.step(5)) === strip(b.step(5));
	a.free();
	if (!ok) {
		failures++;
		console.log(`FAIL ${JSON.stringify(cfg)}`);
	}
}

for (const bad of [{ kids: 0 }, { kids: 1.5 }, { kids: 10, eventsPerKid: 0 }, { kids: 10, seed: -1 }]) {
	cases++;
	const cfg = { policy: 'thompson', ...bad } as SimConfig;
	const threw = (f: () => unknown) => {
		try {
			f();
			return false;
		} catch {
			return true;
		}
	};
	if (threw(() => wasm.Simulator.new(cfg)) !== threw(() => Simulator.new(cfg))) {
		failures++;
		console.log(`FAIL validation ${JSON.stringify(bad)}`);
	}
}

if (failures) {
	console.error(`${failures} of ${cases} parity case(s) failed (engine ${wasm.engineVersion()})`);
	process.exit(1);
}
console.log(`TS port matches Rust/WASM ${wasm.engineVersion()} on ${cases} cases`);
