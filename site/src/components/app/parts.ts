import styled from '@emotion/styled';

import { sideBySide } from '../../util/breakpoints.ts';

/** The ID of the pane that scrolls on the wide layout, which the survey's summary line watches. */
export const leftPaneId = 'left-pane';

export const Layout = styled.main`
	${sideBySide} {
		display: grid;
		grid-template-columns: minmax(420px, min(34vw, 720px)) minmax(0, 1fr);
		flex: 1;
		min-height: 0;
	}
`;

export const LeftPane = styled.div`
	display: flex;
	flex-direction: column;
	min-width: 0;
	border-bottom: 1px solid var(--border);
	background: var(--surface);

	/*
	 * The pane scrolls as one, so the pickers scroll away with the lists and the tabs and the filter row stay pinned at its top.
	 * The pinned bar sets its height, which a row scrolled into view keeps clear of.
	 */
	${sideBySide} {
		min-height: 0;
		overflow-y: auto;
		border-right: 1px solid var(--border);
		border-bottom: 0;
		scroll-padding-top: calc(var(--sticky-height, 0px) + 28px);
	}
`;

export const RightPane = styled.div`
	min-width: 0;

	${sideBySide} {
		display: grid;
		/* The column takes the pane's width and not its widest line, so a long line of the output scrolls inside its block. */
		grid-template-columns: minmax(0, 1fr);
		grid-template-rows: minmax(0, 1fr) auto;
		min-height: 0;
	}
`;
