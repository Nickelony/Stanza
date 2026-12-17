/**
 * The shapes a project documents with JSDoc blocks, each block above its declaration with blank lines in between.
 * @packageDocumentation
 */

import { readFile } from 'node:fs/promises';

/** The default limit. */

export const LIMIT = 10;

/** The names of the modes. */

export enum Mode {
	/** Reads the file. */

	Read,

	/** Writes the file. */

	Write,
}

/** A reader of lines. */

export interface Reader {
	/** The path that it reads. */

	readonly path: string;

	/** Reads the next line. */

	next(): Promise<string | undefined>;
}

/** The options of a read. */

export type ReadOptions = {
	/** The mode of the read. */

	mode: Mode;

	/** The limit of lines. */

	limit?: number;
};

/** The defaults of a read. */

const defaults: ReadOptions = {
	/** Reads by default. */

	mode: Mode.Read,

	/** Stops at the limit. */

	limit: LIMIT,
};

/** Reads each line of a file. */

export class LineReader implements Reader {
	/** The path of the file. */

	public readonly path: string;

	/** The lines that are read. */

	private lines: string[] = [];

	/** Opens the file. */

	public constructor(path: string) {
		this.path = path;
	}

	/** Reads the next line. */

	public async next(): Promise<string | undefined> {
		if (this.lines.length === 0) {
			this.lines = (await readFile(this.path, 'utf8')).split('\n');
		}

		return this.lines.shift();
	}
}

/** Reads a file with the defaults. */

export async function readAll(path: string, options: ReadOptions = defaults): Promise<string[]> {
	/** The reader of the file. */

	const reader = new LineReader(path);

	/** The lines that the read collects. */

	const lines: string[] = [];

	for (let line = await reader.next(); line !== undefined; line = await reader.next()) {
		lines.push(line);

		if (lines.length === (options.limit ?? LIMIT)) {
			break;
		}
	}

	return lines;
}

/** Counts the lines of a file. */

export const count = async (path: string): Promise<number> => (await readAll(path)).length;

/** The default reader. */

export default new LineReader('input.txt');
