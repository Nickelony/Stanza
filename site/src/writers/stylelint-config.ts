import { effectiveState, isReporting, type Config } from '../state/config.ts';
import { isStylelintRule, type Catalog, type Rule } from '../state/model.ts';

import { quote } from './eslint-config.ts';

/**
 * The entry the `stylelint.config.mjs` writes for a core rule of Stylelint, or `null` while the rule is as `stylelint-config-stanza` sets it.
 * The form offers only on and off, so the one entry is the `null` that turns the rule off.
 */
function stylelintEntry<S>(rule: Rule<S>, config: Config): string | null {
	return isStylelintRule(rule) && !isReporting(effectiveState(rule, config)) ? `${quote(rule.id)}: null,` : null;
}

/** The entries the `stylelint.config.mjs` writes for a core rule of Stylelint: none while the rule is on. */
export function stylelintRuleLines<S>(rule: Rule<S>, config: Config): string[] {
	const entry = stylelintEntry(rule, config);
	return entry === null ? [] : [entry];
}

/** Writes the `stylelint.config.mjs` that extends `stylelint-config-stanza`, with an entry for each rule the form turns off. */
export function generateStylelintConfig<S>(catalog: Catalog<S>, config: Config): string {
	const rules = catalog.rules.flatMap((rule) => stylelintEntry(rule, config) ?? []);

	return [
		'export default {',
		"\textends: ['stylelint-config-stanza'],",
		...(rules.length === 0 ? [] : ['\trules: {', ...rules.map((line) => `\t\t${line}`), '\t},']),
		'};',
		'',
	].join('\n');
}
