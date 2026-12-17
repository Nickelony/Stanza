import { useMemo } from 'preact/hooks';

import { checkCommand, proposalFile, propose } from '../../editorconfig/survey.ts';
import { useAppState } from '../../hooks/use-app-state.ts';
import { usePage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';
import { saveFile } from '../../util/clipboard.ts';
import { generateEditorConfig } from '../../writers/editorconfig.ts';
import { surveyPropertyGroup } from '../../writers/msbuild.ts';
import { Button } from '../primitives.ts';

import { applyProposal } from './apply-proposal.ts';
import { CopyButton } from './copy-button.tsx';
import {
	Actions,
	Add,
	Badge,
	Big,
	Card,
	CardBar,
	CardBody,
	CardTitle,
	Code,
	Command,
	CommandText,
	Del,
	Heading,
	Heading4,
	Inline,
	Lead,
	Muted,
	Result2,
	Screen,
	SmallNote,
	StepList,
	Title,
} from './parts.ts';

const fixCommand = 'stanza-format --all';

export function CheckScreen() {
	const { catalog, store } = usePage();
	const { survey, threshold } = useAppState();

	const href = useViewHref();
	const proposal = useMemo(() => (survey === null ? null : propose(catalog, survey.data, threshold)), [catalog, survey, threshold]);

	if (proposal === null) {
		return null;
	}

	const text = generateEditorConfig(catalog, proposal.config);
	const command = checkCommand(proposal.config);
	const properties = surveyPropertyGroup(proposal.config);

	return (
		<Screen>
			<Heading>
				<Title>Check and take it</Title>

				<Lead>
					{proposal.summary}, at a threshold of {threshold}%. Before you commit to it, see how many lines one fix run would change.
				</Lead>
			</Heading>

			<Card aria-labelledby="check-title">
				<CardBar>
					<CardTitle id="check-title">Check the proposal on your code</CardTitle>
				</CardBar>

				<CardBody>
					<StepList>
						<li>
							<div>
								<span>Save the proposal beside your solution.</span>

								<Button type="button" onClick={() => saveFile(proposalFile, text)}>
									Download {proposalFile}
								</Button>
							</div>
						</li>

						<li>
							<div>Run the check from the same folder.</div>

							<Command>
								<CommandText>{command}</CommandText>

								<div>
									<CopyButton text={command} />
								</div>
							</Command>
						</li>
					</StepList>

					<SmallNote>
						The check makes a git worktree, so your own files stay as they are. There it runs <code>stanza-format --all</code> at level{' '}
						<code>none</code> and commits the result as the baseline, then runs it with the proposal and commits that. The check shows{' '}
						<code>git diff --shortstat</code> and counts files and lines with <code>git diff --numstat</code>. Changes in both runs are not counted,
						and neither is the <code>.editorconfig</code> itself.
					</SmallNote>

					<Result2>
						<Inline>
							<Muted>Result</Muted>
							<Badge $warn>Sample data</Badge>
						</Inline>

						<Big>37 lines in 12 files</Big>
						<Muted>change between the baseline commit and the proposal commit.</Muted>

						<Muted>
							More than you expected? <a href={href('proposal')}>Raise the threshold</a> and check again.
						</Muted>

						<Code aria-label="Sample output of the check">
							{
								'Committed the baseline: stanza-format --all at level none\nCommitted the proposal: stanza-format --all with stanza-proposal.editorconfig\ngit diff --shortstat baseline proposal\n 12 files changed, '
							}

							<Add>25 insertions(+)</Add>
							{', '}
							<Del>12 deletions(-)</Del>
							{'\nResult: 37 lines in 12 files'}
						</Code>
					</Result2>
				</CardBody>
			</Card>

			<Card aria-labelledby="take-title">
				<CardBar>
					<CardTitle id="take-title">Take it</CardTitle>
					<Muted>Apply the settings you checked, then run the fixes once.</Muted>
				</CardBar>

				<CardBody>
					<div>
						<Heading4>MSBuild properties</Heading4>

						<SmallNote>
							Set or replace StanzaLevel and StanzaFormatter in each .csproj or a shared Directory.Build.props. Check that no later setting overrides
							them.
						</SmallNote>

						<Code aria-label="MSBuild properties of the proposal">{properties}</Code>
					</div>

					<div>
						<Heading4>.editorconfig</Heading4>

						<SmallNote>
							If you have an .editorconfig beside your solution, append the proposal to it. Otherwise, download the new file there.
						</SmallNote>

						<Actions>
							<CopyButton text={text} />

							<Button type="button" onClick={() => saveFile('.editorconfig', text)}>
								Download new .editorconfig
							</Button>
						</Actions>

						<Code aria-label="The proposed .editorconfig">{text}</Code>
					</div>

					<div>
						<Heading4>Run the fixes once</Heading4>
						<Muted>From the same folder, after the .editorconfig is in place.</Muted>

						<Command>
							<CommandText>{fixCommand}</CommandText>

							<div>
								<CopyButton text={fixCommand} />
							</div>
						</Command>
					</div>

					<Actions>
						<Button type="button" onClick={() => applyProposal(catalog, store, proposal)}>
							Open it in the form
						</Button>

						<Muted>The form shows each override, so you can tune it there.</Muted>
					</Actions>
				</CardBody>
			</Card>
		</Screen>
	);
}
