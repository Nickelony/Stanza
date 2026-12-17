import { expect, it } from 'vitest';

import { groupedRows } from '../../../build/readers/guides.ts';
import { jsSourcePaths, pythonSourcePaths, readOne } from '../../../build/readers/source.ts';
import { readStanza } from '../../../build/readers/stanza.ts';
import { realCombined, repositoryRoot } from '../../fixtures.ts';

it('keeps each mirrored rule in the family of its primary C# or markup counterpart', () => {
	const families = new Map(realCombined.rules.map((rule) => [rule.id, rule.group]));
	const { ruleMap } = readStanza(repositoryRoot, 'rust');

	const readme = 'Rule | Level | What it does | C# rule';

	const inputs = [
		[readOne(repositoryRoot, jsSourcePaths.readme), 'Rules', readme, 3],
		[readOne(repositoryRoot, pythonSourcePaths.readme), 'Rules', readme, 3],
		[ruleMap, 'Mirrored', 'Rule | Level | C# | Python | JS | Rust | Lua', 2],
	] as const;

	for (const [{ file, text }, section, columns, column] of inputs) {
		for (const { group, row } of groupedRows(file, text, section, columns)) {
			const id = /^`(ZA\d{4})`/.exec(row[column]!)?.[1];

			if (id === undefined) {
				expect(row[column]?.toLowerCase()).toBe('none');
			} else {
				expect(families.get(id), `${file}: ${row[0]} mirrors ${id}`).toBe(group);
			}
		}
	}
});
