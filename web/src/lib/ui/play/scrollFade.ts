/**
 * Action for a height-capped box the kid scrolls by hand: sets `fade-b` while there is more content
 * below, so the cut edge reads as "scroll", not as the end of the message.
 */
export function scrollFade(node: HTMLElement) {
	const update = () => {
		const below = node.scrollHeight - node.clientHeight - node.scrollTop > 4;
		node.classList.toggle('fade-b', below);
	};
	const ro = new ResizeObserver(update);
	ro.observe(node);
	for (const child of node.children) ro.observe(child);
	node.addEventListener('scroll', update, { passive: true });
	update();
	return {
		destroy() {
			ro.disconnect();
			node.removeEventListener('scroll', update);
		}
	};
}
