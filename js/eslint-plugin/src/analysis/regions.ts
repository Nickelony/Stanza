import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { isToolDirective, readSuppression } from './comments.ts';

type SourceCode = Readonly<TSESLint.SourceCode>;
type Comment = TSESTree.Comment;

/** Matches VS Code's folding markers in the text after the line comment opener. */
const markerPattern = /^\s*#?(end)?region\b/;

/** A note after the name of a closing marker: a comment opener that stands apart from the name. */
const notePattern = /(?:^|\s)(?:\/\/|\/\*)/;

/** How a rule that writes a blank line reads the lines inside a region: with one below the opening marker and above the closing one, or without. */
export type RegionPadding = 'padded' | 'tight';

/** A `// #region` or `// #endregion` comment that stands alone on its line, as the folding of an editor reads it. */
export interface RegionMarker {
	readonly comment: Comment;
	readonly kind: 'start' | 'end';

	/** The text after the keyword with the space around it trimmed, which is the name of the region. */
	readonly label: string;

	/** The index just after the keyword, where the text of the name starts. */
	readonly keywordEnd: number;
}

/** A pair of markers: an opening marker and the closing marker that the nearest open region takes. */
export interface Region {
	readonly start: RegionMarker;
	readonly end: RegionMarker;

	/** True when nothing but other markers stands between the two, so the whole region holds no code and no comment. */
	readonly isEmpty: boolean;
}

/** The markers of a file, read once so the rules that judge regions agree on which ones pair. */
export interface Regions {
	readonly markers: readonly RegionMarker[];
	readonly regions: readonly Region[];

	/** The index of the start of each marker comment, which tells a marker from any other comment. */
	readonly markerStarts: ReadonlySet<number>;

	/** The markers of each region, which a rule judges; an opening marker with no closing one and a closing marker with no opening one are left out. */
	readonly paired: ReadonlySet<Comment>;

	/** Each closing comment points to its opener so a gap need only inspect its own comments. */
	readonly openers: ReadonlyMap<Comment, Comment>;

	/** The markers of the regions that hold nothing, which `remove-empty-regions` takes away. */
	readonly emptyMarkers: ReadonlySet<Comment>;
}

/** A blank line one rule writes, above the line it names. */
export interface BlankLineEdit {
	readonly marker: RegionMarker;
	readonly side: 'above' | 'below';

	/** The 1-based line the blank line goes above. */
	readonly line: number;
	readonly index: number;
	readonly eol: string;

	/** True when an empty region that `remove-empty-regions` takes away stands between the marker and the line, so that rule writes the blank line as it removes the region. */
	readonly absorbed: boolean;

	/** True when the line would go between a suppression comment and a paired region marker: the rule leaves that gap as written, but still owns it. */
	readonly kept?: boolean;
}

const regionsOf = new WeakMap<object, Regions>();

/** Tells whether only whitespace stands before a comment on its first line. */
function startsItsLine(sourceCode: SourceCode, comment: Comment): boolean {
	return (sourceCode.lines[comment.loc.start.line - 1] ?? '').slice(0, comment.loc.start.column).trim() === '';
}

/** Reads a comment as a marker, or undefined when it is not a `//` comment that starts its line and names a region. */
function readMarker(sourceCode: SourceCode, comment: Comment): RegionMarker | undefined {
	if (comment.type !== 'Line' || !sourceCode.text.startsWith('//', comment.range[0]) || !startsItsLine(sourceCode, comment)) {
		return undefined;
	}

	const match = markerPattern.exec(comment.value);

	if (match === null) {
		return undefined;
	}

	return {
		comment,
		kind: match[1] === undefined ? 'start' : 'end',
		label: comment.value.slice(match[0].length).trim(),
		keywordEnd: comment.range[0] + 2 + match[0].length,
	};
}

