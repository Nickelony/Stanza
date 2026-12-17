// @vitest-environment happy-dom

import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/preact';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { openingState } from '../../src/address/hash.ts';
import { App } from '../../src/components/app/app.tsx';
import { importEditorConfig } from '../../src/editorconfig/import.ts';
import type { Survey } from '../../src/editorconfig/survey.ts';
import { csharp } from '../../src/languages/csharp.ts';
import { javascript } from '../../src/languages/javascript.ts';
import type { Language } from '../../src/languages/language.ts';
import { markup } from '../../src/languages/markup.ts';
import { emptyConfig } from '../../src/state/config.ts';
import { PageProvider } from '../../src/state/page-context.tsx';
import { createStore, type AppState, type Store } from '../../src/state/store.ts';
import { generateEditorConfig } from '../../src/writers/editorconfig.ts';
import { catalog, option, rule } from '../fixtures.ts';

const rules = [
	rule('ZA0001'),
	rule('ZA0002', { onByDefault: false, level: 'opt-in' }),
	rule('ZA0003'),
	rule('ZA0004', { onByDefault: false }),
	rule('ZA0005'),
	rule('ZA0006'),
];

const pairs = [{ first: 'ZA0001', second: 'ZA0002', defaultHalf: 'ZA0001', ownerWhenBothEnabled: 'ZA0001' }];
const shapes = option('stanza_declaration_shapes', { kind: 'enum', choices: ['merge', 'split'], defaultValue: 'merge', rules: ['ZA0003'] });
const sample = catalog(rules, [option('stanza_max_line_length', { audience: 'both' }), shapes], pairs);

/** The second half of the pair is followed in 99 of 100 places, and the three single rules in all of them. */
const counted: Survey = {
	format: 2,
	variants: {},
	files: 12,
	lines: 3400,

	rules: {
		ZA0001: { findings: 99 },
		ZA0002: { findings: 1 },
		ZA0003: { findings: 0, followed: 100 },
		ZA0005: { findings: 0, followed: 100 },
		ZA0006: { findings: 0, followed: 100 },
	},

	lineLengths: { bucket: 10, counts: [0, 1700, 1700], over: 0 },
	receivers: [{ name: 'db', calls: 9 }],
};

const loaded = { name: 'stanza-survey.json', data: counted };

/** The same code, which follows the second value of a setting that picks a variant and not its default. */
const loadedWithVariants = {
	name: 'stanza-survey.json',

	data: {
		...counted,
		variants: { stanza_declaration_shapes: { places: 10, values: { merge: { findings: 10, rules: {} }, split: { findings: 0, rules: {} } } } },
	},
};

function renderPage(initial: Partial<AppState> = {}, language: Language = csharp): Store {
	const store = createStore({ ...openingState(sample, '', language), ...initial });

	render(
		<PageProvider page={{ language, catalog: sample, store }}>
			<App />
		</PageProvider>,
	);

	return store;
}

const fileOf = (text: string): File => new File([text], 'stanza-survey.json', { type: 'application/json' });

async function pick(file: File): Promise<void> {
	const input = document.querySelector<HTMLInputElement>('input[type="file"]')!;

	Object.defineProperty(input, 'files', { configurable: true, value: [file] });
	fireEvent.change(input);
}

afterEach(() => {
	cleanup();
	vi.unstubAllGlobals();
	window.history.replaceState(null, '', window.location.pathname);
});

