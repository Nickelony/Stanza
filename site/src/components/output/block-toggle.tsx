import { useAppState } from '../../hooks/use-app-state.ts';
import { useStore } from '../../hooks/use-page.ts';
import type { OutputBlock } from '../../languages/language.ts';
import { setConfig } from '../../state/store.ts';
import { CheckLabel } from '../primitives.ts';

/** The checkbox that adds a block to the output, in the bar of the block above it, so it stays in view while the block is gone. */
export function BlockToggle({ toggle }: { toggle: NonNullable<OutputBlock['toggle']> }) {
	const store = useStore();
	const { config } = useAppState();
	const id = `opt-${toggle.field}`;

	return (
		<CheckLabel htmlFor={id} title={toggle.hint}>
			<input
				type="checkbox"
				id={id}
				checked={config[toggle.field]}
				onChange={(event) => setConfig(store, { [toggle.field]: event.currentTarget.checked })}
			/>

			{toggle.label}
		</CheckLabel>
	);
}