/** Reads the markers of a file and pairs each closing marker with the innermost region still open, as an editor folds them. */
export function readRegions(sourceCode: SourceCode): Regions {
	const known = regionsOf.get(sourceCode);

	if (known !== undefined) {
		return known;
	}

	const markers = sourceCode
		.getAllComments()
		.flatMap((comment) => readMarker(sourceCode, comment) ?? [])
		.toSorted((first, second) => first.comment.range[0] - second.comment.range[0]);

	// Two markers are neighbors when no token and no other comment stands between them.
	const neighbors = markers.map((marker, index) => {
		const next = markers[index + 1];
		return next !== undefined && sourceCode.getTokenAfter(marker.comment, { includeComments: true })?.range[0] === next.comment.range[0];
	});

	const open: number[] = [];
	const regions: Region[] = [];

	for (const [index, marker] of markers.entries()) {
		if (marker.kind === 'start') {
			open.push(index);
			continue;
		}

		const startIndex = open.pop();

		if (startIndex !== undefined) {
			regions.push({
				start: markers[startIndex] as RegionMarker,
				end: marker,
				isEmpty: neighbors.slice(startIndex, index).every(Boolean),
			});
		}
	}

	regions.sort((first, second) => first.start.comment.range[0] - second.start.comment.range[0]);

	const regionsRead: Regions = {
		markers,
		regions,
		markerStarts: new Set(markers.map((marker) => marker.comment.range[0])),
		openers: new Map(regions.map(({ start, end }) => [end.comment, start.comment])),
		paired: new Set(regions.flatMap((region) => [region.start.comment, region.end.comment])),
		emptyMarkers: new Set(regions.filter((region) => region.isEmpty).flatMap((region) => [region.start.comment, region.end.comment])),
	};

	regionsOf.set(sourceCode, regionsRead);

	return regionsRead;
}

const suppressionsOf = new WeakMap<object, Regions>();

/** The nodes whose statements or members a suppression block stands between; a comment inside any other node, such as an argument list, opens no block. */
const blockHolders = new Set<string>(['Program', 'BlockStatement', 'StaticBlock', 'ClassBody', 'TSModuleBlock', 'TSInterfaceBody', 'SwitchCase']);

/** Tells whether only whitespace stands after a comment on its last line. */
function endsItsLine(sourceCode: SourceCode, comment: Comment): boolean {
	return (sourceCode.lines[comment.loc.end.line - 1] ?? '').slice(comment.loc.end.column).trim() === '';
}

/** Reads the node that holds a comment between its statements or members, or undefined when the comment stands inside any other node. */
function readHolder(sourceCode: SourceCode, comment: Comment): TSESTree.Node | undefined {
	const node = sourceCode.getNodeByRangeIndex(comment.range[0]) ?? sourceCode.ast;
	return blockHolders.has(node.type) ? node : undefined;
}

/**
 * Reads the suppression blocks of a file: an `eslint-disable` block comment and the `eslint-enable` that closes it.
 * An `eslint-enable` closes the latest open `eslint-disable` of the same rules, whatever the order they are listed in, and one that names no rule closes one that names none.
 * Both comments stand alone on their lines, between the statements or members of one node.
 * The label of a marker is its rules, joined by commas, and the result has the shape of the regions so the region readers take it.
 */
