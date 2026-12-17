import { encodeHash } from '../address/hash.ts';
import type { SurveyView } from '../state/store.ts';

import { useAppState } from './use-app-state.ts';
import { usePage } from './use-page.ts';

/**
 * The address that shows a screen of the survey flow with the form as it is now.
 * A link to it changes the hash, so the browser's Back returns to the screen the visitor came from.
 */
export function useViewHref(): (view: SurveyView) => string {
	const { catalog, language } = usePage();
	const state = useAppState();

	return (view) => `#${encodeHash(catalog, { ...state, view }, language)}`;
}
