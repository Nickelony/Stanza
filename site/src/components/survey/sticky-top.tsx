import type { ComponentChildren } from 'preact';
import { useLayoutEffect, useRef } from 'preact/hooks';

import { StickyBox } from './parts.ts';

/** The custom property that holds the height of the pinned bar, which a pinned list title and a scrolled row keep clear of. */
export const stickyHeight = '--sticky-height';

/**
 * The tabs and the filter row, which stay at the top of the pane as the rest scrolls, with the summary line above them once the pickers are out of view.
 * The bar tells its pane how tall it is, because that changes when the summary line shows.
 */
export function StickyTop({ children }: { children: ComponentChildren }) {
	const box = useRef<HTMLDivElement>(null);

	useLayoutEffect(() => {
		const element = box.current;
		const pane = element?.parentElement;

		if (!element || !pane) {
			return;
		}

		const publish = (): void => pane.style.setProperty(stickyHeight, `${element.offsetHeight}px`);

		publish();

		if (typeof ResizeObserver === 'undefined') {
			return () => pane.style.removeProperty(stickyHeight);
		}

		const observer = new ResizeObserver(publish);

		observer.observe(element);

		return () => {
			observer.disconnect();
			pane.style.removeProperty(stickyHeight);
		};
	}, []);

	return <StickyBox ref={box}>{children}</StickyBox>;
}
