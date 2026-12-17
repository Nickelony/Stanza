import { css } from '@emotion/react';
import styled from '@emotion/styled';

import { sideBySide } from '../../util/breakpoints.ts';
import { codeFace, controlFace, srOnly } from '../primitives.ts';

/** The face of a link that looks like the filled button: the accent, the way the picked segment of a picker is. */
const filledFace = css`
	display: inline-flex;
	align-items: center;
	padding: 5px 12px;
	border: 1px solid var(--accent);
	border-radius: var(--radius);
	background: var(--accent);
	color: var(--surface);
	font-weight: 600;
	text-decoration: none;
	gap: 6px;

	&:hover {
		filter: brightness(1.08);
	}

	@media (forced-colors: active) {
		forced-color-adjust: none;
		border-color: ButtonText;
		background: Highlight;
		color: HighlightText;
	}
`;

export const FilledLink = styled.a`
	${filledFace};
`;

/** The arrow after the label of the filled link. */
export const Icon = styled.svg`
	flex: none;
	stroke-width: 2;
	stroke-linecap: round;
	stroke: currentColor;
	fill: none;
	stroke-linejoin: round;
`;

export const FilledButton = styled.button`
	${filledFace};
	font: inherit;
	font-weight: 600;
	cursor: pointer;
`;

/** A button that reads as a link, for an action that stays on the page. */
export const LinkButton = styled.button`
	padding: 0;
	border: 0;
	background: none;
	color: var(--accent);
	text-decoration: underline;
	cursor: pointer;
`;

/** The quiet panel above the pickers: a grey card with the way in. */
export const EntryPanel = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	padding: 8px 10px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--surface-2);
	gap: 8px 12px;
`;

export const EntryText = styled.div`
	flex: 1 1 220px;
	min-width: 0;
`;

export const EntryTitle = styled.h2`
	margin: 0;
	font-size: 13px;
	font-weight: 600;
`;

export const EntryNote = styled.p`
	margin: 2px 0 0;
	color: var(--muted);
	font-size: 12px;
	text-wrap: pretty;
`;

/** The line that says the pickers below the panel are the manual way. */
export const ByHand = styled.p`
	display: flex;
	align-items: center;
	margin: 0;
	color: var(--muted);
	font-size: 12px;
	gap: 8px;

	&::after {
		content: '';
		flex: 1;
		height: 1px;
		background: var(--border);
	}
`;

/** Stays at the top of the left pane while the list scrolls, with the summary of the settings above the tabs once the pickers are out of view. */
export const StickyBox = styled.div`
	position: sticky;
	z-index: 2;
	top: 0;
	flex: none;
	background: var(--surface);
`;

export const SummaryBar = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	padding: 6px 12px;
	border-bottom: 1px solid var(--border);
	background: var(--surface-2);
	font-size: 13px;
	gap: 4px 10px;
`;

export const SummaryText = styled.span`
	min-width: 0;
	color: var(--muted);
`;

export const SummaryActions = styled.span`
	display: flex;
	margin-left: auto;
	gap: 4px 12px;
`;

/** The scrolling area of a survey screen; the wide layout clips the page, so the screen scrolls alone. */
export const Scroller = styled.div`
	${sideBySide} {
		flex: 1;
		min-height: 0;
		overflow: auto;
	}
`;

export const Steps = styled.nav`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	padding: 8px 16px;
	border-bottom: 1px solid var(--border);
	background: var(--surface);
	font-size: 13px;
	gap: 6px 20px;

	& a {
		padding: 1px 0;
		border-bottom: 2px solid transparent;
		text-decoration: none;
	}

	& a:hover {
		border-bottom-color: var(--border-strong);
	}

	& a[aria-current='step'] {
		border-bottom-color: var(--accent);
		color: var(--text);
		font-weight: 600;
	}
`;

export const Back = styled.a`
	color: var(--muted);
`;

export const StepsRule = styled.span`
	width: 1px;
	height: 16px;
	background: var(--border);
`;

export const Screen = styled.main<{ $wide?: boolean }>`
	display: flex;
	flex-direction: column;
	max-width: ${(props) => (props.$wide ? '1240px' : '960px')};
	margin: 0 auto;
	padding: 24px 16px 48px;
	gap: 16px;
`;

export const Heading = styled.div`
	display: flex;
	flex-direction: column;
	gap: 6px;
`;

export const TitleLine = styled.div`
	display: flex;
	align-items: center;
	gap: 10px;
`;

export const Title = styled.h2`
	margin: 0;
	font-size: 22px;
	font-weight: 600;
`;

