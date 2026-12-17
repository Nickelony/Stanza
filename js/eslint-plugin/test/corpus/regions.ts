import { readFile } from 'node:fs/promises';

// #region Types
export interface Entry {
	name: string;
	size: number;
}
// #endregion Types
export type Listing = Entry[];

export class Catalog {
	private readonly entries: Entry[] = [];
	// #region Counters
	private count = 0;
	private total = 0;
	// #endregion Counters
	private label = 'catalog';

	// The entries are added one by one.
	// #region Writing
	public add(entry: Entry): void {
		this.entries.push(entry);
		this.count += 1;
		// #region Totals
		this.total += entry.size;
		// #endregion Totals
	}
	// #endregion Writing

	public describe(): string {
		// #region Header
		const header = `${this.label}: ${this.count}`;
		// #endregion Header
		return `${header} (${this.total})`;
	}
}

export async function load(paths: string[]): Promise<Listing> {
	const listing: Listing = [];
	for (const path of paths) {
		const text = await readFile(path, 'utf8');
		listing.push({ name: path, size: text.length });
	}
	// #region Result
	return listing;
	// #endregion Result
}

export function classify(entry: Entry): string {
	switch (entry.size) {
		case 0:
			// #region Empty entry
			return 'empty';
			// #endregion Empty entry
		default:
			return 'filled';
	}
}

// #region Unmatched
export const unmatched = 1;
// #endregion Unmatched
// #endregion Stray
export const tail = 2;
const marker = `
// #region Inside a template
`;
console.log(marker);