export function readSuppressions(sourceCode: SourceCode): Regions {
	const known = suppressionsOf.get(sourceCode);

	if (known !== undefined) {
		return known;
	}

	const markers: RegionMarker[] = [];
	const holders = new Map<Comment, TSESTree.Node | undefined>();

	for (const comment of sourceCode.getAllComments()) {
		const suppression = readSuppression(comment);

		if (suppression !== undefined && startsItsLine(sourceCode, comment) && endsItsLine(sourceCode, comment)) {
			markers.push({ comment, kind: suppression.kind, label: suppression.rules.join(','), keywordEnd: 0 });
			holders.set(comment, readHolder(sourceCode, comment));
		}
	}

	markers.sort((first, second) => first.comment.range[0] - second.comment.range[0]);

	const open: RegionMarker[] = [];
	const blocks: Region[] = [];

	for (const marker of markers) {
		if (marker.kind === 'start') {
			open.push(marker);
			continue;
		}

		const holder = holders.get(marker.comment);
		const index = open.findLastIndex((start) => start.label === marker.label && holder !== undefined && holders.get(start.comment) === holder);
		const start = open[index];

		if (start !== undefined) {
			open.splice(index, 1);
			blocks.push({ start, end: marker, isEmpty: false });
		}
	}

	blocks.sort((first, second) => first.start.comment.range[0] - second.start.comment.range[0]);

	const read: Regions = {
		markers,
		regions: blocks,
		markerStarts: new Set(markers.map((marker) => marker.comment.range[0])),
		openers: new Map(blocks.map(({ start, end }) => [end.comment, start.comment])),
		paired: new Set(blocks.flatMap((block) => [block.start.comment, block.end.comment])),
		emptyMarkers: new Set(),
	};

	suppressionsOf.set(sourceCode, read);

	return read;
}

/** Reads the line ending of the file at the start of a line, so a fix keeps a CRLF file CRLF. */
function readLineEnding(text: string, lineStart: number): string {
	return text.slice(lineStart - 2, lineStart) === '\r\n' ? '\r\n' : '\n';
}

/** Tells whether a token opens the container that holds a marker below it: a brace, a parenthesis or a bracket, or the `${` of a template. */
function opensContainer(sourceCode: SourceCode, token: TSESTree.Token): boolean {
	if (token.type === 'Punctuator') {
		return (
			token.value === '{' ||
			token.value === '(' ||
			token.value === '[' ||
			(token.value === ':' && isHeaderColon(sourceCode, token)) ||
			(token.value === ')' && endsBracelessHeader(sourceCode, token))
		);
	}

	if (token.type === 'Keyword') {
		return token.value === 'else' || token.value === 'do';
	}

	return token.type === 'Template' && token.value.endsWith('${');
}

/** Tells whether a token closes the container that holds a marker above it. */
function closesContainer(token: TSESTree.Token): boolean {
	if (token.type === 'Punctuator') {
		return token.value === '}' || token.value === ')' || token.value === ']';
	}

	return token.type === 'Template' && token.value.startsWith('}');
}

/** Tells whether a colon ends the label of a `case`, of `default` or of a statement, which opens the section or the statement that holds a marker below it. */
function isHeaderColon(sourceCode: SourceCode, colon: TSESTree.Token): boolean {
	const type = sourceCode.getNodeByRangeIndex(colon.range[0])?.type;
	return type === 'SwitchCase' || type === 'LabeledStatement';
}

/** Tells whether a parenthesis closes the head of an `if`, a loop or a `with`, which the statement below it follows as a block follows its header. */
function endsBracelessHeader(sourceCode: SourceCode, paren: TSESTree.Token): boolean {
	const node = sourceCode.getNodeByRangeIndex(paren.range[0]);

	if (node === null || node === undefined) {
		return false;
	}

	let body: TSESTree.Node;

	switch (node.type) {
		case 'IfStatement': {
			body = node.consequent;
			break;
		}

		case 'ForStatement':
		case 'ForInStatement':
		case 'ForOfStatement':
		case 'WhileStatement':
		case 'WithStatement': {
			body = node.body;
			break;
		}

		default: {
			return false;
		}
	}

	return sourceCode.getTokenAfter(paren)?.range[0] === body.range[0];
}

/** Tells whether a comment is a marker of any kind, a directive of its own, so no blank line goes between two markers. */
function isMarker(markerStarts: ReadonlySet<number>, item: TSESTree.Token): boolean {
	return markerStarts.has(item.range[0]);
}

