import { lazy, Suspense } from 'preact/compat';
import { useEffect, useRef } from 'preact/hooks';

import { useAppState } from '../../hooks/use-app-state.ts';
import { onStackedChange } from '../../util/scrolling.ts';
import { Header } from '../header/header.tsx';
import { ListTools } from '../list-tools/list-tools.tsx';
import { OptionList } from '../option-list/option-list.tsx';
import { Output } from '../output/output.tsx';
import { Pickers } from '../pickers/pickers.tsx';
import { Preview } from '../preview/preview.tsx';
import { RuleList } from '../rule-list/rule-list.tsx';
import { SettingsSummary } from '../survey/settings-summary.tsx';
import { StickyTop } from '../survey/sticky-top.tsx';
import { surveyLinkId } from '../survey/survey-entry.tsx';
import { Tabs } from '../tabs/tabs.tsx';

import { Layout, LeftPane, leftPaneId, RightPane } from './parts.ts';

import { useAddressHash } from './hooks/use-address-hash.ts';
import { useRevealedRow } from './hooks/use-revealed-row.ts';
import { useSelectingLinks } from './hooks/use-selecting-links.ts';

/** The screens of the survey flow load on first use; only a visitor who starts a survey needs them. */
const SurveyFlow = lazy(() => import('../survey/survey-flow.tsx').then((module) => ({ default: module.SurveyFlow })));

export function App() {
	const { view } = useAppState();

	const previous = useRef(view);
	const followSelectingLinks = useSelectingLinks();

	useAddressHash();
	useRevealedRow();

	// A link of the survey that brought the visitor back unmounted with its screen, so the focus goes to the way into the survey, where they came from.
	useEffect(() => {
		if (view === 'form' && previous.current !== 'form') {
			window.scrollTo(0, 0);
			document.getElementById(surveyLinkId)?.focus({ preventScroll: true });
		}

		previous.current = view;
	}, [view]);

	// The wide layout clips the page and scrolls each pane alone, so a page scrolled while stacked would stay scrolled.
	useEffect(
		() =>
			onStackedChange((stacked) => {
				if (!stacked) {
					window.scrollTo(0, 0);
				}
			}),

		[],
	);

	return (
		<>
			<Header />

			{view === 'form' ? (
				<Layout onClick={followSelectingLinks}>
					<LeftPane id={leftPaneId}>
						<Pickers />

						<StickyTop>
							<SettingsSummary />
							<Tabs />
							<ListTools />
						</StickyTop>

						<RuleList />
						<OptionList />
					</LeftPane>

					<RightPane>
						<Preview />
						<Output />
					</RightPane>
				</Layout>
			) : (
				<Suspense fallback={null}>
					<SurveyFlow />
				</Suspense>
			)}
		</>
	);
}