describe('the way in on the C# page', () => {
	it('offers the survey above the pickers, as a link that opens the first screen', () => {
		renderPage();

		const settings = screen.getByRole('region', { name: 'Settings' });
		const link = within(settings).getByRole('link', { name: /Survey my code/ });

		expect(within(settings).getByRole('heading', { name: 'Have code already? Start from it.' })).toBeTruthy();
		expect(within(settings).getByText('Or set it by hand')).toBeTruthy();
		expect(link.getAttribute('href')).toBe('#sel=ZA0001&survey=run');
		expect(settings.querySelector('[role="radiogroup"], input[name="level"]')).toBeTruthy();
	});

	it('is not on the Markup page or the JS page, which have no survey', () => {
		renderPage({}, markup);
		expect(screen.queryByText('Have code already? Start from it.')).toBeNull();

		cleanup();
		renderPage({}, javascript);
		expect(screen.queryByText('Have code already? Start from it.')).toBeNull();
	});

	it('carries the form in the address of the link, so Back returns to it', () => {
		renderPage({ config: { ...emptyConfig(), level: 'stanza' } });
		expect(screen.getAllByRole('link', { name: /Survey my code/ })[0]!.getAttribute('href')).toBe('#level=stanza&sel=ZA0001&survey=run');
	});

	/** Stubs the observer, which records the options it was made with, and the media query of the stacked layout. */
	function stubLayout(stackedNow: boolean) {
		const made: Array<{ root: Element | null; notify: (entries: unknown[]) => void }> = [];
		const listeners: Array<() => void> = [];
		const state = { stacked: stackedNow };

		vi.stubGlobal(
			'IntersectionObserver',

			class {
				constructor(callback: (entries: unknown[]) => void, options: { root: Element | null }) {
					made.push({ root: options.root, notify: callback });
				}

				observe(): void {}
				disconnect(): void {}
			},
		);

		vi.stubGlobal('matchMedia', (query: string) => ({
			get matches() {
				return query.includes('max-width') ? state.stacked : false;
			},

			addEventListener: (_type: string, listener: () => void) => listeners.push(listener),
			removeEventListener: () => undefined,
		}));

		return {
			made,

			flip(to: boolean) {
				state.stacked = to;
				listeners.forEach((listener) => listener());
			},
		};
	}

	it('shows a summary line in the sticky bar once the settings have scrolled out of view', async () => {
		const { made } = stubLayout(true);
		renderPage({ config: { ...emptyConfig(), level: 'stanza', severity: 'warning' } });
		expect(screen.queryByRole('button', { name: 'Edit settings' })).toBeNull();
		made.at(-1)!.notify([{ isIntersecting: false, boundingClientRect: { bottom: -10 } }]);
		await waitFor(() => expect(screen.getByText('Stanza, warning, Stanza wins over CSharpier')).toBeTruthy());

		expect(screen.getByRole('button', { name: 'Edit settings' })).toBeTruthy();
		expect(screen.getAllByRole('link', { name: 'Survey my code' }).length).toBeGreaterThan(0);

		made.at(-1)!.notify([{ isIntersecting: true, boundingClientRect: { bottom: 40 } }]);

		await waitFor(() => expect(screen.queryByRole('button', { name: 'Edit settings' })).toBeNull());
	});

	it('watches the window while stacked and the left pane side by side, and compares with the top of that root', async () => {
		const { made } = stubLayout(false);

		renderPage();

		const pane = document.getElementById('left-pane');

		expect(pane).not.toBeNull();
		expect(made.at(-1)!.root).toBe(pane);

		// A settings box above the top of the pane, which sits below the top of the window, has scrolled past.
		made.at(-1)!.notify([{ isIntersecting: false, boundingClientRect: { bottom: 120 }, rootBounds: { top: 150 } }]);
		await waitFor(() => expect(screen.getByRole('button', { name: 'Edit settings' })).toBeTruthy());
		made.at(-1)!.notify([{ isIntersecting: false, boundingClientRect: { bottom: 180 }, rootBounds: { top: 150 } }]);
		await waitFor(() => expect(screen.queryByRole('button', { name: 'Edit settings' })).toBeNull());
	});

	it('observes again with the other root when the layout switches', async () => {
		const { made, flip } = stubLayout(false);
		renderPage();
		expect(made.at(-1)!.root).toBe(document.getElementById('left-pane'));
		flip(true);
		await waitFor(() => expect(made.at(-1)!.root).toBeNull());
		flip(false);
		await waitFor(() => expect(made.at(-1)!.root).toBe(document.getElementById('left-pane')));
	});

	it('tells the pane how tall the pinned bar is, and takes it back when the page goes', () => {
		let resized: () => void = () => undefined;

		vi.stubGlobal(
			'ResizeObserver',

			class {
				constructor(callback: () => void) {
					resized = callback;
				}

				observe(): void {}
				disconnect(): void {}
			},
		);

		renderPage();

		const pane = document.getElementById('left-pane')!;
		const bar = pane.querySelector<HTMLElement>('[role="tablist"]')!.parentElement!;

		Object.defineProperty(bar, 'offsetHeight', { configurable: true, value: 77 });
		resized();

		expect(pane.style.getPropertyValue('--sticky-height')).toBe('77px');

		cleanup();

		expect(pane.style.getPropertyValue('--sticky-height')).toBe('');
	});
});

