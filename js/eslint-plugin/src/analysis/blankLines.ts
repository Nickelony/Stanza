/**
 * Reads the range a fix removes to leave no blank line between two offsets: every line break but the first, with the whitespace between them,
 * or undefined when no blank line stands there.
 */
export function readBlankLinesBetween(text: string, start: number, end: number): [number, number] | undefined {
	const gap = text.slice(start, end);
	const first = /\r?\n/.exec(gap);
	const last = gap.lastIndexOf('\n');

	if (first === null || last < first.index + first[0].length) {
		return undefined;
	}

	return [start + first.index + first[0].length, start + last + 1];
}
