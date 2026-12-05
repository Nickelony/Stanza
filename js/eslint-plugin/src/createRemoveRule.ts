import type { JSONSchema4 } from '@typescript-eslint/utils/json-schema';

import { createOwnedGroupFix } from './createGroupFix.ts';
import { createOwnedGapListener, createRule } from './createRule.ts';

import type { Claimant, Removal, RunHold } from './analysis/claimTypes.ts';
import type { RemoveRuleName } from './analysis/ruleNames.ts';
import { registerClaimant } from './analysis/session.ts';

interface RemoveRuleDefinition<Options extends readonly unknown[]> {
	readonly name: RemoveRuleName;
	readonly description: string;
	readonly message: string;
	readonly schema?: JSONSchema4[];
	readonly defaultOptions?: Options;

	/** Builds the reading of the rule from its options. */
	readonly createRemoval: (options: Readonly<Options>) => Removal;
	readonly hold?: RunHold;
	readonly reach?: Claimant['reach'];
}

/** Creates a rule that removes the blank lines of each group of gaps the shared analysis gives it, all of a group in one fix. */
export function createRemoveRule<Options extends readonly unknown[] = []>(definition: RemoveRuleDefinition<Options>) {
	const defaultOptions = (definition.defaultOptions ?? []) as unknown as Options;

	return createRule<Options, 'extraBlankLine' | 'silenced'>({
		name: definition.name,

		meta: {
			type: 'layout',
			docs: { description: definition.description },
			fixable: 'whitespace',

			messages: {
				extraBlankLine: definition.message,

				// A silenced report shows only where inline configuration is off, and its gap may hold a blank line that stays.
				silenced: 'An eslint-disable comment silences this rule here, so the gap stays as written.',
			},

			schema: definition.schema ?? [],
			defaultOptions,
		},

		create(context, options) {
			const session = registerClaimant(context.sourceCode, context.id, context.settings, {
				name: definition.name,
				removal: definition.createRemoval(options),
				hold: definition.hold,
				reach: definition.reach,
			});

			return createOwnedGapListener(
				context,
				session,
				definition.name,
				'extraBlankLine',
				(owned) => createOwnedGroupFix(context.sourceCode.text, owned),
				'silenced',
			);
		},
	});
}