describe('the run screen', () => {
	it('says nothing leaves the machine, links the script, and shows JS and Python as planned', async () => {
		renderPage({ view: 'run' });

		expect(await screen.findByRole('heading', { name: 'Survey your code' })).toBeTruthy();
		expect(screen.getByText(/Nothing leaves your machine/)).toBeTruthy();
		expect(screen.getByText('Needs the .NET SDK, a solution that builds, and Nickelony.Stanza.Analyzers')).toBeTruthy();

		expect(screen.getByRole('link', { name: 'on GitHub' }).getAttribute('href')).toBe(
			'https://github.com/Nickelony/Stanza/blob/main/dotnet/survey.ps1',
		);

		expect(screen.getByRole('region', { name: 'JS/TS' }).textContent).toContain('Planned');
		expect(screen.getByRole('region', { name: 'Python' }).textContent).toContain('Planned');
	});

	it('numbers the steps, marks the current one, and links back to the form', async () => {
		renderPage({ view: 'run' });
		await screen.findByRole('heading', { name: 'Survey your code' });

		const steps = screen.getByRole('navigation', { name: 'Survey steps' });

		expect(within(steps).getByRole('link', { name: '1. Run the survey' }).getAttribute('aria-current')).toBe('step');
		expect(within(steps).getByRole('link', { name: '2. Load the survey file' }).getAttribute('aria-current')).toBeNull();
		expect(within(steps).getByRole('link', { name: 'Back to the form' }).getAttribute('href')).toBe('#sel=ZA0001');
	});
});

