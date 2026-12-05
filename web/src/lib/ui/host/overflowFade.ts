/**
 * Action for a clipped scenario column. Fades the cut edge when the content is taller than the box,
 * and with `stick: 'bottom'` keeps the newest message in view (like a phone chat) as items reveal.
 */
export function overflowFade(node: HTMLElement, opts: { stick?: 'top' | 'bottom' } = {}) {
	let stick = opts.stick ?? 'top';

	const update = () => {
		const over = node.scrollHeight - node.clientHeight > 2;
		if (stick === 'bottom') node.scrollTop = node.scrollHeight;
		else node.scrollTop = 0;
		node.classList.toggle('fade-b', over && stick === 'top');
		node.classList.toggle('fade-t', over && stick === 'bottom');
	};

	const ro = new ResizeObserver(update);
	ro.observe(node);
	const mo = new MutationObserver(() => {
		for (const child of node.children) ro.observe(child);
		update();
	});
	mo.observe(node, { childList: true, subtree: true });
	for (const child of node.children) ro.observe(child);
	update();

	return {
		update(next: { stick?: 'top' | 'bottom' } = {}) {
			stick = next.stick ?? 'top';
			update();
		},
		destroy() {
			ro.disconnect();
			mo.disconnect();
		}
	};
}