/**
 * Reads where each marker needs a blank line: above the comments directly above an opening marker or a padded closing one,
 * and below a padded opening marker or a closing one.
 * Nothing goes beside another marker, beside the opening token of the container that holds the marker above it or the closing one below it,
 * at the start or the end of a file, or between a comment and the marker below it that a blank line already separates.
 * A marker of an empty region that `removes` accepts is left out, because `remove-empty-regions` takes that region away.
 * `regions` may be the suppression blocks, which then read `emptyRegions` for the regions that go and `neighbors` for the start of every marker of both kinds.
 */
export function readBlankLineEdits(
	sourceCode: SourceCode,
	regions: Regions,
	padding: RegionPadding,
	removes: ((run: EmptyRun) => boolean) | undefined,
	{ neighbors: markerStarts = regions.markerStarts, emptyRegions = regions }: { neighbors?: ReadonlySet<number>; emptyRegions?: Regions } = {},
): BlankLineEdit[] {
	const edits = new Map<number, BlankLineEdit>();
	const isPadded = padding === 'padded';

	const add: AddEdit = (marker, side, line, absorbed) => {
		const index = sourceCode.getIndexFromLoc({ line, column: 0 });
		const known = edits.get(index);

		if (known === undefined) {
			edits.set(index, { marker, side, line, index, eol: readLineEnding(sourceCode.text, index), absorbed });
		} else if (absorbed && !known.absorbed) {
			edits.set(index, { ...known, absorbed });
		}
	};

	// The lines of the empty regions are read as gone, so a marker takes the line beyond them as its neighbor.
	const gone = new Set<number>();

	if (removes !== undefined) {
		for (const run of readEmptyRuns(sourceCode, emptyRegions).filter(removes)) {
			for (let line = run.firstLine; line <= run.lastLine; line += 1) {
				gone.add(line);
			}
		}
	}

	const neighbors: Neighbors = { sourceCode, regions: emptyRegions, gone, markerStarts };

	for (const region of regions.regions) {
		for (const marker of [region.start, region.end]) {
			if (gone.has(marker.comment.loc.start.line)) {
				continue;
			}

			if (isPadded || marker.kind === 'start') {
				readAbove(neighbors, marker, add);
			}

			if (isPadded || marker.kind === 'end') {
				readBelow(neighbors, marker, add);
			}
		}
	}

	return [...edits.values()].toSorted((first, second) => first.index - second.index);
}

type AddEdit = (marker: RegionMarker, side: 'above' | 'below', line: number, absorbed: boolean) => void;

/** What a marker reads its neighbors from: the file, its markers and the lines of the empty regions that are about to go. */
interface Neighbors {
	readonly sourceCode: SourceCode;
	readonly regions: Regions;
	readonly gone: ReadonlySet<number>;

	/** The start of every comment no blank line goes beside: the markers of the regions, and of the suppression blocks while their rules are on. */
	readonly markerStarts: ReadonlySet<number>;
}

/** Tells whether a blank line stands between two lines outside the empty regions, which stays when those regions go. */
function hasBlankBetween({ sourceCode, gone }: Neighbors, upper: number, lower: number): boolean {
	for (let line = upper + 1; line < lower; line += 1) {
		if (!gone.has(line) && (sourceCode.lines[line - 1] ?? '').trim() === '') {
			return true;
		}
	}

	return false;
}

/** Reads the token before or after a token, looking past the markers of the empty regions, and tells whether it looked past any. */
function readNeighbor(
	{ sourceCode, regions, gone }: Neighbors,
	token: TSESTree.Token,
	direction: 'before' | 'after',
): { token: TSESTree.Token | null; skipped: boolean } {
	const step = (from: TSESTree.Token): TSESTree.Token | null =>
		direction === 'before' ? sourceCode.getTokenBefore(from, { includeComments: true }) : sourceCode.getTokenAfter(from, { includeComments: true });

	let skipped = false;
	let neighbor = step(token);

	while (neighbor !== null && gone.has(neighbor.loc.start.line) && regions.markerStarts.has(neighbor.range[0])) {
		skipped = true;
		neighbor = step(neighbor);
	}

	return { token: neighbor, skipped };
}