describe('the screen that loads the file', () => {
	it('refuses a file of another format with one line that is announced', async () => {
		renderPage({ view: 'load' });

		await screen.findByRole('heading', { name: 'Load the survey file' });
		await pick(fileOf(JSON.stringify({ format: 3, product: 'csharp' })));
		await waitFor(() => expect(screen.getByRole('status').textContent).toBe('This file is survey format 3. This page reads formats 1 and 2.'));

		expect(screen.queryByText(/Read from/)).toBeNull();
	});

	it('refuses a file of another product, and a file that is no survey', async () => {
		renderPage({ view: 'load' });

		await screen.findByRole('heading', { name: 'Load the survey file' });
		await pick(fileOf(JSON.stringify({ format: 1, product: 'python' })));

		await waitFor(() =>
			expect(screen.getByRole('status').textContent).toBe('This file is a survey of Python code. This page reads surveys of C# code.'),
		);

		await pick(fileOf('# not json'));
		await waitFor(() => expect(screen.getByRole('status').textContent).toBe('This file is not JSON, so it is not a stanza-survey.json.'));
	});

	it('reads a file in the tab, shows what it holds, and offers the proposal', async () => {
		const store = renderPage({ view: 'load' });

		await screen.findByRole('heading', { name: 'Load the survey file' });
		await pick(fileOf(JSON.stringify({ product: 'csharp', ...counted, generator: 'survey.ps1', analyzersVersion: '1.0.0' })));

		const summary = await screen.findByRole('region', { name: /Read from stanza-survey.json/ });

		expect(store.get().survey?.name).toBe('stanza-survey.json');
		expect(within(summary).getByText('3,400')).toBeTruthy();
		expect(within(summary).getByText('1 pair')).toBeTruthy();
		expect(within(summary).getByRole('img', { name: /Histogram of estimated line lengths/ })).toBeTruthy();
		expect(screen.getByRole('link', { name: 'See the proposal' }).getAttribute('href')).toBe('#sel=ZA0001&survey=proposal');
	});

	it('forgets the file when the visitor chooses another', async () => {
		const store = renderPage({ view: 'load', survey: loaded });

		fireEvent.click(await screen.findByRole('button', { name: 'Choose another file' }));

		expect(store.get().survey).toBeNull();
		expect(screen.queryByText(/Read from/)).toBeNull();
	});

	it.each(['success', 'failure', 'clear', 'leave'])('ignores a pending read after a new choice or leaving the screen (%s)', async (action) => {
		const store = renderPage({ view: 'load', survey: loaded });
		const clear = await screen.findByRole('button', { name: 'Choose another file' });
		const text = JSON.stringify({ product: 'csharp', ...counted });
		const earlier = new File([], 'earlier.json');

		let finish!: () => void;

		const pending = new Promise<string>((resolve, reject) => {
			finish = () => (action === 'failure' ? reject(new Error()) : resolve(text));
		});

		vi.spyOn(earlier, 'text').mockReturnValue(pending);
		await pick(earlier);

		if (action === 'clear') {
			fireEvent.click(clear);
		} else if (action === 'leave') {
			store.set({ view: 'run' });
			await screen.findByRole('heading', { name: 'Survey your code' });
		} else {
			await pick(new File([text], 'latest.json'));
			await screen.findByText('Read from latest.json');
		}

		const current = store.get().survey;

		finish();
		await new Promise((resolve) => setTimeout(resolve, 0));

		expect(store.get().survey).toBe(current);
		expect(screen.queryAllByText('The file could not be read.')).toHaveLength(0);
	});

	it('announces a failed read of the latest file and keeps the loaded survey', async () => {
		const store = renderPage({ view: 'load', survey: loaded });
		const file = new File([], 'unreadable.json');

		await screen.findByRole('heading', { name: 'Load the survey file' });
		vi.spyOn(file, 'text').mockRejectedValue(new Error());

		await pick(file);
		await waitFor(() => expect(screen.getByRole('status').textContent).toBe('The file could not be read.'));

		expect(store.get().survey).toBe(loaded);
	});

	it('reads the file from a drop as well', async () => {
		const store = renderPage({ view: 'load' });
		const zone = (await screen.findByText(/Drop/)).closest('div')!;

		fireEvent.drop(zone, { dataTransfer: { files: [fileOf(JSON.stringify({ product: 'csharp', ...counted }))] } });

		await waitFor(() => expect(store.get().survey).not.toBeNull());
	});
});

