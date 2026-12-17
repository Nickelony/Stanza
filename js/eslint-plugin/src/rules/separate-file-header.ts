import { createAddRule } from '../createAddRule.ts';

export default createAddRule({
	name: 'separate-file-header',
	description: 'Separate the comments that open a file from the first import or statement below them.',
	message: 'Add a blank line below the file header.',
	judgesTwoUnits: true,
	createClaim: () => (container, gapIndex) => container.kind === 'program' && container.units[gapIndex]?.isHeader === true,
});
