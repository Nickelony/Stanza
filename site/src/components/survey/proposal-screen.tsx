import { useMemo } from 'preact/hooks';

import {
	formatShare,
	maxThreshold,
	minThreshold,
	propose,
	type PairRow,
	type Proposal,
	type SingleRow,
	type VariantRow,
} from '../../editorconfig/survey.ts';
import { useAppState } from '../../hooks/use-app-state.ts';
import { usePage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';
import { levelLabels } from '../../state/labels.ts';
import { counted } from '../../util/counted.ts';
import { generateEditorConfig } from '../../writers/editorconfig.ts';
import { surveyPropertyGroup } from '../../writers/msbuild.ts';
import { Button } from '../primitives.ts';

import { applyProposal } from './apply-proposal.ts';
import {
	Actions,
	AsideSection,
	Card,
	CardBar,
	CardTitle,
	Code,
	Columns,
	FilledLink,
	Grid,
	Heading,
	Heading4,
	Lead,
	LevelBar,
	LevelList,
	MainColumn,
	Meter,
	MeterPart,
	Mono,
	Muted,
	OptionLines,
	Picks,
	Result,
	Results,
	Screen,
	Scrolling,
	Share,
	ShareId,
	ShareText,
	SideColumn,
	SmallNote,
	Strong,
	Summary,
	Threshold,
	ThresholdRange,
	ThresholdText,
	Title,
} from './parts.ts';

const lowerFirst = (text: string): string => text.charAt(0).toLowerCase() + text.slice(1);
const quickPicks = [90, 95, 99] as const;

/** Joins IDs as a sentence does: `A`, `A and B`, `A, B and C`. */
const listed = (items: readonly string[]): string => (items.length < 2 ? items.join('') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`);

export function ProposalScreen() {
	const { catalog, store } = usePage();
	const { survey, threshold } = useAppState();

	const href = useViewHref();
	const proposal = useMemo(() => (survey === null ? null : propose(catalog, survey.data, threshold)), [catalog, survey, threshold]);

	if (proposal === null) {
		return null;
	}

	const setThreshold = (value: number): void => store.set({ threshold: value });
	const openInForm = (): void => applyProposal(catalog, store, proposal);
	const taken = proposal.pairs.filter((row) => row.result === 'first' || row.result === 'second').length;
	const emptyPairs = proposal.pairs.filter((row) => row.result === 'none').length;
	const on = proposal.singles.filter((row) => row.result === 'on').length;
	const off = proposal.singles.filter((row) => row.result === 'off').length;
	const emptySingles = proposal.singles.length - on - off;
	const mixed = proposal.pairs.length - taken - emptyPairs;
	const followedKeys = proposal.variants.filter((row) => row.result === 'value').length;
	const mixedKeys = proposal.variants.filter((row) => row.result === 'mixed').length;
	const emptyKeys = proposal.variants.length - followedKeys - mixedKeys;

	return (
		<Screen $wide>
			<Heading>
				<Title>Proposal</Title>
				<Lead>The proposal is the level that needs the fewest overrides, plus those overrides.</Lead>
			</Heading>

			<Threshold>
				<ThresholdText>
					<label id="threshold-title" htmlFor="threshold">
						Threshold
					</label>

					<Muted>
						Take a half when at least this share of its places already follows it. A pair that reaches it on neither side is mixed, and off.
					</Muted>
				</ThresholdText>

				<ThresholdRange>
					<span>{minThreshold}%</span>

					<input
						id="threshold"
						type="range"
						min={minThreshold}
						max={maxThreshold}
						step={1}
						value={threshold}
						onInput={(event) => setThreshold(Number(event.currentTarget.value))}
					/>

					<span>{maxThreshold}%</span>
					<output htmlFor="threshold">{threshold}%</output>
				</ThresholdRange>

				<Picks role="group" aria-label="Common thresholds">
					{quickPicks.map((pick) => (
						<button key={pick} type="button" aria-pressed={pick === threshold} onClick={() => setThreshold(pick)}>
							{pick}%
						</button>
					))}
				</Picks>
			</Threshold>

			<Columns>
				<MainColumn>
					<Card aria-labelledby="pairs-title">
						<CardBar>
							<CardTitle id="pairs-title">Pairs</CardTitle>
							<Muted>{`${taken} of ${proposal.pairs.length} pairs take a half; ${mixed} are mixed and off${emptyPairs > 0 ? `, ${emptyPairs} with no places` : ''}`}</Muted>
						</CardBar>

						<Scrolling>
							<Grid aria-labelledby="pairs-title">
								<thead>
									<tr>
										<th scope="col">Gap or construct</th>
										<th scope="col">Share of places that follow each half</th>

										<th scope="col" className="number">
											Places
										</th>

										<th scope="col">Result</th>
									</tr>
								</thead>

								<tbody>
									{proposal.pairs.map((row) => (
										<PairLine key={row.first.id} row={row} />
									))}
								</tbody>
							</Grid>
						</Scrolling>
					</Card>

					<Card aria-labelledby="singles-title">
						<CardBar>
							<CardTitle id="singles-title">Single rules</CardTitle>
							<Muted>{`${on} on, ${off} off${emptySingles > 0 ? `, ${emptySingles} with no places` : ''}`}</Muted>
						</CardBar>

						<Scrolling>
							<Grid aria-labelledby="singles-title">
								<thead>
									<tr>
										<th scope="col">Rule</th>
										<th scope="col">Share of places that already follow it</th>

										<th scope="col" className="number">
											Places
										</th>

										<th scope="col">Result</th>
									</tr>
								</thead>

								<tbody>
									{proposal.singles.map((row) => (
										<SingleLine key={row.id} row={row} />
									))}
								</tbody>
							</Grid>
						</Scrolling>

						<AsideSection>
							<SmallNote>
								A rule is never taken for having few findings. A rule with no places does nothing in this code, so the proposal leaves it to the
								level.
							</SmallNote>
						</AsideSection>
					</Card>

					{proposal.variants.length > 0 && (
						<Card aria-labelledby="variants-title">
							<CardBar>
								<CardTitle id="variants-title">Settings that pick a variant</CardTitle>
								<Muted>{`${followedKeys} followed, ${mixedKeys} mixed and left at the default${emptyKeys > 0 ? `, ${emptyKeys} with no places` : ''}`}</Muted>
							</CardBar>

							<Scrolling>
								<Grid aria-labelledby="variants-title">
									<thead>
										<tr>
											<th scope="col">Setting</th>
											<th scope="col">Share of places that follow each value</th>

											<th scope="col" className="number">
												Places
											</th>

											<th scope="col">Result</th>
										</tr>
									</thead>

									<tbody>
										{proposal.variants.map((row) => (
											<VariantLine key={row.key} row={row} />
										))}
									</tbody>
								</Grid>
							</Scrolling>

							<AsideSection>
								<SmallNote>
									A place counts for a setting when its values disagree on it. The proposal takes the value that the most places follow once it
									reaches the threshold, and the default when values tie, and judges the rules the setting changes by their counts under that value. A
									setting the code follows no value of stays at its default. A setting with no places is one the code sets itself, or one whose values
									never differ here, so the proposal writes no line for it: keep your own.
								</SmallNote>
							</AsideSection>
						</Card>
					)}
				</MainColumn>

				<SideColumn aria-labelledby="summary-title">
					<Card as="div">
						<Aside proposal={proposal} onOpenInForm={openInForm} checkHref={href('check')} />
					</Card>
				</SideColumn>
			</Columns>
		</Screen>
	);
}

function PairLine({ row }: { row: PairRow }) {
	return (
		<tr>
			<td>
				<Strong>{`${row.first.title} or ${lowerFirst(row.second.title)}`}</Strong>
			</td>

			<td>
				<Share>
					<Meter aria-hidden="true">
						<MeterPart $width={row.first.share} $strong={row.result === 'first'} />
						<MeterPart $width={row.second.share} $strong={row.result === 'second'} />
					</Meter>

					<ShareText>
						<ShareId $taken={row.result === 'first'}>{`${row.first.id} ${formatShare(row.first.share)}`}</ShareId>
						<ShareId $taken={row.result === 'second'}>{`${formatShare(row.second.share)} ${row.second.id}`}</ShareId>
					</ShareText>
				</Share>
			</td>

			<td className="number">{row.places.toLocaleString('en-US')}</td>

			<td>
				<Results>
					{row.result === 'mixed' && <Result $kind="mixed">Mixed, off</Result>}
					{row.result === 'none' && <Result $kind="none">No places, the level decides</Result>}
					{(row.result === 'first' || row.result === 'second') && <Result $kind="on">{`${row[row.result].id} on`}</Result>}
					{row.override && <Override />}
				</Results>
			</td>
		</tr>
	);
}

function SingleLine({ row }: { row: SingleRow }) {
	return (
		<tr>
			<th scope="row">
				<Mono>{row.id}</Mono> {row.title}
			</th>

			<td>
				<Share>
					<Meter aria-hidden="true">
						<MeterPart $width={row.share} $strong={row.result === 'on'} />
					</Meter>

					<ShareText>
						<span>{row.result === 'none' ? 'none' : formatShare(row.share)}</span>
					</ShareText>
				</Share>
			</td>

			<td className="number">{row.places.toLocaleString('en-US')}</td>

			<td>
				<Results>
					{row.result === 'on' && <Result $kind="on">On</Result>}
					{row.result === 'off' && <Result $kind="off">Off</Result>}
					{row.result === 'none' && <Result $kind="none">No places, the level decides</Result>}
					{row.override && <Override />}
				</Results>
			</td>
		</tr>
	);
}

function VariantLine({ row }: { row: VariantRow }) {
	return (
		<tr>
			<th scope="row">
				<Mono>{row.key}</Mono>
			</th>

			<td>
				<Share>
					{row.values.map((entry) => (
						<ShareText key={entry.value}>
							<ShareId $taken={row.value === entry.value}>{entry.value}</ShareId>
							<span>{row.result === 'none' ? 'none' : formatShare(entry.share)}</span>
						</ShareText>
					))}
				</Share>
			</td>

			<td className="number">{row.places.toLocaleString('en-US')}</td>

			<td>
				<Results>
					{row.result === 'value' && <Result $kind="on">{row.value === row.defaultValue ? `${row.value}, the default` : row.value}</Result>}
					{row.result === 'mixed' && <Result $kind="mixed">{`Mixed, stays ${row.defaultValue}`}</Result>}
					{row.result === 'none' && <Result $kind="none">No places: the code sets it, or no value differs</Result>}

					{row.result === 'value' && row.value !== row.defaultValue && !row.written && (
						<Result $kind="none" title={`${listed(row.readers)} read it, and none of them is on in the proposal`}>
							Not written
						</Result>
					)}
				</Results>
			</td>
		</tr>
	);
}

function Override() {
	return (
		<Result $kind="none" title="Differs from the proposed level, so the .editorconfig sets it">
			Override
		</Result>
	);
}

/** The proposed level and overrides, what each level would need, the options the counts give and the text the proposal writes. */
function Aside({ proposal, onOpenInForm, checkHref }: { proposal: Proposal; onOpenInForm(): void; checkHref: string }) {
	const { catalog } = usePage();

	const text = generateEditorConfig(catalog, proposal.config);
	const properties = surveyPropertyGroup(proposal.config);
	const most = Math.max(...proposal.levels.map((entry) => entry.overrides), 1);

	return (
		<>
			<CardBar>
				<CardTitle id="summary-title">Proposed configuration</CardTitle>
			</CardBar>

			<Summary>{proposal.summary}</Summary>

			<AsideSection>
				<Muted>
					The check uses {proposal.config.formatter} and keeps each project's StanzaSeverity. {levelLabels[proposal.level]} sets the{' '}
					{counted(proposal.uncounted, 'rule')} the survey does not count.
				</Muted>
			</AsideSection>

			<AsideSection>
				<Heading4>Overrides each level would need</Heading4>

				<LevelList>
					{proposal.levels.map((entry) => (
						<li key={entry.level}>
							<span style={{ fontWeight: entry.level === proposal.level ? 700 : 400 }}>
								{levelLabels[entry.level]}
								{entry.level === proposal.level ? ', proposed' : ''}
							</span>

							<LevelBar $width={(entry.overrides / most) * 100} $chosen={entry.level === proposal.level} aria-hidden="true" />
							<span>{entry.overrides}</span>
						</li>
					))}
				</LevelList>
			</AsideSection>

			<AsideSection>
				<Heading4>Options from the data</Heading4>

				<OptionLines>
					{proposal.lineLimit === null ? (
						<SmallNote>
							<code>stanza_max_line_length</code> is left out: the counts give no 99th percentile.
						</SmallNote>
					) : (
						<div>
							<code>stanza_max_line_length = {proposal.lineLimit.limit}</code>

							<SmallNote>
								The survey estimates that 99% of lines are {proposal.lineLimit.p99} columns or shorter. It rounds the limit up to the next 10.
							</SmallNote>
						</div>
					)}

					{proposal.roots !== null && proposal.roots.value !== null && (
						<div>
							<code>stanza_receiver_roots = {proposal.roots.value}</code>

							<SmallNote>
								The {proposal.roots.top.length === 3 ? 'three' : proposal.roots.top.length} most-called receivers:{' '}
								{proposal.roots.top.map((receiver) => `${receiver.name} ${receiver.calls.toLocaleString('en-US')}`).join(', ')}.
							</SmallNote>

							<SmallNote>
								{proposal.roots.written
									? 'Written, because a rule that reads it is on.'
									: `Not written: ${listed(proposal.roots.readers)} read it, and none of them is on.`}
							</SmallNote>
						</div>
					)}
				</OptionLines>
			</AsideSection>

			<AsideSection>
				<Heading4>.editorconfig</Heading4>
				<Muted>what the proposal writes</Muted>
				<Code aria-label="The proposed .editorconfig">{text}</Code>
				<Heading4>MSBuild properties</Heading4>
				<Muted>the level and formatter the check uses</Muted>
				<Code aria-label="The proposed MSBuild properties">{properties}</Code>
			</AsideSection>

			<AsideSection>
				<Actions>
					<FilledLink href={checkHref}>Check the proposal</FilledLink>

					<Button type="button" onClick={onOpenInForm}>
						Open it in the form
					</Button>
				</Actions>
			</AsideSection>
		</>
	);
}