describe('the proposal', () => {
	it('starts at the screen that loads the file when none is loaded', async () => {
		const store = renderPage({ view: 'proposal' });

		expect(await screen.findByRole('heading', { name: 'Load the survey file' })).toBeTruthy();
		await waitFor(() => expect(store.get().view).toBe('load'));
	});

	it('draws the pairs and the single rules as tables with headers', async () => {
		renderPage({ view: 'proposal', survey: loaded });

		const pairsTable = await screen.findByRole('table', { name: 'Pairs' });
		const singlesTable = screen.getByRole('table', { name: 'Single rules' });

		expect(
			within(pairsTable)
				.getAllByRole('columnheader')
				.map((header) => header.textContent),
		).toEqual(['Gap or construct', 'Share of places that follow each half', 'Places', 'Result']);

		expect(within(pairsTable).getByText('ZA0001 1.0%')).toBeTruthy();
		expect(within(pairsTable).getByText('ZA0002 on')).toBeTruthy();
		expect(within(singlesTable).getByRole('columnheader', { name: 'Share of places that already follow it' })).toBeTruthy();
		expect(within(singlesTable).getAllByText('On')).toHaveLength(3);
	});

	it('moves with the threshold and the quick picks', async () => {
		const store = renderPage({ view: 'proposal', survey: loaded });
		const slider = (await screen.findByLabelText('Threshold')) as HTMLInputElement;

		expect(slider.value).toBe('95');
		expect(screen.getByRole('button', { name: '95%' }).getAttribute('aria-pressed')).toBe('true');

		fireEvent.click(screen.getByRole('button', { name: '99%' }));

		expect(store.get().threshold).toBe(99);
		expect(screen.getByRole('button', { name: '99%' }).getAttribute('aria-pressed')).toBe('true');
		expect(within(screen.getByRole('table', { name: 'Pairs' })).getByText('ZA0002 on')).toBeTruthy();

		fireEvent.input(slider, { target: { value: '100' } });

		expect(within(screen.getByRole('table', { name: 'Pairs' })).getByText('Mixed, off')).toBeTruthy();

		fireEvent.input(slider, { target: { value: '90' } });

		expect(store.get().threshold).toBe(90);
		expect(screen.getByRole('button', { name: '90%' }).getAttribute('aria-pressed')).toBe('true');
	});

	it('shows the proposed configuration, and the text the proposal writes', async () => {
		renderPage({ view: 'proposal', survey: loaded });

		const aside = await screen.findByRole('complementary');

		expect(within(aside).getByText('Recommended plus 2 overrides')).toBeTruthy();
		expect(within(aside).getByText(/estimate.*29 columns/i)).toBeTruthy();
		expect(within(aside).getByLabelText('The proposed MSBuild properties').textContent).toContain('<StanzaLevel>recommended</StanzaLevel>');
		expect(within(aside).getByLabelText('The proposed .editorconfig').textContent).toContain('dotnet_diagnostic.ZA0001.severity = none');
		expect(within(aside).getByLabelText('The proposed .editorconfig').textContent).toContain('dotnet_diagnostic.ZA0002.severity = suggestion');
		expect(within(aside).getByLabelText('The proposed .editorconfig').textContent).toContain('stanza_max_line_length = 30');
		expect(within(aside).getByRole('link', { name: 'Check the proposal' }).getAttribute('href')).toBe('#sel=ZA0001&survey=check');
	});

	it('keeps imported extensions when opening a survey proposal in the form', async () => {
		const config = importEditorConfig(sample, '[*.xml]\nstanza_max_line_length = 120', emptyConfig()).config;
		expect(config.markupExtensions).toEqual(['xml']);
		window.confirm = vi.fn(() => true);
		const store = renderPage({ view: 'proposal', survey: loaded, config });
		fireEvent.click(await screen.findByRole('button', { name: 'Open it in the form' }));

		const text = generateEditorConfig(sample, store.get().config);

		expect(text.split('[*.xml]')[1]).toContain('stanza_max_line_length = 30');
		expect(text).not.toContain('csproj');
	});

	it('fills the form from the proposal, so each override is a changed rule', async () => {
		const store = renderPage({ view: 'proposal', survey: loaded });

		fireEvent.click(await screen.findByRole('button', { name: 'Open it in the form' }));

		expect(store.get().view).toBe('form');
		expect(store.get().config.rules).toEqual({ ZA0001: 'none', ZA0002: 'suggestion' });
		expect(store.get().config.options).toEqual({ stanza_max_line_length: '30' });
		expect(await screen.findByText('Recommended plus 3 changes')).toBeTruthy();
	});

	it('asks before it replaces changes the form already holds, and keeps them when the visitor declines', async () => {
		const confirm = vi.fn(() => false);

		vi.stubGlobal('confirm', confirm);
		window.confirm = confirm;

		const store = renderPage({ view: 'proposal', survey: loaded, config: { ...emptyConfig(), rules: { ZA0004: 'warning' } } });

		fireEvent.click(await screen.findByRole('button', { name: 'Open it in the form' }));

		expect(confirm).toHaveBeenCalledWith('Replace the 1 changed setting with the proposal?');
		expect(store.get().view).toBe('proposal');
		expect(store.get().config.rules).toEqual({ ZA0004: 'warning' });
	});
});