export const Lead = styled.p`
	max-width: 720px;
	margin: 0;
	color: var(--muted);
	text-wrap: pretty;
`;

export const Muted = styled.span`
	color: var(--muted);
	font-size: 12px;
`;

/** A label such as Planned or Sample data. */
export const Badge = styled.span<{ $warn?: boolean }>`
	padding: 0 6px;
	border: 1px solid ${(props) => (props.$warn ? 'var(--sev-warning)' : 'var(--border-strong)')};
	border-radius: var(--radius);
	color: ${(props) => (props.$warn ? 'var(--text)' : 'var(--muted)')};
	font-size: 12px;
	font-weight: ${(props) => (props.$warn ? 600 : 400)};
`;

export const Note = styled.div`
	display: flex;
	align-items: flex-start;
	padding: 10px 12px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--surface);
	gap: 10px;

	& > svg {
		flex: none;
		width: 18px;
		height: 18px;
		margin-top: 1px;
		stroke-width: 2;
		stroke-linecap: round;
		stroke: var(--accent);
		fill: none;
		stroke-linejoin: round;
	}

	& > p {
		margin: 0;
		text-wrap: pretty;
	}
`;

export const Card = styled.section`
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--surface);
`;

export const CardBar = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: baseline;
	padding: 8px 12px;
	border-bottom: 1px solid var(--border);
	gap: 4px 12px;
`;

export const CardTitle = styled.h3`
	margin: 0;
	font-size: 15px;
	font-weight: 600;
`;

export const CardBody = styled.div`
	display: flex;
	flex-direction: column;
	padding: 12px;
	gap: 10px;
`;

export const Label = styled.div`
	color: var(--muted);
	font-size: 12px;
`;

/** A command with its Copy button beside it. */
export const Command = styled.div`
	display: flex;
	align-items: stretch;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--code-bg);

	& > div {
		display: flex;
		flex: none;
		align-items: flex-start;
		margin: 5px;
		gap: var(--button-gap);
	}
`;

export const CommandText = styled.pre`
	flex: 1;
	min-width: 0;
	margin: 0;
	padding: 8px 12px;
	overflow: auto;
	color: var(--code-fg);
	font-family: var(--mono);
	font-size: 12.5px;
	line-height: 1.55;
`;

export const Planned = styled.pre`
	${codeFace};
	margin: 0;
	padding: 8px 12px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	color: var(--muted);
`;

export const Details = styled.details`
	color: var(--muted);
	font-size: 13px;

	& summary {
		cursor: pointer;
	}

	& p {
		margin: 4px 0 0;
		text-wrap: pretty;
	}
`;

export const Writes = styled.p`
	display: flex;
	flex-wrap: wrap;
	align-items: baseline;
	margin: 0;
	padding-top: 8px;
	border-top: 1px solid var(--border);
	color: var(--muted);
	font-size: 13px;
	gap: 4px 8px;

	& code {
		color: var(--text);
		font-weight: 600;
	}
`;

export const SmallNote = styled.p`
	margin: 0;
	color: var(--muted);
	font-size: 12px;
	text-wrap: pretty;
`;

export const PlannedGrid = styled.div`
	display: grid;
	grid-template-columns: repeat(auto-fit, minmax(min(380px, 100%), 1fr));
	gap: 16px;
`;

export const Actions = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	gap: 10px 16px;
`;

/** The drop zone of the file; it takes the accent while a file is dragged over it. */
export const Drop = styled.div<{ $over: boolean }>`
	display: flex;
	flex-direction: column;
	align-items: center;
	padding: 24px 16px;
	border: 2px dashed ${(props) => (props.$over ? 'var(--accent)' : 'var(--border-strong)')};
	border-radius: var(--radius);
	background: ${(props) => (props.$over ? 'var(--accent-soft)' : 'var(--surface)')};
	gap: 8px;

	& > svg {
		width: 28px;
		height: 28px;
		stroke-width: 1.6;
		stroke-linecap: round;
		stroke: var(--muted);
		fill: none;
		stroke-linejoin: round;
	}

	& > p {
		margin: 0;
	}
`;

/** The label that opens the file picker; the input inside it stays in the page for the keyboard and the screen reader. */
export const Choose = styled.label`
	${controlFace};
	padding: 3px 10px;
	cursor: pointer;

	&:hover {
		background: var(--surface-2);
	}

	&:has(input:focus-visible) {
		outline: 2px solid var(--focus);
		outline-offset: 1px;
	}

	& > input {
		${srOnly};
	}
`;

