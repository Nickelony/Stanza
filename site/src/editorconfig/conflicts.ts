import { effectiveState, isEnabledByFile, isEnabledByLine, isReporting, markupEnabled, type Config, type Context } from '../state/config.ts';
import type { Catalog, Rule, RulePair } from '../state/model.ts';

export interface Conflict {
	/** `pair` is two halves of a pair that a file enables together, and `formatter` is a rule CSharpier undoes. */
	kind: 'pair' | 'formatter';

	/** The rules the warning is about, in the order of the pair table or the catalog. */
	ids: string[];

	/** For a pair, the half that reports the gap or construct. */
	owner?: string;

	/** The warning as plain text; the IDs in it can be turned into links. */
	message: string;
}

/** A shared pair can have a different owner in each section. Only the analyzer also reads a preset file. */
export function pairOwners<S>(pair: RulePair, first: Rule<S>, second: Rule<S>, config: Config): Partial<Record<Context, string>> {
	const owners: Partial<Record<Context, string>> = {};

	if (isEnabledByFile(first, config) && isEnabledByFile(second, config)) {
		// Roslyn ranks a tree line over a global one.
		const firstHasLine = isEnabledByLine(first, config, 'analyzer');
		owners.analyzer = firstHasLine === isEnabledByLine(second, config, 'analyzer') ? pair.ownerWhenBothEnabled : firstHasLine ? first.id : second.id;
	}

	if (markupEnabled(config) && isEnabledByLine(first, config, 'markup') && isEnabledByLine(second, config, 'markup')) {
		owners.markup = pair.ownerWhenBothEnabled;
	}

	return owners;
}

/** Lists the rules of the configuration that fight each other, and, with the csharpier formatter, those that fight it. */
export function findConflicts<S>(catalog: Catalog<S>, config: Config): Conflict[] {
	const conflicts: Conflict[] = [];
	const byId = new Map(catalog.rules.map((rule) => [rule.id, rule]));

	for (const pair of catalog.pairs) {
		const first = byId.get(pair.first);
		const second = byId.get(pair.second);

		if (!first || !second) {
			continue;
		}

		const { analyzer, markup } = pairOwners(pair, first, second, config);

		const warn = (owner: string, scope: string): void => {
			const other = owner === pair.first ? pair.second : pair.first;

			conflicts.push({
				kind: 'pair',
				ids: [pair.first, pair.second],
				owner,
				message: `${pair.first} and ${pair.second} judge the same gap or construct and both are enabled${scope}, so ${owner} reports it and ${other} reports nothing. Enable one of them.`,
			});
		};

		if (analyzer) {
			const shared = first.csharp?.readByMarkup && second.csharp?.readByMarkup;
			warn(analyzer, !shared ? '' : analyzer === markup ? ' in the analyzer and stanza-markup' : ' in the analyzer');
		}

		if (markup && markup !== analyzer) {
			warn(markup, ' in stanza-markup');
		}
	}

	if (config.formatter === 'csharpier') {
		for (const rule of catalog.rules) {
			if (rule.csharp?.undoneByCSharpier && isReporting(effectiveState(rule, config))) {
				conflicts.push({
					kind: 'formatter',
					ids: [rule.id],
					message: `${rule.id} is enabled, but CSharpier undoes the layout it writes, so the two undo each other. Leave the rule off.`,
				});
			}
		}
	}

	return conflicts;
}
