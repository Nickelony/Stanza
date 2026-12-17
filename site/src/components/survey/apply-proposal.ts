import type { Proposal } from '../../editorconfig/survey.ts';
import { changedCount } from '../../state/config.ts';
import type { SiteCatalog } from '../../state/model.ts';
import type { Store } from '../../state/store.ts';
import { counted } from '../../util/counted.ts';

/**
 * Fills the form from the proposal and shows the form, so each override is a changed rule the visitor can tune.
 * The visitor confirms first when the form holds changes, as for an import; the writing choices of the form stay as they are.
 */
export function applyProposal(catalog: SiteCatalog, store: Store, proposal: Proposal): void {
	const current = store.get().config;
	const total = changedCount(catalog, current);

	if (total > 0 && !window.confirm(`Replace the ${counted(total, 'changed setting')} with the proposal?`)) {
		return;
	}

	store.set({
		config: {
			...proposal.config,
			everySetting: current.everySetting,
			markupSection: current.markupSection,
			markupExtensions: current.markupExtensions,
		},

		view: 'form',
		query: '',
		changedOnly: false,
	});
}
