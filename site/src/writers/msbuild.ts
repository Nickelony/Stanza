import { defaultFormatter, defaultLevel, defaultPackageSeverity, type Formatter, type Level, type PackageSeverity } from '../state/levels.ts';

/** What the MSBuild properties block shows while every property is at its default, so a project sets none. */
export const noPropertiesNeeded = '<!-- No property is needed: the package applies the Recommended level at suggestion with stanza-format. -->';

/** A property the project sets, by its name in the `PropertyGroup`. */
export interface StanzaProperty {
	name: 'StanzaLevel' | 'StanzaSeverity' | 'StanzaFormatter';
	value: string;
}

/**
 * The properties that differ from the default, in the order the `PropertyGroup` writes them.
 * The none level enables no rule, so it has no severity to write.
 */
export function changedProperties(picks: { level: Level; formatter: Formatter; severity: PackageSeverity }): StanzaProperty[] {
	const all: Array<StanzaProperty | null> = [
		picks.level === defaultLevel ? null : { name: 'StanzaLevel', value: picks.level },
		picks.severity === defaultPackageSeverity || picks.level === 'none' ? null : { name: 'StanzaSeverity', value: picks.severity },
		picks.formatter === defaultFormatter ? null : { name: 'StanzaFormatter', value: picks.formatter },
	];

	return all.filter((property): property is StanzaProperty => property !== null);
}

/** The properties that differ from the default, as the `PropertyGroup` a project file or `Directory.Build.props` holds; empty when none does. */
export function generatePropertyGroup(picks: { level: Level; formatter: Formatter; severity: PackageSeverity }): string {
	return propertyGroup(changedProperties(picks));
}

/** The survey check sets the level and formatter even at their defaults and keeps the project's severity. */
export function surveyPropertyGroup(picks: { level: Level; formatter: Formatter }): string {
	return propertyGroup([
		{ name: 'StanzaLevel', value: picks.level },
		{ name: 'StanzaFormatter', value: picks.formatter },
	]);
}

function propertyGroup(properties: StanzaProperty[]): string {
	const lines = properties.map((property) => `\t<${property.name}>${property.value}</${property.name}>`);
	return lines.length === 0 ? '' : ['<PropertyGroup>', ...lines, '</PropertyGroup>'].join('\n');
}
