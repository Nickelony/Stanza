using System.Collections.Generic;

namespace Nickelony.Stanza.Markup.Core;

// ShipsOn is the descriptor's isEnabledByDefault, which a guard test checks, so `default` reads as the build reads it.

/// <summary>One documentation clean-up of the <c>stanza</c> level, and whether its rule ships on.</summary>
internal readonly record struct DocCleanupEntry(string Id, bool ShipsOn);

/// <summary>The clean-ups that the <c>stanza</c> level enables, which a <c>cleanup</c> reprint applies.</summary>
internal static class DocCleanupTable
{
	public static IReadOnlyList<DocCleanupEntry> Entries { get; } =
	[
		new(Id: MarkupDiagnostics.RemoveDocumentationPaddingId, ShipsOn: false),
		new(Id: MarkupDiagnostics.KeepSlashOfSelfClosingTagTightId, ShipsOn: false),
		new(Id: MarkupDiagnostics.WriteEmptyElementAsSelfClosingTagId, ShipsOn: false),
		new(Id: MarkupDiagnostics.CapitalizeDocumentationTextId, ShipsOn: false),
		new(Id: MarkupDiagnostics.EndDocumentationTextWithPeriodId, ShipsOn: false),
		new(Id: MarkupDiagnostics.MarkLanguageKeywordsId, ShipsOn: false),
		new(Id: MarkupDiagnostics.OrderElementsOfDocumentationCommentId, ShipsOn: false),
		new(Id: MarkupDiagnostics.OrderElementsOfDocumentationListId, ShipsOn: false),
	];
}
