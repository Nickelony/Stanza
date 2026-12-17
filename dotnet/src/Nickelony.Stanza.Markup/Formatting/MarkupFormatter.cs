using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Core.Xml;

namespace Nickelony.Stanza.Markup.Formatting;

/// <summary>Formats a markup document: its spacing and removal edits, then the reprint of its member bodies.</summary>
internal static class MarkupFormatter
{
	/// <summary>
	/// Applies edits to the source, so text outside each edit keeps its bytes, attributes and entities included.
	/// </summary>
	public static MarkupFormatResult Format(
		string source,
		MarkupOptions options,
		DocLayoutOptions? reprintLayout = null,
		long maxDocumentCharacters = MarkupLimits.DefaultMaxDocumentCharacters,
		CancellationToken cancellationToken = default
	)
	{
		var sourceText = MarkupSourceText.Build(source);

		// The table settles the pairs and the tool defaults, so each step below reads one set.
		MarkupJudged judged = MarkupRuleTable.Resolve(options.Rules, options.DisabledRules);

		MarkupFindings findings = MarkupAnalysis.Measure(
			sourceText,
			options,
			judged,
			skipsMembers: reprintLayout is not null,
			maxDocumentCharacters,
			cancellationToken
		);

		if (findings.Failure is { } failure)
			return new(source, [], failure);

		List<MarkupEdit> edits = [];

		MarkupRuleSet measured = judged.Measured;

		AddSpacingEdits(sourceText, findings, measured, edits);
		AddCommentedSpacingEdits(sourceText, findings, measured, edits);
		AddRemovalEdits(sourceText, findings, measured, edits);
		AddSlashEdits(sourceText, findings, measured, edits);
		AddEmptyElementEdits(sourceText, findings, measured, edits);

		if (measured.Contains(MarkupDiagnostics.SeparateMarkupCommentMarkerFromTextId))
		{
			foreach (MarkupCommentMarker marker in findings.CommentMarkers)
				AddMarkerEdit(sourceText, marker, edits);
		}

		if (reprintLayout is { } layout && findings.Root is { } root)
		{
			DocCleanupOptions cleanup = DocCleanupOptions
				.From(options.Rules, options.Langwords, options.LowercaseWords)
				.Without(options.ExcludedFixes);

			foreach (
				MarkupReprintedBody body in MarkupReprint.Collect(
					root,
					sourceText,
					reprintLayout: layout,
					cleanup,
					skipsPropertyElements: options.Policy.SkipsPropertyElements,
					cancellationToken
				)
			)
			{
				AddReprintEdit(sourceText, body, edits);
			}
		}

		// A rule a run keeps out decides every gap as it does without the option, and only its fix is left unwritten.
		edits.RemoveAll(edit => !options.AppliesFix(edit.Id));

		return Apply(source, sourceText, edits, maxDocumentCharacters, cancellationToken);
	}

	/// <summary>Applies the edits in document order and checks the document a reprint would write.</summary>
	public static MarkupFormatResult Apply(
		string source,
		MarkupSourceText sourceText,
		List<MarkupEdit> edits,
		long maxDocumentCharacters = MarkupLimits.DefaultMaxDocumentCharacters,
		CancellationToken cancellationToken = default
	)
	{
		if (edits.Count == 0)
			return new(source, [], null);

		// The edits are gathered one kind at a time, and a child's after its parent's, so the list goes into document order.
		// The sort is stable, so two edits at one offset keep the order they were gathered in.
		edits = [.. edits.OrderBy(edit => edit.Change.Span.Start)];

		List<MarkupChange> changes = [.. edits.Select(edit => edit.Change)];

		// A defensive guard: the applier copies the document change by change,
		// so a list that overlaps or reaches past the end would throw.
		// The document is refused as a defect instead.
		if (!IsSortedWithoutOverlap(sourceText, changes))
			return new(source, [], new MarkupFailure("overlapping edits", MarkupFailure.FirstLine, MarkupFailure.FirstColumn)) { IsDefect = true };

		string text = sourceText.Apply(changes);

		// A prefix can be declared outside the member, so the whole document must parse under the original limits.
		if (edits.Exists(static edit => edit.Id == MarkupDiagnostics.ReprintDocumentationMemberBodyId))
		{
			MarkupParse proposed = MarkupAnalysis.Parse(MarkupSourceText.Build(text), maxDocumentCharacters, cancellationToken);

			if (proposed.Failure is { } failure)
				return new(source, [], failure with { Reason = $"an unreadable reprint ({failure.Reason})" }) { IsDefect = true };

			// A reprint starts with a member, so even a valid file of comments alone would have lost its root.
			if (proposed.Root is null)
			{
				return new(source, [], new MarkupFailure("a reprint without a root element", MarkupFailure.FirstLine, MarkupFailure.FirstColumn))
				{
					IsDefect = true,
				};
			}
		}

		return new(text, [.. edits], null);
	}

