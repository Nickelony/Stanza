namespace Nickelony.Stanza.Markup.Core;

// Measured holds the rules whose findings are measured, and which the tool writes.
// GapOwners holds the active rules the engine consults to decide which blank lines to remove.

/// <summary>The markup rules one measurement judges, apart from the options a file sets.</summary>
internal readonly record struct MarkupJudged(MarkupRuleSet Measured, MarkupRuleSet GapOwners)
{
	/// <summary>Measures one rule's findings, with no rule owning a gap.</summary>
	public static MarkupJudged ForRule(string id) => new(Measured: MarkupRuleSet.From([id]), GapOwners: MarkupRuleSet.None);

	/// <summary>Measures no rule's own findings, with these rules owning their gaps.</summary>
	public static MarkupJudged WithOwners(MarkupRuleSet owners) => new(Measured: MarkupRuleSet.None, GapOwners: owners);
}
