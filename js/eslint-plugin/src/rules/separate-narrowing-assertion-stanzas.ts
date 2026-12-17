import { readAssertionEdges } from '../analysis/checked.ts';
import { createAddRule } from '../createAddRule.ts';

export default createAddRule({
	name: 'separate-narrowing-assertion-stanzas',
	description: 'Separate a chain of narrowing assertions and the bindings it checks from the statement above.',
	message: 'Add a blank line above this narrowing assertion stanza.',
	readsOthers: true,
	judgesTwoUnits: true,
	plan: readAssertionEdges,
});
