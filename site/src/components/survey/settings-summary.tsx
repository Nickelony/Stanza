import { useAppState } from '../../hooks/use-app-state.ts';
import { useScrolledPast } from '../../hooks/use-out-of-view.ts';
import { useLanguage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';
import { levelLabels } from '../../state/labels.ts';
import { leftPaneId } from '../app/parts.ts';

import { LinkButton, SummaryActions, SummaryBar, SummaryText } from './parts.ts';

/** The settings box of the pickers, which the summary line watches. */
export const settingsId = 'settings';

/** Sends the visitor back to the pickers, with the focus on the one that is picked in the first group. */
function editSettings(): void {
	const settings = document.getElementById(settingsId);
	const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

	settings?.scrollIntoView({ block: 'start', behavior: reduced ? 'auto' : 'smooth' });
	settings?.querySelector<HTMLInputElement>('input:checked')?.focus({ preventScroll: true });
}

/**
 * A line in the sticky bar that says what the pickers hold, shown once they have scrolled out of view,
 * with a way back to them and a way into the survey.
 */
export function SettingsSummary() {
	const language = useLanguage();
	const { config } = useAppState();

	const href = useViewHref();
	const scrolled = useScrolledPast(settingsId, leftPaneId);

	if (language.survey === undefined || !scrolled) {
		return null;
	}

	const parts = [
		levelLabels[config.level],
		config.level === 'none' ? null : config.severity,
		config.formatter === 'stanza-format' ? 'Stanza wins over CSharpier' : 'CSharpier wins over Stanza',
	];

	return (
		<SummaryBar>
			<SummaryText>{parts.filter((part) => part !== null).join(', ')}</SummaryText>

			<SummaryActions>
				<LinkButton type="button" onClick={editSettings}>
					Edit settings
				</LinkButton>

				<a href={href('run')}>Survey my code</a>
			</SummaryActions>
		</SummaryBar>
	);
}