	private static void AddSpacingEdits(MarkupSourceText sourceText, MarkupFindings findings, MarkupRuleSet measured, List<MarkupEdit> edits)
	{
		if (!measured.Contains(MarkupDiagnostics.SeparateMultiLineMarkupElementsId))
			return;

		foreach (MarkupGap gap in findings.Gaps)
		{
			edits.Add(
				new MarkupEdit(
					Change: CreateInsertion(sourceText, gap.NextStartLineIndex),
					Line: gap.NextStartLineIndex + 1,
					Message: MarkupDiagnostics.AddBlankLineMessage,
					Id: MarkupDiagnostics.SeparateMultiLineMarkupElementsId
				)
			);
		}
	}

	private static void AddCommentedSpacingEdits(MarkupSourceText sourceText, MarkupFindings findings, MarkupRuleSet measured, List<MarkupEdit> edits)
	{
		if (!measured.Contains(MarkupDiagnostics.SeparateCommentedMarkupElementId))
			return;

		foreach (MarkupGap gap in findings.CommentedGaps)
		{
			edits.Add(
				new MarkupEdit(
					Change: CreateInsertion(sourceText, gap.NextStartLineIndex),
					Line: gap.NextStartLineIndex + 1,
					Message: MarkupDiagnostics.AddBlankLineAboveCommentMessage,
					Id: MarkupDiagnostics.SeparateCommentedMarkupElementId
				)
			);
		}
	}

	private static void AddRemovalEdits(MarkupSourceText sourceText, MarkupFindings findings, MarkupRuleSet measured, List<MarkupEdit> edits)
	{
		foreach (MarkupRemoval removal in findings.Removals)
		{
			if (!measured.Contains(removal.Id))
				continue;

			MarkupGap gap = removal.Gap;

			edits.Add(
				new MarkupEdit(
					Change: CreateCollapse(
						sourceText,
						previousEndLineIndex: gap.PreviousEndLineIndex,
						nextStartLineIndex: gap.NextStartLineIndex,
						keptBlankLines: removal.KeptBlankLines
					),

					Line: gap.NextStartLineIndex + 1,
					Message: GetRemovalMessage(removal.Id),
					Id: removal.Id
				)
			);
		}
	}

	private static string GetRemovalMessage(string id)
	{
		return id switch
		{
			MarkupDiagnostics.CollapseExtraBlankLinesBetweenMarkupElementsId => MarkupDiagnostics.RemoveBlankLinesMessage,
			MarkupDiagnostics.RemoveMarkupElementPaddingId => MarkupDiagnostics.RemovePaddingMessage,
			_ => MarkupDiagnostics.RemoveBlankLineMessage,
		};
	}

	private static void AddSlashEdits(MarkupSourceText sourceText, MarkupFindings findings, MarkupRuleSet measured, List<MarkupEdit> edits)
	{
		// The table leaves at most one half of the pair measured.
		bool spaced = measured.Contains(MarkupDiagnostics.SeparateSlashOfSelfClosingMarkupElementId);

		if (!spaced && !measured.Contains(MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId))
			return;

		foreach (MarkupSlashGap gap in findings.SlashGaps)
		{
			if (!gap.NeedsChange(spaced))
				continue;

			int slashStart = sourceText.GetLine(gap.LineIndex).Start + gap.SlashOffset;

			edits.Add(
				new MarkupEdit(
					Change: new MarkupChange(MarkupSpan.FromBounds(slashStart - gap.GapLength, slashStart), spaced ? " " : string.Empty),
					Line: gap.LineIndex + 1,
					Message: spaced ? MarkupDiagnostics.AddSlashSpaceMessage : MarkupDiagnostics.RemoveSlashSpaceMessage,

					Id: spaced
						? MarkupDiagnostics.SeparateSlashOfSelfClosingMarkupElementId
						: MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId,

					Column: gap.SlashOffset + 1
				)
			);
		}
	}

