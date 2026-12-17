import { useCopy } from '../output/hooks/use-copy.ts';
import { CopyStatus } from '../output/parts.ts';
import { Button } from '../primitives.ts';

/** A Copy button for a text, with the word that says it worked beside it. */
export function CopyButton({ text, label = 'Copy' }: { text: string; label?: string }) {
	const copy = useCopy(text);

	return (
		<>
			<CopyStatus role="status">{copy.message || null}</CopyStatus>

			<Button type="button" onClick={copy.copy}>
				{label}
			</Button>
		</>
	);
}