describe('the settings that pick a variant', () => {
	it('shows what the file counted for them and the format it is, beside the other totals', async () => {
		renderPage({ view: 'load', survey: loadedWithVariants });

		const summary = await screen.findByRole('region', { name: /Read from stanza-survey.json/ });

		expect(within(summary).getByText('Version 2')).toBeTruthy();
		expect(within(summary).getByText('1 setting')).toBeTruthy();
		expect(within(summary).getByText('10 places')).toBeTruthy();
	});

	it('shows no row for them when the file counts none', async () => {
		renderPage({ view: 'load', survey: { name: 'stanza-survey.json', data: { ...counted, format: 1 } } });

		const summary = await screen.findByRole('region', { name: /Read from stanza-survey.json/ });

		expect(within(summary).getByText('Version 1')).toBeTruthy();
		expect(within(summary).queryByRole('rowheader', { name: 'Settings' })).toBeNull();
	});

	it('draws a table with the share of each value, takes the value the code follows, and writes it', async () => {
		renderPage({ view: 'proposal', survey: loadedWithVariants });

		const table = await screen.findByRole('table', { name: 'Settings that pick a variant' });

		expect(
			within(table)
				.getAllByRole('columnheader')
				.map((header) => header.textContent),
		).toEqual(['Setting', 'Share of places that follow each value', 'Places', 'Result']);

		expect(within(table).getByRole('rowheader', { name: 'stanza_declaration_shapes' })).toBeTruthy();
		expect(within(table).getByText('0.0%')).toBeTruthy();
		expect(within(table).getByText('100.0%')).toBeTruthy();
		expect(within(table).getAllByText('split')).toHaveLength(2);

		const aside = screen.getByRole('complementary');

		expect(within(aside).getByLabelText('The proposed .editorconfig').textContent).toContain('stanza_declaration_shapes = split');
	});

	it('leaves a setting the code follows no value of at its default, and says so', async () => {
		const mixed = {
			name: 'stanza-survey.json',

			data: {
				...counted,
				variants: { stanza_declaration_shapes: { places: 10, values: { merge: { findings: 5, rules: {} }, split: { findings: 5, rules: {} } } } },
			},
		};

		renderPage({ view: 'proposal', survey: mixed });

		const table = await screen.findByRole('table', { name: 'Settings that pick a variant' });

		expect(within(table).getByText('Mixed, stays merge')).toBeTruthy();

		expect(within(screen.getByRole('complementary')).getByLabelText('The proposed .editorconfig').textContent).not.toContain(
			'stanza_declaration_shapes',
		);
	});

	it('says that a setting with no places is one the code sets or one whose values never differ, and writes no line for it', async () => {
		const empty = {
			name: 'stanza-survey.json',

			data: {
				...counted,
				variants: { stanza_declaration_shapes: { places: 0, values: { merge: { findings: 0, rules: {} }, split: { findings: 0, rules: {} } } } },
			},
		};

		renderPage({ view: 'proposal', survey: empty });

		const table = await screen.findByRole('table', { name: 'Settings that pick a variant' });

		expect(within(table).getByText('No places: the code sets it, or no value differs')).toBeTruthy();
		expect(screen.getByText(/keep your own/)).toBeTruthy();

		expect(within(screen.getByRole('complementary')).getByLabelText('The proposed .editorconfig').textContent).not.toContain(
			'stanza_declaration_shapes',
		);
	});

	it('draws no table for them when the file counts none', async () => {
		renderPage({ view: 'proposal', survey: loaded });

		await screen.findByRole('table', { name: 'Pairs' });

		expect(screen.queryByRole('table', { name: 'Settings that pick a variant' })).toBeNull();
	});
});

describe('the check', () => {
	it('names the level and the threshold, gives the commands, and downloads the proposal', async () => {
		renderPage({ view: 'check', survey: loaded, threshold: 90, config: { ...emptyConfig(), level: 'none' } });

		expect(await screen.findByRole('heading', { name: 'Check and take it' })).toBeTruthy();
		expect(screen.getByText(/Recommended plus 2 overrides, at a threshold of 90%/)).toBeTruthy();

		expect(
			screen.getByText('pwsh survey.ps1 -Check -Proposal stanza-proposal.editorconfig -Level recommended -Formatter stanza-format'),
		).toBeTruthy();

		expect(screen.getByRole('button', { name: 'Download stanza-proposal.editorconfig' })).toBeTruthy();
		expect(screen.getAllByText('stanza-format --all')).toHaveLength(2);

		expect(screen.getByLabelText('MSBuild properties of the proposal').textContent).toBe(
			'<PropertyGroup>\n\t<StanzaLevel>recommended</StanzaLevel>\n\t<StanzaFormatter>stanza-format</StanzaFormatter>\n</PropertyGroup>',
		);

		expect(screen.getByText(/replace.*StanzaLevel.*StanzaFormatter/i)).toBeTruthy();
		expect(screen.getByText(/append.*proposal/i)).toBeTruthy();
		expect(screen.getByRole('button', { name: 'Download new .editorconfig' })).toBeTruthy();
		expect(screen.getByText(/and neither is the/)).toBeTruthy();
		expect(screen.getByRole('link', { name: 'Raise the threshold' }).getAttribute('href')).toBe('#level=none&sel=ZA0001&survey=proposal');
	});
});