export const Refusal = styled.p`
	display: flex;
	align-items: center;
	margin: 0;
	padding: 8px 12px;
	border: 1px solid var(--sev-error);
	border-left-width: 3px;
	border-radius: var(--radius);
	background: var(--surface);
	gap: 8px;

	& > svg {
		flex: none;
		width: 16px;
		height: 16px;
		stroke-width: 2;
		stroke-linecap: round;
		stroke: var(--sev-error);
		fill: none;
		stroke-linejoin: round;
	}
`;

export const LiveStatus = styled.p`
	${srOnly};
`;

export const Facts = styled.dl`
	display: grid;
	grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
	margin: 0;
	gap: 8px 16px;

	& div {
		min-width: 0;
	}

	& dt {
		color: var(--muted);
		font-size: 12px;
	}

	& dd {
		margin: 0;
		font-weight: 600;
		font-variant-numeric: tabular-nums;
	}
`;

export const TwoColumns = styled.div`
	display: grid;
	grid-template-columns: repeat(auto-fit, minmax(min(360px, 100%), 1fr));
	gap: 16px;
`;

export const Heading4 = styled.h4`
	margin: 0 0 4px;
	font-size: 13px;
	font-weight: 600;
`;

export const Totals = styled.table`
	width: 100%;
	border-collapse: collapse;
	font-variant-numeric: tabular-nums;

	& th,
	& td {
		padding: 4px 0;
		border-bottom: 1px solid var(--border);
		font-weight: 400;
		text-align: left;
	}

	& td:last-child {
		text-align: right;
	}
`;

export const Chart = styled.div`
	display: flex;
	position: relative;
	align-items: flex-end;
	height: 100px;
	padding-top: 14px;
	border-bottom: 1px solid var(--border-strong);
	gap: 2px;
`;

export const Bar = styled.span<{ $height: number; $over: boolean }>`
	flex: 1;
	height: ${(props) => props.$height}%;
	min-height: 2px;
	background: ${(props) => (props.$over ? 'var(--border-strong)' : 'var(--accent)')};
`;

export const Limit = styled.span<{ $at: number }>`
	position: absolute;
	top: 0;
	bottom: 0;
	left: ${(props) => props.$at}%;
	border-left: 1px dashed var(--text);
	font-size: 11px;
	white-space: nowrap;

	& > span {
		padding-left: 4px;
	}
`;

export const Axis = styled.div`
	display: flex;
	margin-top: 2px;
	color: var(--muted);
	font-size: 11px;
	gap: 2px;

	& > span {
		flex: 1;
		overflow: hidden;
		text-align: left;
		white-space: nowrap;
	}
`;

export const Threshold = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	padding: 12px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--surface);
	gap: 10px 24px;
`;

export const ThresholdText = styled.div`
	display: flex;
	flex: 1 1 360px;
	flex-direction: column;
	gap: 4px;

	& label {
		font-weight: 600;
	}
`;

export const ThresholdRange = styled.div`
	display: flex;
	flex: 1 1 360px;
	align-items: center;
	gap: 12px;

	& input {
		flex: 1;
		min-width: 120px;
		accent-color: var(--accent);
	}

	& output {
		${controlFace};
		min-width: 52px;
		padding: 2px 8px;
		font-weight: 600;
		text-align: center;
	}

	& span {
		color: var(--muted);
		font-size: 12px;
	}
`;

export const Picks = styled.div`
	display: flex;
	overflow: hidden;
	border: 1px solid var(--border-strong);
	border-radius: var(--radius);

	& button {
		padding: 2px 12px;
		border: 0;
		background: var(--surface);
		cursor: pointer;
	}

	& button + button {
		border-left: 1px solid var(--border-strong);
	}

	& button[aria-pressed='true'] {
		background: var(--accent);
		color: var(--surface);
	}

	@media (forced-colors: active) {
		& button[aria-pressed='true'] {
			forced-color-adjust: none;
			background: Highlight;
			color: HighlightText;
		}
	}
`;

export const Columns = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: flex-start;
	gap: 16px;
`;

export const MainColumn = styled.div`
	display: flex;
	flex: 999 1 640px;
	flex-direction: column;
	min-width: 0;
	gap: 16px;
`;

export const SideColumn = styled.aside`
	flex: 1 1 340px;
	min-width: 0;
`;

export const Scrolling = styled.div`
	overflow-x: auto;
`;

