namespace Nickelony.Stanza.Markup.Core.DocComments;

/// <summary>The clean-ups a run applies to a documentation body.</summary>
/// <remarks>
/// The constructor takes one parameter for each clean-up, since the one job is to hold them together.
/// </remarks>
internal readonly record struct DocCleanupOptions(
	MarkupNameSet? Capital,
	bool Period,
	MarkupNameSet? Keywords,
	bool EmptyElement,
	bool SlashShape,
	bool SpacedSlash,
	bool ElementOrder,
	bool ListOrder,
	bool Padding
)
{
	public static DocCleanupOptions None => default;

	public bool IsNone => !RewritesContent && !RewritesLayout;

	private bool RewritesContent => Capital is not null || Period || Keywords is not null || EmptyElement;
	private bool RewritesLayout => SlashShape || ElementOrder || ListOrder || Padding;

	/// <summary>Reads the clean-ups the rules enable; no list of keywords marks <c>null</c> alone.</summary>
	/// <remarks>
	/// <see cref="Capital"/> holds the keywords and the lowercase words, as each keeps its case at a text's start.
	/// </remarks>
	public static DocCleanupOptions From(MarkupRuleSet rules, MarkupNameSet? keywords = null, MarkupNameSet? lowercaseWords = null)
	{
		// A clean-up is off unless the file enables a rule it serves.
		return new(
			Capital: rules.Contains(MarkupDiagnostics.CapitalizeDocumentationTextId)
				? DocTextRules.MergeKeptWords(keywords, lowercaseWords) ?? DocTextRules.DefaultKeywords
				: null,

			Period: rules.Contains(MarkupDiagnostics.EndDocumentationTextWithPeriodId),
			Keywords: rules.Contains(MarkupDiagnostics.MarkLanguageKeywordsId) ? keywords ?? DocTextRules.DefaultKeywords : null,
			EmptyElement: rules.Contains(MarkupDiagnostics.WriteEmptyElementAsSelfClosingTagId),

			SlashShape: rules.Contains(MarkupDiagnostics.SeparateSlashOfSelfClosingTagId)
				|| rules.Contains(MarkupDiagnostics.KeepSlashOfSelfClosingTagTightId),

			SpacedSlash: rules.Contains(MarkupDiagnostics.SeparateSlashOfSelfClosingTagId)
				&& !rules.Contains(MarkupDiagnostics.KeepSlashOfSelfClosingTagTightId),

			ElementOrder: rules.Contains(MarkupDiagnostics.OrderElementsOfDocumentationCommentId),
			ListOrder: rules.Contains(MarkupDiagnostics.OrderElementsOfDocumentationListId),
			Padding: rules.Contains(MarkupDiagnostics.RemoveDocumentationPaddingId)
		);
	}

	/// <summary>Turns off the clean-ups of the excluded rules, so the reprint leaves what they would change.</summary>
	/// <remarks>
	/// A slash shape is off when the rule that owns it is excluded; the other half of the pair never takes over.
	/// </remarks>
	public DocCleanupOptions Without(MarkupRuleSet excluded)
	{
		string slashOwner = SpacedSlash ? MarkupDiagnostics.SeparateSlashOfSelfClosingTagId : MarkupDiagnostics.KeepSlashOfSelfClosingTagTightId;

		return new(
			Capital: excluded.Contains(MarkupDiagnostics.CapitalizeDocumentationTextId) ? null : Capital,
			Period: Period && !excluded.Contains(MarkupDiagnostics.EndDocumentationTextWithPeriodId),
			Keywords: excluded.Contains(MarkupDiagnostics.MarkLanguageKeywordsId) ? null : Keywords,
			EmptyElement: EmptyElement && !excluded.Contains(MarkupDiagnostics.WriteEmptyElementAsSelfClosingTagId),
			SlashShape: SlashShape && !excluded.Contains(slashOwner),
			SpacedSlash,
			ElementOrder: ElementOrder && !excluded.Contains(MarkupDiagnostics.OrderElementsOfDocumentationCommentId),
			ListOrder: ListOrder && !excluded.Contains(MarkupDiagnostics.OrderElementsOfDocumentationListId),
			Padding: Padding && !excluded.Contains(MarkupDiagnostics.RemoveDocumentationPaddingId)
		);
	}
}
