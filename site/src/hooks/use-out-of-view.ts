import { useEffect, useState } from 'preact/hooks';

import { stacked } from '../util/breakpoints.ts';
import { onStackedChange } from '../util/scrolling.ts';

/**
 * Whether the element with this ID has scrolled above the top of what scrolls it.
 * Stacked, the page scrolls and the window is the root; side by side, the pane with the other ID scrolls and is the root.
 * The observer is made again when the layout switches, because the root differs.
 */
export function useScrolledPast(id: string, paneId: string): boolean {
	const [past, setPast] = useState(false);
	const [isStacked, setStacked] = useState(() => window.matchMedia(stacked).matches);

	useEffect(() => onStackedChange(setStacked), []);

	useEffect(() => {
		const element = document.getElementById(id);

		if (element === null || typeof IntersectionObserver === 'undefined') {
			return;
		}

		const root = isStacked ? null : document.getElementById(paneId);

		const observer = new IntersectionObserver(
			([entry]) => setPast(entry !== undefined && !entry.isIntersecting && entry.boundingClientRect.bottom <= (entry.rootBounds?.top ?? 0)),
			{ root },
		);

		observer.observe(element);

		return () => {
			observer.disconnect();
			setPast(false);
		};
	}, [id, paneId, isStacked]);

	return past;
}
