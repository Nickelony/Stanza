import { createAddRule } from '../createAddRule.ts';

export default createAddRule({
	name: 'separate-multi-line-declarators',
	description: 'Separate a declarator that spans more than one line from the declarator beside it in one declaration.',
	message: 'Add a blank line between this multi-line declarator and its neighbor.',
	opposite: 'keep-multi-line-declarators-together',

	createClaim: () => (container, gapIndex) =>
		container.kind === 'declarators' && (container.units[gapIndex]?.isMultiLine === true || container.units[gapIndex + 1]?.isMultiLine === true),
});
