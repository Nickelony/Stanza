using System;
using System.Collections.Generic;

namespace Nickelony.Stanza.Markup.Core;

// Partner is the other half of the rule's pair, or null when it has none.
// IsDefaultHalf says whether it owns what its pair shares when both halves are enabled.
// IsToolDefault says whether stanza-markup applies it where no line enables a half and no line sets it to none.
// OwnsGaps says whether another rule needs to know which gaps this rule owns.

/// <summary>One markup rule as the engine, the tool and the analyzer read it.</summary>
internal readonly record struct MarkupRuleEntry(string Id, string? Partner, bool IsDefaultHalf, bool IsToolDefault, bool OwnsGaps);

/// <summary>The markup rules with each one's partner, default half and tool default, which every host reads.</summary>
/// <remarks>
/// The descriptors ship the markup rules off, so the tool defaults apply in <c>stanza-markup</c> alone.
/// </remarks>
internal static class MarkupRuleTable
{
	public static IReadOnlyList<MarkupRuleEntry> Entries { get; } =
	[
		new(
			Id: MarkupDiagnostics.SeparateMultiLineMarkupElementsId,
			Partner: MarkupDiagnostics.KeepMultiLineMarkupElementsTogetherId,
			IsDefaultHalf: true,
			IsToolDefault: true,
			OwnsGaps: false
		),

		new(
			Id: MarkupDiagnostics.KeepMultiLineMarkupElementsTogetherId,
			Partner: MarkupDiagnostics.SeparateMultiLineMarkupElementsId,
			IsDefaultHalf: false,
			IsToolDefault: false,
			OwnsGaps: true
		),

		new(Id: MarkupDiagnostics.KeepSingleLineMarkupElementsTogetherId, Partner: null, IsDefaultHalf: false, IsToolDefault: false, OwnsGaps: true),
		new(Id: MarkupDiagnostics.SeparateCommentedMarkupElementId, Partner: null, IsDefaultHalf: false, IsToolDefault: false, OwnsGaps: true),
		new(Id: MarkupDiagnostics.RemoveMarkupElementPaddingId, Partner: null, IsDefaultHalf: false, IsToolDefault: false, OwnsGaps: false),

		new(
			Id: MarkupDiagnostics.CollapseExtraBlankLinesBetweenMarkupElementsId,
			Partner: null,
			IsDefaultHalf: false,
			IsToolDefault: true,
			OwnsGaps: false
		),

		new(Id: MarkupDiagnostics.SeparateMarkupCommentMarkerFromTextId, Partner: null, IsDefaultHalf: false, IsToolDefault: true, OwnsGaps: false),

		new(
			Id: MarkupDiagnostics.SeparateSlashOfSelfClosingMarkupElementId,
			Partner: MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId,
			IsDefaultHalf: true,
			IsToolDefault: false,
			OwnsGaps: false
		),

		new(
			Id: MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId,
			Partner: MarkupDiagnostics.SeparateSlashOfSelfClosingMarkupElementId,
			IsDefaultHalf: false,
			IsToolDefault: false,
			OwnsGaps: false
		),

		new(
			Id: MarkupDiagnostics.WriteEmptyMarkupElementAsSelfClosingTagId,
			Partner: null,
			IsDefaultHalf: false,
			IsToolDefault: false,
			OwnsGaps: false
		),
	];

	/// <summary>The entry of the rule, or <see langword="null"/> when the ID names no markup rule.</summary>
	public static MarkupRuleEntry? Find(string id)
	{
		foreach (MarkupRuleEntry entry in Entries)
		{
			if (string.Equals(entry.Id, id, StringComparison.Ordinal))
				return entry;
		}

		return null;
	}

	/// <summary>The rules <c>stanza-markup</c> applies to a file whose lines enable and disable these rules.</summary>
	/// <remarks>
	/// One enabled half of a pair takes what the pair shares, and two enabled halves give it to the default half.
	/// </remarks>
	public static MarkupJudged Resolve(MarkupRuleSet enabled, MarkupRuleSet disabled)
	{
		// A rule enabled nowhere applies when it is a tool default that no line sets to none.
		List<string> applied = [];

		foreach (MarkupRuleEntry entry in Entries)
		{
			if (Applies(entry, enabled, disabled))
				applied.Add(entry.Id);
		}

		return new MarkupJudged(
			Measured: MarkupRuleSet.From(applied),
			GapOwners: MarkupRuleSet.From(applied.FindAll(static id => Find(id) is { OwnsGaps: true }))
		);
	}

	private static bool Applies(MarkupRuleEntry entry, MarkupRuleSet enabled, MarkupRuleSet disabled)
	{
		bool partnerEnabled = entry.Partner is { } partner && enabled.Contains(partner);

		if (enabled.Contains(entry.Id))
			return !partnerEnabled || entry.IsDefaultHalf;

		return !partnerEnabled && entry.IsToolDefault && !disabled.Contains(entry.Id);
	}
}
