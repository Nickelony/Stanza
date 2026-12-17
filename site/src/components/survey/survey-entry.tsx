import { useLanguage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';

import { Arrow } from './icons.tsx';
import { ByHand, EntryNote, EntryPanel, EntryText, EntryTitle, FilledLink } from './parts.ts';

/** The ID of the link that opens the survey, which the focus returns to. */
export const surveyLinkId = 'survey-link';

/** The way into the survey at the top of the settings: a quiet panel with a filled link, and the line that says the pickers below are the manual way. */
export function SurveyEntry() {
	const language = useLanguage();
	const href = useViewHref();

	if (language.survey === undefined) {
		return null;
	}

	return (
		<>
			<EntryPanel>
				<EntryText>
					<EntryTitle>Have code already? Start from it.</EntryTitle>

					<EntryNote>
						One command counts the layout your code already follows. This page then proposes settings that match it, so the first run changes little.
					</EntryNote>
				</EntryText>

				<FilledLink id={surveyLinkId} href={href('run')}>
					Survey my code
					<Arrow />
				</FilledLink>
			</EntryPanel>

			<ByHand>Or set it by hand</ByHand>
		</>
	);
}