/**
 * Reads the blank line above the comments that stand directly above a marker and move with it.
 * The removal of an empty region writes the line only where the region stands directly above it; a region among the comments leaves it to the marker's rule.
 */
function readAbove(neighbors: Neighbors, marker: RegionMarker, add: AddEdit): void {
	const { sourceCode, markerStarts } = neighbors;

	let top: Comment = marker.comment;
	let { token: before, skipped } = readNeighbor(neighbors, top, 'before');

	while (
		before !== null &&
		(before.type === 'Line' || before.type === 'Block') &&
		!isMarker(markerStarts, before) &&
		startsItsLine(sourceCode, before) &&
		!hasBlankBetween(neighbors, before.loc.end.line, top.loc.start.line)
	) {
		top = before;

		const next = readNeighbor(neighbors, top, 'before');

		before = next.token;
		skipped = next.skipped;
	}

	if (before === null || isMarker(markerStarts, before) || opensContainer(sourceCode, before)) {
		return;
	}

	if (!hasBlankBetween(neighbors, before.loc.end.line, top.loc.start.line)) {
		add(marker, 'above', top.loc.start.line, skipped);
	}
}

/** Reads the blank line below a marker, above the comment or the token that follows it. */
function readBelow(neighbors: Neighbors, marker: RegionMarker, add: AddEdit): void {
	const { token: after, skipped } = readNeighbor(neighbors, marker.comment, 'after');

	if (after === null || isMarker(neighbors.markerStarts, after) || closesContainer(after)) {
		return;
	}

	if (!hasBlankBetween(neighbors, marker.comment.loc.end.line, after.loc.start.line)) {
		add(marker, 'below', after.loc.start.line, skipped);
	}
}

/** Cuts the label of a marker at its first tool directive, which a closing marker does not repeat. */
function cutDirective(label: string): string {
	for (const note of label.matchAll(new RegExp(notePattern, 'g'))) {
		if (isToolDirective(label.slice(note.index + note[0].length).replace(/^\s*/, ''))) {
			return label.slice(0, note.index).trim();
		}
	}

	return label;
}

/** Builds the text of the closing marker that names its region, or undefined when the marker stays as written. */
export function readClosingName(region: Region): string | undefined {
	const label = cutDirective(region.start.label);
	const closing = region.end.label;

	// The text after the keyword is the name, so a closing marker keeps only a separate note: whitespace, then `//` or `/*`.
	if (label === '' || closing === label || notePattern.test(closing)) {
		return undefined;
	}

	return label;
}

/** A run of empty regions, from the line of its first marker to the line of its last. */
export interface EmptyRun {
	readonly firstLine: number;
	readonly lastLine: number;
	readonly first: Comment;
	readonly last: Comment;
}

/** Groups the empty regions that only blank lines separate into runs, so one fix takes each run away with the blank lines around it. */
export function readEmptyRuns(sourceCode: SourceCode, regions: Regions): EmptyRun[] {
	const runs: { firstLine: number; lastLine: number; first: Comment; last: Comment }[] = [];

	for (const region of regions.regions) {
		if (!region.isEmpty) {
			continue;
		}

		const firstLine = region.start.comment.loc.start.line;
		const lastLine = region.end.comment.loc.end.line;
		const previous = runs.at(-1);

		// A region that starts inside the run before it is covered by it already.
		if (previous !== undefined && firstLine <= previous.lastLine) {
			continue;
		}

		if (previous !== undefined && sourceCode.lines.slice(previous.lastLine, firstLine - 1).every((line) => line.trim() === '')) {
			previous.lastLine = lastLine;
			previous.last = region.end.comment;

			continue;
		}

		runs.push({ firstLine, lastLine, first: region.start.comment, last: region.end.comment });
	}

	return runs;
}

