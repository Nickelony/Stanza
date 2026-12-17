namespace Nickelony.Stanza.Markup.Core.Options;

/// <summary>A markup run's options.</summary>
internal sealed record MarkupOptions(
	MarkupPolicy Policy,
	int MaxBlankLines = MarkupOptions.DefaultMaxBlankLines,
	MarkupRuleSet Rules = default,
	MarkupRuleSet DisabledRules = default,
	MarkupNameSet? Langwords = null,
	MarkupNameSet? SeparatedElements = null,
	MarkupNameSet? LowercaseWords = null,
	MarkupRuleSet ExcludedFixes = default,
	MarkupRuleSet? OnlyFixes = null
)
{
	/// <summary>
	/// Whether the fix of the rule is written: it is not excluded, and it is listed when a run lists the only fixes.
	/// </summary>
	public bool AppliesFix(string id) => !ExcludedFixes.Contains(id) && (OnlyFixes is not { } only || only.Contains(id));

	/// <summary>The cap used when <c>stanza_markup_max_blank_lines</c> is absent or unreadable.</summary>
	public const int DefaultMaxBlankLines = 1;
}