export const Grid = styled.table`
	width: 100%;
	min-width: 680px;
	border-collapse: collapse;

	& caption {
		${srOnly};
	}

	& th {
		padding: 4px 12px;
		border-bottom: 1px solid var(--border);
		background: var(--surface-2);
		color: var(--muted);
		font-size: 12px;
		font-weight: 600;
		text-align: left;
	}

	& td,
	& tbody th {
		padding: 8px 12px;
		border-bottom: 1px solid var(--border);
		background: transparent;
		color: var(--text);
		font-size: inherit;
		font-weight: 400;
		vertical-align: middle;
	}

	& th.number,
	& td.number {
		text-align: right;
		font-variant-numeric: tabular-nums;
	}
`;

export const Strong = styled.div`
	font-weight: 600;
`;

export const Share = styled.div`
	display: flex;
	flex-direction: column;
	gap: 3px;
`;

export const Meter = styled.div`
	display: flex;
	height: 8px;
	overflow: hidden;
	border-radius: 2px;
	background: var(--border);
`;

export const MeterPart = styled.span<{ $width: number; $strong: boolean }>`
	width: ${(props) => props.$width}%;
	opacity: ${(props) => (props.$strong ? 1 : 0.45)};
	background: ${(props) => (props.$strong ? 'var(--accent)' : 'var(--sev-suggestion)')};
`;

export const ShareText = styled.div`
	display: flex;
	justify-content: space-between;
	font-size: 12px;
	font-variant-numeric: tabular-nums;
	gap: 8px;
`;

export const ShareId = styled.span<{ $taken: boolean }>`
	color: ${(props) => (props.$taken ? 'var(--text)' : 'var(--muted)')};
	font-family: var(--mono);
	font-weight: ${(props) => (props.$taken ? 700 : 400)};
`;

export const Results = styled.div`
	display: flex;
	flex-wrap: wrap;
	align-items: center;
	gap: 4px 6px;
`;

/** The result of a pair or a rule: filled when a half or the rule is on, dashed when it is off, as the off dot of the rule list is. */
export const Result = styled.span<{ $kind: 'on' | 'off' | 'mixed' | 'none' }>`
	padding: 1px 8px;
	border: 1px ${(props) => (props.$kind === 'mixed' || props.$kind === 'off' ? 'dashed' : 'solid')}
		${(props) => (props.$kind === 'on' ? 'var(--accent)' : 'var(--border-strong)')};
	border-radius: var(--radius);
	background: ${(props) => (props.$kind === 'on' ? 'var(--accent-soft)' : 'none')};
	color: ${(props) => (props.$kind === 'on' ? 'var(--text)' : 'var(--muted)')};
	font-size: 12.5px;
`;

export const Mono = styled.span`
	font-family: var(--mono);
`;

export const Summary = styled.div`
	padding: 12px;
	font-size: 17px;
	font-weight: 600;
`;

export const AsideSection = styled.div`
	padding: 12px;
	border-top: 1px solid var(--border);
`;

export const LevelList = styled.ul`
	margin: 0;
	padding: 0;
	list-style: none;

	& li {
		display: grid;
		grid-template-columns: 130px minmax(0, 1fr) 32px;
		align-items: center;
		padding: 2px 0;
		gap: 8px;
		font-variant-numeric: tabular-nums;
	}

	& li > span:last-child {
		text-align: right;
	}
`;

export const LevelBar = styled.span<{ $width: number; $chosen: boolean }>`
	display: block;
	height: 8px;
	background: var(--border);

	&::after {
		content: '';
		display: block;
		width: ${(props) => props.$width}%;
		height: 100%;
		opacity: ${(props) => (props.$chosen ? 1 : 0.45)};
		background: ${(props) => (props.$chosen ? 'var(--accent)' : 'var(--sev-suggestion)')};
	}
`;

export const OptionLines = styled.div`
	display: flex;
	flex-direction: column;
	gap: 8px;
`;

export const Code = styled.pre`
	${codeFace};
	margin: 0;
	padding: 8px 12px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	white-space: pre-wrap;
`;

export const StepList = styled.ol`
	display: flex;
	flex-direction: column;
	margin: 0;
	padding-left: 20px;
	gap: 10px;

	& li > div {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 6px 12px;
	}
`;

export const Result2 = styled.div`
	display: flex;
	flex-direction: column;
	padding: 12px;
	border: 1px solid var(--border);
	border-radius: var(--radius);
	background: var(--surface-2);
	gap: 4px;
`;

export const Big = styled.div`
	font-size: 26px;
	font-weight: 600;
`;

export const Inline = styled.div`
	display: flex;
	align-items: center;
	gap: 8px;
`;

export const Add = styled.span`
	color: var(--add-fg);
`;

export const Del = styled.span`
	color: var(--del-fg);
`;