/** Reads the text range a run of empty regions leaves and the text it writes in its place, as the C# rule does. */
export function readRemoval(
	sourceCode: SourceCode,
	run: EmptyRun,
	padded: ReadonlySet<number> = new Set(),
	wantsBlankAt: (index: number) => boolean = () => false,
	tightEdges: BlockEdges = { openers: new Set(), closers: new Set() },
): { range: [number, number]; text: string } {
	const { lines, text } = sourceCode;

	const isBlank = (line: number): boolean => (lines[line] ?? '').trim() === '';
	const count = lines.length;

	// The lines below are 0-based, as the array of lines is.
	const first = run.firstLine - 1;
	const last = run.lastLine - 1;

	let above = first;

	while (above > 0 && isBlank(above - 1)) {
		above -= 1;
	}

	let below = last + 1;

	while (below < count && isBlank(below)) {
		below += 1;
	}

	const hasLineAbove = above > 0;
	const hasLineBelow = below < count;
	const start = hasLineAbove ? sourceCode.getIndexFromLoc({ line: above + 1, column: 0 }) : 0;
	const end = hasLineBelow ? sourceCode.getIndexFromLoc({ line: below + 1, column: 0 }) : text.length;

	const before = sourceCode.getTokenBefore(run.first, { includeComments: true });
	const after = sourceCode.getTokenAfter(run.last, { includeComments: true });
	const opensAbove = before !== null && opensContainer(sourceCode, before);
	const closesBelow = after !== null && closesContainer(after);

	// One blank line stays only where a line remains on both sides, a blank line stood beside the run and no block opens above it or closes below it.
	// The inside of a tight suppression block keeps no blank line either, as `remove-suppression-block-padding` would remove it.
	const hugsBlock = (before !== null && tightEdges.openers.has(before)) || (after !== null && tightEdges.closers.has(after));
	const keepsBlank = hasLineAbove && hasLineBelow && !opensAbove && !closesBelow && !hugsBlock && first - above + (below - last - 1) > 0;

	// A marker that the region rule pads against the line below the run gets its blank line from this removal, which writes it as the run goes.
	const padsJoin = hasLineAbove && hasLineBelow && padded.has(end);

	// A rule that asks for a blank line above the comment the run leaves below it gets that line from this removal, which touches the line it would write.
	const wantsJoin = hasLineAbove && hasLineBelow && !closesBelow && wantsBlankAt(end);

	return {
		range: [start, end],
		text: keepsBlank || padsJoin || wantsJoin ? readLineEnding(text, sourceCode.getIndexFromLoc({ line: first + 1, column: 0 })) : '',
	};
}

/** The blank lines directly inside a suppression block that `remove-suppression-block-padding` takes away, and the comment it reports them at. */
export interface PaddingRemoval {
	readonly marker: RegionMarker;
	readonly range: [number, number];
}

/**
 * Reads the blank lines directly inside each suppression block, below its opening comment and above its closing one, where code stands on the far side.
 * A comment there, another directive included, keeps the blank lines, and so does an empty block.
 */
export function readPaddingRemovals(sourceCode: SourceCode, blocks: Regions): PaddingRemoval[] {
	const removals: PaddingRemoval[] = [];
	const isComment = (token: TSESTree.Token | null): boolean => token === null || token.type === 'Block' || token.type === 'Line';
	const lineStart = (line: number): number => sourceCode.getIndexFromLoc({ line, column: 0 });

	for (const { start, end } of blocks.regions) {
		const after = sourceCode.getTokenAfter(start.comment, { includeComments: true });

		if (!isComment(after) && after!.loc.start.line - start.comment.loc.end.line > 1) {
			removals.push({ marker: start, range: [lineStart(start.comment.loc.end.line + 1), lineStart(after!.loc.start.line)] });
		}

		const before = sourceCode.getTokenBefore(end.comment, { includeComments: true });

		if (!isComment(before) && end.comment.loc.start.line - before!.loc.end.line > 1) {
			removals.push({ marker: end, range: [lineStart(before!.loc.end.line + 1), lineStart(end.comment.loc.start.line)] });
		}
	}

	return removals;
}

