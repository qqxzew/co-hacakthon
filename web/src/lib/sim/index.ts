/**
 * Simulator backends for /jak-to-funguje.
 *
 * - `loadEngine()`: the Rust/WASM build when `engine/pkg` exists (wasm-pack --target web, also reachable
 *   as `$engine`), otherwise the TypeScript port. The glob keeps the build green while the package is
 *   missing: a missing folder simply matches nothing.
 * - `loadPort()`: always the TypeScript port. It returns the same snapshots as WASM (parity.check.ts)
 *   and also per-kid state, which the WASM snapshot does not expose.
 */
import type { EngineBackend, SimulatorClass } from './types';

export type {
	ClassView,
	EngineBackend,
	SimArm,
	SimConfig,
	SimPolicy,
	SimRound,
	SimSnapshot,
	SimulatorInstance
} from './types';
export { ARMS, OUTCOMES } from './core';

interface WasmModule {
	default: (input?: unknown) => Promise<unknown>;
	Simulator: SimulatorClass;
	engineVersion?: () => string;
}

const wasmEntries = import.meta.glob<WasmModule>('../../../../engine/pkg/hacek_engine.js');

export interface LoadedEngine {
	Simulator: SimulatorClass;
	backend: EngineBackend;
	version: string;
}

export type Port = typeof import('./simulator');

let engine: Promise<LoadedEngine> | null = null;
let port: Promise<Port> | null = null;

export function loadPort(): Promise<Port> {
	port ??= import('./simulator');
	return port;
}

export function loadEngine(): Promise<LoadedEngine> {
	engine ??= load();
	return engine;
}

async function load(): Promise<LoadedEngine> {
	const entry = Object.values(wasmEntries)[0];
	if (entry) {
		try {
			const mod = await entry();
			await mod.default();
			if (typeof mod.Simulator?.new === 'function')
				return { Simulator: mod.Simulator, backend: 'wasm', version: mod.engineVersion?.() ?? '' };
		} catch (err) {
			console.warn('engine: WASM build failed to load, using the TypeScript port', err);
		}
	}
	const ts = await loadPort();
	return { Simulator: ts.Simulator, backend: 'ts', version: ts.ENGINE_VERSION };
}
