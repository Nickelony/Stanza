import { useAppState } from '../../hooks/use-app-state.ts';
import { useLanguage } from '../../hooks/use-page.ts';

import { OutputSection } from './output-section.tsx';
import { Box } from './parts.ts';

/** The output of the language: the blocks of text its configuration writes, each with its Copy button, and a block a checkbox adds while it is ticked. */
export function Output() {
	const language = useLanguage();
	const { config } = useAppState();
	const shown = language.outputs.filter((block) => block.toggle === undefined || config[block.toggle.field]);

	return (
		<Box aria-label="Output">
			{shown.map((block, index) => (
				<OutputSection key={block.title} block={block} index={index} next={language.outputs[language.outputs.indexOf(block) + 1]} />
			))}
		</Box>
	);
}