describe('moving between the screens', () => {
	it('focuses the heading of the screen and names it in the title of the tab', async () => {
		document.title = 'C# Stanza configurator';

		const store = renderPage({ view: 'run' });
		const heading = await screen.findByRole('heading', { name: 'Survey your code' });

		await waitFor(() => expect(document.activeElement).toBe(heading));

		expect(heading.tabIndex).toBe(-1);
		expect(document.title).toBe('Survey your code - C# Stanza configurator');

		store.set({ view: 'load' });

		const next = await screen.findByRole('heading', { name: 'Load the survey file' });

		await waitFor(() => expect(document.activeElement).toBe(next));
		expect(document.title).toBe('Load the survey file - C# Stanza configurator');
	});

	it('starts each screen as a new element, so it starts at its top', async () => {
		const store = renderPage({ view: 'run' });
		const first = await screen.findByRole('heading', { name: 'Survey your code' });
		const scroller = first.closest('main')!.parentElement!;

		store.set({ view: 'load' });
		await screen.findByRole('heading', { name: 'Load the survey file' });

		expect(document.contains(scroller)).toBe(false);
	});

	it('puts the focus on the way into the survey, and the title back, when the visitor returns to the form', async () => {
		const store = renderPage({ view: 'run' });

		await screen.findByRole('heading', { name: 'Survey your code' });
		store.set({ view: 'form' });

		await waitFor(() => expect(document.activeElement).toBe(document.getElementById('survey-link')));
		expect(document.title).not.toContain('Survey your code');
	});

	it('leaves the focus alone when the page opens on the form', () => {
		renderPage();
		expect(document.activeElement).toBe(document.body);
	});
});

describe('the single rules table', () => {
	it('names each row by its rule, as a row header', async () => {
		renderPage({ view: 'proposal', survey: loaded });

		const table = await screen.findByRole('table', { name: 'Single rules' });
		const headers = within(table).getAllByRole('rowheader');

		expect(headers.map((header) => header.textContent?.trim())).toEqual([
			'ZA0003 Title of ZA0003',
			'ZA0005 Title of ZA0005',
			'ZA0006 Title of ZA0006',
		]);

		expect(headers.every((header) => header.getAttribute('scope') === 'row')).toBe(true);
	});

	it('shows a share cut and not rounded, so a share under the threshold never reads as the threshold', async () => {
		const near = { ...loaded, data: { ...counted, rules: { ...counted.rules, ZA0003: { findings: 504, followed: 9496 } } } };

		renderPage({ view: 'proposal', survey: near });

		const table = await screen.findByRole('table', { name: 'Single rules' });

		expect(within(table).getByText('94.9%')).toBeTruthy();
		expect(within(table).getAllByText('Off')).toHaveLength(1);
	});
});

describe('the check command', () => {
	it('names the level of a proposal that is not Recommended', async () => {
		const stanza = {
			...loaded,
			data: { ...counted, rules: { ...counted.rules, ZA0001: { findings: 0 }, ZA0002: { findings: 0 }, ZA0004: { findings: 0, followed: 100 } } },
		};

		renderPage({ view: 'check', survey: stanza, config: { ...emptyConfig(), level: 'stanza', formatter: 'csharpier' } });

		await screen.findByRole('heading', { name: 'Check and take it' });

		const command = screen.getAllByText(/pwsh survey/)[0]!.textContent!;
		const properties = screen.getByLabelText('MSBuild properties of the proposal').textContent;

		expect(properties).toContain('<StanzaLevel>stanza</StanzaLevel>');
		expect(properties).toContain('<StanzaFormatter>stanza-format</StanzaFormatter>');
		expect(command).toBe(`pwsh survey.ps1 -Check -Proposal stanza-proposal.editorconfig -Level stanza -Formatter stanza-format`);
	});
});
