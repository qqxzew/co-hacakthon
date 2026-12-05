/**
 * Projector viewport in px. `u` mirrors the CSS unit `--u` in projector.css, for things that need
 * pixel sizes (Avatar, Countdown, SVG).
 */
class Viewport {
	w = $state(1920);
	h = $state(1080);
	get u() {
		return Math.min(this.w / 100, (this.h * 1.78) / 100);
	}
	px(units: number) {
		return Math.round(this.u * units);
	}
}

export const vp = new Viewport();