	private static void AddEmptyElementEdits(MarkupSourceText sourceText, MarkupFindings findings, MarkupRuleSet measured, List<MarkupEdit> edits)
	{
		// The tag follows the slash pair, so the rules settle in one pass: the tight half decides only when it owns the slash.
		bool spaced = !measured.Contains(MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId);

		foreach (MarkupEmptyElement element in findings.EmptyElements)
		{
			int bracketStart = sourceText.GetLine(element.LineIndex).Start + element.BracketOffset;

			edits.Add(
				new MarkupEdit(
					Change: new MarkupChange(
						MarkupSpan.FromBounds(bracketStart - element.GapLength, bracketStart + element.Length),
						element.BuildTail(spaced)
					),

					Line: element.LineIndex + 1,
					Message: MarkupDiagnostics.WriteSelfClosingTagMessage,
					Id: MarkupDiagnostics.WriteEmptyMarkupElementAsSelfClosingTagId,
					Column: element.BracketOffset + 1
				)
			);
		}
	}

	private static bool IsSortedWithoutOverlap(MarkupSourceText sourceText, IReadOnlyList<MarkupChange> changes)
	{
		int previousEnd = 0;

		foreach (MarkupChange change in changes)
		{
			if (change.Span.Start < previousEnd || change.Span.End > sourceText.Length)
				return false;

			previousEnd = change.Span.End;
		}

		return true;
	}

	private static void AddMarkerEdit(MarkupSourceText sourceText, MarkupCommentMarker marker, List<MarkupEdit> edits)
	{
		int insertOffset = sourceText.GetLine(marker.LineIndex).Start + marker.SpaceOffset;

		edits.Add(
			new MarkupEdit(
				Change: new MarkupChange(new MarkupSpan(insertOffset, 0), " "),
				Line: marker.LineIndex + 1,
				Message: MarkupDiagnostics.AddSpaceMessage,
				Id: MarkupDiagnostics.SeparateMarkupCommentMarkerFromTextId,
				Column: marker.MarkerOffset + 1
			)
		);
	}

	private static MarkupChange CreateInsertion(MarkupSourceText sourceText, int nextStartLineIndex)
	{
		int start = sourceText.GetLine(nextStartLineIndex).Start;
		return new(new MarkupSpan(start, 0), GetGapEnding(sourceText, start, nextStartLineIndex));
	}

	private static MarkupChange CreateCollapse(MarkupSourceText sourceText, int previousEndLineIndex, int nextStartLineIndex, int keptBlankLines)
	{
		int start = sourceText.GetLine(previousEndLineIndex).EndIncludingLineBreak;

		// The collapsed gap repeats the ending of the next line, so a document that mixes line endings keeps each line's own.
		return new(
			MarkupSpan.FromBounds(start, sourceText.GetLine(nextStartLineIndex).Start),
			Repeat(GetGapEnding(sourceText, start, nextStartLineIndex), keptBlankLines)
		);
	}

	/// <summary>
	/// After a bare carriage return the gap writes another, since a line feed would join it into one CRLF break.
	/// </summary>
	private static string GetGapEnding(MarkupSourceText sourceText, int start, int nextStartLineIndex)
	{
		string ending = sourceText.GetLineEnding(nextStartLineIndex);
		return start > 0 && sourceText.Text[start - 1] == '\r' && ending.Length > 0 && ending[0] == '\n' ? "\r" : ending;
	}

	private static string Repeat(string value, int count)
	{
		if (count <= 0)
			return string.Empty;

		if (value.Length == 1)
			return new string(value[0], count);

		var builder = new StringBuilder(value.Length * count);

		for (int index = 0; index < count; index++)
			builder.Append(value);

		return builder.ToString();
	}

	private static void AddReprintEdit(MarkupSourceText sourceText, MarkupReprintedBody body, List<MarkupEdit> edits)
	{
		if (string.Equals(sourceText.Text.Substring(body.Span.Start, body.Span.Length), body.Text, StringComparison.Ordinal))
			return;

		edits.Add(
			new MarkupEdit(
				Change: new MarkupChange(body.Span, body.Text),
				Line: body.LineIndex + 1,
				Message: MarkupDiagnostics.ReprintBodyMessage,
				Id: MarkupDiagnostics.ReprintDocumentationMemberBodyId
			)
		);
	}
}
