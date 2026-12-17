import { useRef, useState } from 'preact/hooks';

import { readSurvey, sizeRefusalOf, totalsOf, type Survey } from '../../editorconfig/survey.ts';
import { useAppState } from '../../hooks/use-app-state.ts';
import { usePage } from '../../hooks/use-page.ts';
import { useViewHref } from '../../hooks/use-view-href.ts';
import { counted } from '../../util/counted.ts';
import { Button } from '../primitives.ts';

import { Alert, FileDrop } from './icons.tsx';
import { LineLengths } from './line-lengths.tsx';
import {
	Actions,
	Card,
	CardBar,
	CardBody,
	CardTitle,
	Choose,
	Drop,
	Facts,
	FilledLink,
	Heading,
	Heading4,
	Lead,
	LiveStatus,
	Refusal,
	Screen,
	SmallNote,
	Title,
	Totals,
	TwoColumns,
} from './parts.ts';

const places = (count: number): string => `${count.toLocaleString('en-US')} ${count === 1 ? 'place' : 'places'}`;

/** Reads the file the visitor picked or dropped; the text never leaves the tab. */
async function readFile(file: File, product: 'csharp' | 'js' | 'python') {
	const tooLarge = sizeRefusalOf(file.size);
	return tooLarge === null ? readSurvey(await file.text(), product) : { survey: null, refused: tooLarge };
}

export function LoadScreen() {
	const { language, store } = usePage();
	const { survey } = useAppState();

	const href = useViewHref();

	const [refused, setRefused] = useState('');
	const [over, setOver] = useState(false);

	const input = useRef<HTMLInputElement>(null);
	const latest = useRef(0);
	const isCurrent = (choice: number) => input.current !== null && choice === latest.current;
	const product = language.survey?.product ?? 'csharp';

	const take = async (file: File | undefined): Promise<void> => {
		if (file === undefined) {
			return;
		}

		const choice = ++latest.current;

		try {
			const read = await readFile(file, product);

			if (!isCurrent(choice)) {
				return;
			}

			if (read.survey === null) {
				setRefused(read.refused);
				return;
			}

			setRefused('');
			store.set({ survey: { name: file.name, data: read.survey } });
		} catch {
			if (isCurrent(choice)) {
				setRefused('The file could not be read.');
			}
		}
	};

	const pick = (): void => {
		const file = input.current?.files?.[0];

		// The same file can be chosen again after it is edited, so the choice is cleared once it is taken.
		if (input.current) {
			input.current.value = '';
		}

		void take(file);
	};

	const chooseAnother = (): void => {
		latest.current++;
		store.set({ survey: null });
		setRefused('');
	};

	return (
		<Screen>
			<Heading>
				<Title>Load the survey file</Title>
				<Lead>Pick the stanza-survey.json the survey wrote. The page reads it in this tab and sends it nowhere.</Lead>
			</Heading>

			<Drop
				$over={over}
				onDragOver={(event) => {
					event.preventDefault();
					setOver(true);
				}}
				onDragLeave={() => setOver(false)}
				onDrop={(event) => {
					event.preventDefault();
					setOver(false);
					void take(event.dataTransfer?.files[0]);
				}}
			>
				<FileDrop />

				<p>
					Drop <code>stanza-survey.json</code> here, or
				</p>

				<Choose>
					Choose file
					<input ref={input} type="file" accept=".json,application/json" aria-describedby="survey-refusal" onChange={pick} />
				</Choose>
			</Drop>

			<LiveStatus role="status" id="survey-refusal">
				{refused || null}
			</LiveStatus>

			{refused !== '' && (
				<Refusal aria-hidden="true">
					<Alert />
					{refused}
				</Refusal>
			)}

			{survey !== null && (
				<>
					<ReadSummary name={survey.name} data={survey.data} onChooseAnother={chooseAnother} />

					<Actions>
						<FilledLink href={href('proposal')}>See the proposal</FilledLink>
					</Actions>
				</>
			)}

			<SmallNote>A file of another survey format, or of another product than this page, is refused with a line that says why.</SmallNote>
		</Screen>
	);
}

/** What the file holds: the facts it states and the totals of what it counted. */
function ReadSummary({ name, data, onChooseAnother }: { name: string; data: Survey; onChooseAnother(): void }) {
	const { catalog, language } = usePage();
	const totals = totalsOf(catalog, data);

	return (
		<Card aria-labelledby="read-title">
			<CardBar>
				<CardTitle id="read-title">Read from {name}</CardTitle>

				<Button type="button" onClick={onChooseAnother}>
					Choose another file
				</Button>
			</CardBar>

			<CardBody>
				<Facts>
					<div>
						<dt>Product</dt>
						<dd>{language.survey?.name}</dd>
					</div>

					<div>
						<dt>Survey format</dt>
						<dd>{`Version ${data.format}`}</dd>
					</div>

					<div>
						<dt>Files counted</dt>
						<dd>{data.files.toLocaleString('en-US')}</dd>
					</div>

					<div>
						<dt>Lines measured</dt>
						<dd>{data.lines.toLocaleString('en-US')}</dd>
					</div>
				</Facts>

				<TwoColumns>
					<div>
						<Heading4>Places counted</Heading4>

						<Totals>
							<tbody>
								<tr>
									<th scope="row">Pairs</th>
									<td>{counted(totals.pairs, 'pair')}</td>
									<td>{places(totals.pairPlaces)}</td>
								</tr>

								<tr>
									<th scope="row">Single rules</th>
									<td>{counted(totals.singles, 'rule')}</td>
									<td>{places(totals.singlePlaces)}</td>
								</tr>

								{totals.variants > 0 && (
									<tr>
										<th scope="row">Settings</th>
										<td>{counted(totals.variants, 'setting')}</td>
										<td>{places(totals.variantPlaces)}</td>
									</tr>
								)}

								<tr>
									<th scope="row">Receivers</th>
									<td>{totals.receivers} most called</td>
									<td>{totals.calls.toLocaleString('en-US')} calls</td>
								</tr>
							</tbody>
						</Totals>

						<SmallNote>
							A place is a gap or a construct a rule judges. Each place counts once per pair, whichever half it follows. A setting that picks a
							variant counts the places where its values disagree.
						</SmallNote>
					</div>

					<LineLengths lengths={data.lineLengths} />
				</TwoColumns>
			</CardBody>
		</Card>
	);
}
