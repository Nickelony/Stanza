import { blobUrl } from '../../address/links.ts';
import { useLanguage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';

import { CopyButton } from './copy-button.tsx';
import { Lock } from './icons.tsx';
import {
	Actions,
	Badge,
	Card,
	CardBar,
	CardBody,
	CardTitle,
	Command,
	CommandText,
	Details,
	FilledLink,
	Heading,
	Label,
	Lead,
	Muted,
	Note,
	Planned,
	PlannedGrid,
	Screen,
	SmallNote,
	Title,
	Writes,
} from './parts.ts';

const command = 'pwsh survey.ps1 -Solution MyApp.slnx';

export function RunScreen() {
	const href = useViewHref();
	const language = useLanguage();

	return (
		<Screen>
			<Heading>
				<Title>Survey your code</Title>

				<Lead>
					The survey runs on your machine and counts how your code lays out each gap and construct that Stanza judges. The next step reads its file in
					this page.
				</Lead>
			</Heading>

			<Note role="note">
				<Lock />

				<p>
					<strong>Nothing leaves your machine.</strong> The file holds counts, with no code and no paths; the only names in it are your five
					most-called receivers. This page reads it in your browser and uploads nothing.
				</p>
			</Note>

			<Card aria-labelledby="cs-title">
				<CardBar>
					<CardTitle id="cs-title">{language.survey?.name}</CardTitle>
					<Muted>Needs the .NET SDK, a solution that builds, and Nickelony.Stanza.Analyzers</Muted>
				</CardBar>

				<CardBody>
					<div>
						<Label>From the folder of your solution, run</Label>

						<Command>
							<CommandText>{command}</CommandText>

							<div>
								<CopyButton text={command} />
							</div>
						</Command>
					</div>

					<Details>
						<summary>How the survey counts</summary>

						<p>
							It runs builds at level <code>none</code>: one enables the first half of every pair, the other the second half. Both halves of a pair
							judge the same places, so the findings of the two builds add up to every place the pair judges. The single rules report the places they
							already follow, so each has its own share too.
						</p>

						<p>
							A setting that picks a variant, such as <code>stanza_region_padding</code>, has a half for each value, which further builds measure
							beside the same rules. The proposal takes the value that the code follows, and the default when it follows none. A setting that your
							.editorconfig already sets counts no place, so keep your own line for it.
						</p>
					</Details>

					<Writes>
						<span>Writes</span>
						<code>stanza-survey.json</code>

						<span>
							in the solution folder, with counts per rule and per value of each such setting, a line-length histogram and the survey format version.
						</span>
					</Writes>

					<SmallNote>
						survey.ps1 is a script for now and is{' '}
						<a href={`${blobUrl}/dotnet/survey.ps1`} target="_blank" rel="noopener">
							on GitHub
						</a>
						. A later version of stanza-format takes it over as a flag.
					</SmallNote>
				</CardBody>
			</Card>

			<PlannedGrid>
				<Card aria-labelledby="js-title">
					<CardBar>
						<CardTitle id="js-title">JS/TS</CardTitle>
						<Badge>Planned</Badge>
					</CardBar>

					<CardBody>
						<Planned>[JS survey command]</Planned>

						<SmallNote>
							Counts the gaps the ESLint plugin claims and keeps, and writes the same <code>stanza-survey.json</code>.
						</SmallNote>
					</CardBody>
				</Card>

				<Card aria-labelledby="py-title">
					<CardBar>
						<CardTitle id="py-title">Python</CardTitle>
						<Badge>Planned</Badge>
					</CardBar>

					<CardBody>
						<Planned>stanza-py check [JSON format flag] &gt; stanza-survey.json</Planned>

						<SmallNote>
							A JSON format of <code>stanza-py check</code> gives the counts. The flag is not named yet.
						</SmallNote>
					</CardBody>
				</Card>
			</PlannedGrid>

			<Actions>
				<FilledLink href={href('load')}>I have stanza-survey.json</FilledLink>
			</Actions>
		</Screen>
	);
}
