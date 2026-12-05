import type { OutputBlock } from '../../languages/language.ts';

export interface BlockProps {
	block: OutputBlock;
	index: number;

	/** The block under this one in the descriptor, whose checkbox, if it has one, sits in the bar of this one. */
	next?: OutputBlock | undefined;
}