/** Reads the lines from `first` to `last`, both included. */
function readLines(first: number, last: number): number[] {
	return Array.from({ length: last - first + 1 }, (_, offset) => first + offset);
}

/** Reads the start of each comment of a paired suppression block; a suppression comment that pairs with none is an ordinary comment. */
function readPairedSuppressionStarts(sourceCode: SourceCode): ReadonlySet<number> {
	return new Set([...readSuppressions(sourceCode).paired].map((comment) => comment.range[0]));
}

/**
 * Reads the start of every comment no blank line goes beside a region marker: the paired markers and the paired suppression comments,
 * which ESLint reads as directives whether or not a suppression rule is on, as `ZA0401` writes no blank line beside a `#pragma`.
 * A marker that pairs with none is an ordinary comment, which moves with the marker beside it.
 */
export function readRegionNeighbors(sourceCode: SourceCode): ReadonlySet<number> {
	return new Set([...[...readRegions(sourceCode).paired].map((comment) => comment.range[0]), ...readPairedSuppressionStarts(sourceCode)]);
}

/**
 * Reads the blank lines `separate-suppression-blocks` writes beside the blocks, with the padding it reads.
 * `withRegions` tells that the region rule is on, whose paired markers no blank line goes beside.
 * While it is off, a region marker moves with a suppression comment as any comment does,
 * but a line between the two is kept: the gap stays as written, as `ZA0403` writes no blank line beside a `#region`.
 */
export function readSuppressionEdits(
	sourceCode: SourceCode,
	padding: RegionPadding,
	removes: ((run: EmptyRun) => boolean) | undefined,
	withRegions: boolean,
): BlankLineEdit[] {
	const regions = readRegions(sourceCode);
	const suppressions = readSuppressions(sourceCode);
	const paired = readPairedSuppressionStarts(sourceCode);

	// A region marker that pairs with none is an ordinary comment, as the region rule reads it.
	const neighbors = withRegions ? new Set([...paired, ...[...regions.paired].map((comment) => comment.range[0])]) : paired;
	const edits = readBlankLineEdits(sourceCode, suppressions, padding, removes, { neighbors, emptyRegions: regions });

	if (withRegions) {
		return edits;
	}

	// A region marker above an opening comment moves with it, so a line meets a marker below a comment or above a closing comment,
	// which treats the markers inside both ends of a block alike. The markers of an empty region that goes are read as gone.
	const gone = new Set(
		(removes === undefined ? [] : readEmptyRuns(sourceCode, regions).filter(removes)).flatMap((run) => readLines(run.firstLine, run.lastLine)),
	);

	const stays = [...regions.paired].filter((comment) => !gone.has(comment.loc.start.line));
	const firstLines = new Set(stays.map((comment) => comment.loc.start.line));
	const lastLines = new Set(stays.map((comment) => comment.loc.end.line));
	const step = (line: number, by: number): number => (gone.has(line) ? step(line + by, by) : line);

	const meetsMarker = (edit: BlankLineEdit): boolean =>
		edit.side === 'below'
			? edit.line === step(edit.marker.comment.loc.end.line + 1, 1) && firstLines.has(edit.line)
			: edit.marker.kind === 'end' && lastLines.has(step(edit.marker.comment.loc.start.line - 1, -1));

	return edits.map((edit) => (meetsMarker(edit) ? { ...edit, kept: true } : edit));
}

/** The opening comments of the suppression blocks, which a run below meets, and their closing comments, which a run above meets. */
export interface BlockEdges {
	readonly openers: ReadonlySet<TSESTree.Token>;
	readonly closers: ReadonlySet<TSESTree.Token>;
}

/** Reads the edges of the suppression blocks: a run directly below an opening comment, or directly above a closing one, lies inside its block. */
export function readBlockEdges(sourceCode: SourceCode): BlockEdges {
	const blocks = readSuppressions(sourceCode).regions;
	return { openers: new Set(blocks.map((block) => block.start.comment)), closers: new Set(blocks.map((block) => block.end.comment)) };
}
