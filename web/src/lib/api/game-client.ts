/**
 * GameClient: the realtime side, mirroring the hub in `$contracts`.
 * Real implementation: ./game-client.signalr.ts. Mock: ./mock/game-client.mock.ts (PUBLIC_MOCK=true).
 * Every method rejects with a `HubError` (see ./errors.ts).
 */
import { PUBLIC_MOCK } from '$app/env/public';
import type { HostEvents, HostHub, PlayerEvents, PlayerHub } from './types';

export type ConnectionStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

type Handler<F> = F extends (...args: infer A) => void ? (...args: A) => void : never;

export interface Connection<Events> {
	on<K extends keyof Events & string>(event: K, handler: Handler<Events[K]>): () => void;
	/** Fires on every status change. 'connected' after a reconnect means: call Join/HostJoin again. */
	onStatus(cb: (status: ConnectionStatus, reconnected: boolean) => void): () => void;
	start(): Promise<void>;
	/** Stops for good (also stops auto-reconnect). */
	stop(): Promise<void>;
}

export type PlayerClient = Connection<PlayerEvents> & PlayerHub;
export type HostClient = Connection<HostEvents> & HostHub;

export interface GameClient {
	player(code: string): PlayerClient;
	host(code: string): HostClient;
}

/** Picks the implementation. The mock is a separate chunk that production builds never load. */
export async function getGameClient(): Promise<GameClient> {
	if (PUBLIC_MOCK) {
		const { createMockGameClient } = await import('./mock/game-client.mock');
		return createMockGameClient();
	}
	const { createSignalRGameClient } = await import('./game-client.signalr');
	return createSignalRGameClient();
}
