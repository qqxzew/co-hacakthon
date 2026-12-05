/**
 * Tiny synthesized sound effects (no audio files). Plays only when the room has sound on AND the
 * browser has seen a user gesture (autoplay rules). `enabled` is set from JoinResult/HostState.sound.
 */
type Cue = 'tap' | 'start' | 'correct' | 'wrong' | 'tick' | 'chest' | 'coin' | 'ping' | 'reveal' | 'whoosh';

const CUES: Record<Cue, { f: number[]; d: number; type: OscillatorType; gain: number }> = {
	tap: { f: [660], d: 0.05, type: 'triangle', gain: 0.12 },
	start: { f: [392, 523], d: 0.09, type: 'triangle', gain: 0.14 },
	correct: { f: [523, 659, 784], d: 0.09, type: 'triangle', gain: 0.16 },
	wrong: { f: [220, 165], d: 0.14, type: 'sawtooth', gain: 0.08 },
	tick: { f: [1046], d: 0.03, type: 'square', gain: 0.05 },
	chest: { f: [392, 494, 587, 784], d: 0.07, type: 'triangle', gain: 0.14 },
	coin: { f: [988, 1319], d: 0.06, type: 'square', gain: 0.07 },
	ping: { f: [880, 1175], d: 0.08, type: 'sine', gain: 0.14 },
	reveal: { f: [196, 147, 98], d: 0.35, type: 'sine', gain: 0.2 },
	whoosh: { f: [300, 600], d: 0.12, type: 'sine', gain: 0.06 }
};

class Sound {
	enabled = false;
	private ctx: AudioContext | null = null;
	private unlocked = false;

	constructor() {
		if (typeof window === 'undefined') return;
		const unlock = () => {
			this.unlocked = true;
			window.removeEventListener('pointerdown', unlock);
			window.removeEventListener('keydown', unlock);
		};
		window.addEventListener('pointerdown', unlock, { passive: true });
		window.addEventListener('keydown', unlock);
	}

	play(cue: Cue) {
		if (!this.enabled || !this.unlocked || typeof window === 'undefined') return;
		try {
			this.ctx ??= new AudioContext();
			if (this.ctx.state === 'suspended') void this.ctx.resume();
			const spec = CUES[cue];
			let t = this.ctx.currentTime;
			for (const f of spec.f) {
				const osc = this.ctx.createOscillator();
				const g = this.ctx.createGain();
				osc.type = spec.type;
				osc.frequency.value = f;
				g.gain.setValueAtTime(0, t);
				g.gain.linearRampToValueAtTime(spec.gain, t + 0.008);
				g.gain.exponentialRampToValueAtTime(0.0001, t + spec.d);
				osc.connect(g).connect(this.ctx.destination);
				osc.start(t);
				osc.stop(t + spec.d + 0.02);
				t += spec.d * 0.8;
			}
		} catch {
			/* audio unavailable */
		}
	}
}

export const sound = new Sound();
