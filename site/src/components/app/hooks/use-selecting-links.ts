import { usePage } from '../../../hooks/use-page.ts';
import { followLink } from '../../../state/follow-link.ts';
import { selectionOf } from '../../../state/selection.ts';

/** A link inside a page to another rule or option selects it here instead of leaving for GitHub. */
export function useSelectingLinks() {
	const { catalog, store } = usePage();

	return (event: MouseEvent): void => {
		if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey) {
			return;
		}

		const link = (event.target as HTMLElement).closest<HTMLAnchorElement>('a[data-select]');

		if (!link?.dataset.select) {
			return;
		}

		const selected = selectionOf(catalog, link.dataset.select);

		// Counterparts in other languages may share the same rule name.
		if (selected?.kind === 'rule' && catalog.rules.find((rule) => rule.id === selected.id)?.pageUrl !== link.href.split('#')[0]) {
			return;
		}

		if (selected) {
			event.preventDefault();
			followLink(catalog, store, selected);
		}
	};
}
