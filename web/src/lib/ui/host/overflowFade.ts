/**
 * Action for a clipped scenario column. Fades the cut edge when the content is taller than the box,
 * and with `stick: 'bottom'` keeps the newest message in view (like a phone chat) as items reveal.
 * `target` (a selector inside the node) clips only that element, e.g. the message list of a
 * ScenarioView, so the phone's header stays whole.
 */
export interface OverflowFadeOpts {
	stick?: 'top' | 'bottom';
	target?: string;
}

/** The scrolling part of a ScenarioView, per channel (chat/sms, email, web, lock screen). */
export const SCENARIO_BODY = '.sv-body, .mail-body, .web-body, .lock';

export function overflowFade(node: HTMLElement, opts: OverflowFadeOpts = {}) {
	let stick = opts.stick ?? 'top';
	let target = opts.target;
	let el: HTMLElement = node;

	const resolve = () => {
		const next = (target && node.querySelector<HTMLElement>(target)) || node;
		if (next !== el) {
			el.classList.remove('fade-b', 'fade-t');
			el = next;
			ro.observe(el);
		}
	};

	const update = () => {
		resolve();
		const over = el.scrollHeight - el.clientHeight > 2;
		el.scrollTop = stick === 'bottom' ? el.scrollHeight : 0;
		el.classList.toggle('fade-b', over && stick === 'top');
		el.classList.toggle('fade-t', over && stick === 'bottom');
	};

	const ro = new ResizeObserver(update);
	ro.observe(node);
	const observeChildren = () => {
		for (const child of el.children) ro.observe(child);
	};
	const mo = new MutationObserver(() => {
		resolve();
		observeChildren();
		update();
	});
	mo.observe(node, { childList: true, subtree: true });
	resolve();
	observeChildren();
	update();

	return {
		update(next: OverflowFadeOpts = {}) {
			stick = next.stick ?? 'top';
			target = next.target;
			update();
		},
		destroy() {
			ro.disconnect();
			mo.disconnect();
		}
	};
}
