import { useEffect, useRef } from 'preact/hooks';

import { useAppState } from '../../hooks/use-app-state.ts';
import { useLanguage, useStore } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';
import { reachableView, type SurveyView } from '../../state/store.ts';

import { CheckScreen } from './check-screen.tsx';
import { LoadScreen } from './load-screen.tsx';
import { Back, Scroller, Steps, StepsRule } from './parts.ts';
import { ProposalScreen } from './proposal-screen.tsx';
import { RunScreen } from './run-screen.tsx';

const steps: ReadonlyArray<{ view: Exclude<SurveyView, 'form'>; label: string }> = [
	{ view: 'run', label: '1. Run the survey' },
	{ view: 'load', label: '2. Load the survey file' },
	{ view: 'proposal', label: '3. Proposal' },
	{ view: 'check', label: '4. Check and take it' },
];

/** The screens of the survey: run it, load its file, read the proposal, check it. A screen that needs the file falls back to the one that loads it. */
export function SurveyFlow() {
	const { view, survey } = useAppState();

	const store = useStore();
	const language = useLanguage();
	const href = useViewHref();
	const shown = reachableView(view, survey !== null);

	// The address names a screen that needs a file the tab no longer holds, as after a reload; the state and the address follow what is shown.
	useEffect(() => {
		if (shown !== view) {
			store.set({ view: shown });
		}
	}, [shown, view, store]);

	const scroller = useRef<HTMLDivElement>(null);

	// The title of the tab is the site's own again once the visitor is back at the form.
	useEffect(() => {
		const original = document.title;

		return () => {
			document.title = original;
		};
	}, []);

	// A new screen starts at its top with its heading focused and named in the title, so a link that unmounted with the old screen leaves no focus on the body.
	useEffect(() => {
		const heading = scroller.current?.querySelector('h2');

		window.scrollTo(0, 0);

		if (heading) {
			heading.tabIndex = -1;
			heading.focus({ preventScroll: true });
			document.title = `${heading.textContent} - ${language.title}`;
		}
	}, [shown, language.title]);

	if (language.survey === undefined) {
		return null;
	}

	return (
		<>
			<Steps aria-label="Survey steps">
				<Back href={href('form')}>Back to the form</Back>
				<StepsRule aria-hidden="true" />

				{steps.map((step) => (
					<a key={step.view} href={href(step.view)} aria-current={step.view === shown ? 'step' : undefined}>
						{step.label}
					</a>
				))}
			</Steps>

			<Scroller key={shown} ref={scroller}>
				{shown === 'run' && <RunScreen />}
				{shown === 'load' && <LoadScreen />}
				{shown === 'proposal' && <ProposalScreen />}
				{shown === 'check' && <CheckScreen />}
			</Scroller>
		</>
	);
}
