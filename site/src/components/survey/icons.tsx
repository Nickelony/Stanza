import { Icon } from './parts.ts';

export function Arrow() {
	return (
		<Icon width="14" height="14" viewBox="0 0 14 14" aria-hidden="true">
			<path d="M3 7h8M7.5 3.5 11 7l-3.5 3.5" />
		</Icon>
	);
}

export function Lock() {
	return (
		<svg width="18" height="18" viewBox="0 0 24 24" aria-hidden="true">
			<rect x="4" y="10" width="16" height="11" rx="2" />
			<path d="M8 10V7a4 4 0 0 1 8 0v3" />
		</svg>
	);
}

export function FileDrop() {
	return (
		<svg width="28" height="28" viewBox="0 0 24 24" aria-hidden="true">
			<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z" />
			<path d="M14 3v5h5" />
			<path d="M12 17v-6M9.5 13.5 12 11l2.5 2.5" />
		</svg>
	);
}

export function Alert() {
	return (
		<svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true">
			<circle cx="12" cy="12" r="9" />
			<path d="M12 7v6M12 16.5v.5" />
		</svg>
	);
}
