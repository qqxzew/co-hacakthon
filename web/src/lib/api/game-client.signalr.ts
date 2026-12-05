import {
	HttpTransportType,
	HubConnection,
	HubConnectionBuilder,
	HubConnectionState,
	LogLevel
} from '@microsoft/signalr';
import { PUBLIC_API_URL } from '$app/env/public';
import { toHubError } from './errors';
import type { ConnectionStatus, GameClient, HostClient, PlayerClient } from './game-client';
import type { HostHub, PlayerHub } from './types';

const PLAYER_METHODS = [
	'Join',
	'RerollNick',
	'SetAvatar',
	'SetWorlds',
	'Answer',
	'Verify',
	'AskFriend',
	'RespondAsk',
	'OpenChest',
	'Buy',
	'ProbeAction',
	'React',
	'HelpRequest'
] as const satisfies readonly (keyof PlayerHub)[];

const HOST_METHODS = [
	'HostJoin',
	'StartVideo',
	'StartQuiz',
	'Pause',
	'Resume',
	'SkipRound',
	'RevealNow',
	'StartWarm',
	'Kick',
	'EndLesson'
] as const satisfies readonly (keyof HostHub)[];

function hubUrl(): string {
	const base = (PUBLIC_API_URL || '/').replace(/\/?$/, '/');
	return `${base}hub/game`;
}

/** Classroom Wi-Fi drops a lot: retry forever, backing off to 10 s. */
const retryForever = {
	nextRetryDelayInMilliseconds: (ctx: { previousRetryCount: number }) =>
		Math.min(10_000, 400 * 2 ** Math.min(ctx.previousRetryCount, 5))
};

function connect(methods: readonly string[]) {
	const conn: HubConnection = new HubConnectionBuilder()
		.withUrl(hubUrl(), { skipNegotiation: true, transport: HttpTransportType.WebSockets })
		.withAutomaticReconnect(retryForever)
		.configureLogging(LogLevel.Warning)
		.build();

	const statusListeners = new Set<(s: ConnectionStatus, reconnected: boolean) => void>();
	let stopped = false;
	const emit = (s: ConnectionStatus, reconnected = false) =>
		statusListeners.forEach((cb) => cb(s, reconnected));

	conn.onreconnecting(() => emit('reconnecting'));
	conn.onreconnected(() => emit('connected', true));
	conn.onclose(() => {
		emit('disconnected');
		if (!stopped) void startLoop(true);
	});

	async function startLoop(reconnected: boolean) {
		let attempt = 0;
		while (!stopped && conn.state === HubConnectionState.Disconnected) {
			emit(attempt === 0 && !reconnected ? 'connecting' : 'reconnecting');
			try {
				await conn.start();
				emit('connected', reconnected || attempt > 0);
				return;
			} catch {
				attempt++;
				await new Promise((r) =>
					setTimeout(r, retryForever.nextRetryDelayInMilliseconds({ previousRetryCount: attempt }))
				);
			}
		}
	}

	const client: Record<string, unknown> = {
		on(event: string, handler: (...args: unknown[]) => void) {
			// The SignalR client logs an error when a server-event handler returns a value, so drop it.
			const wrapped = (...args: unknown[]) => {
				handler(...args);
			};
			conn.on(event, wrapped);
			return () => conn.off(event, wrapped);
		},
		onStatus(cb: (s: ConnectionStatus, reconnected: boolean) => void) {
			statusListeners.add(cb);
			return () => statusListeners.delete(cb);
		},
		start: () => startLoop(false),
		async stop() {
			stopped = true;
			await conn.stop();
		}
	};
	for (const m of methods) {
		client[m] = async (...args: unknown[]) => {
			try {
				return await conn.invoke(m, ...args);
			} catch (e) {
				throw toHubError(e);
			}
		};
	}
	return client;
}

export function createSignalRGameClient(): GameClient {
	return {
		player: () => connect(PLAYER_METHODS) as unknown as PlayerClient,
		host: () => connect(HOST_METHODS) as unknown as HostClient
	};
}
