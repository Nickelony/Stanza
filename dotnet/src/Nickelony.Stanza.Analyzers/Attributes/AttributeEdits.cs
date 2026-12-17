using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Analyzers.Attributes;

/// <summary>
/// Builds the edits that join neighboring attribute lists and that split a list into one list for each attribute.
/// </summary>
internal static class AttributeEdits
{
	private const string JoinSeparator = ", ";

	/// <summary>Creates the joins among the lists of a declaration, read from its first list.</summary>
	/// <remarks>
	/// They are decided together on the joined line, so every fix order writes one text.
	/// </remarks>
	public static ImmutableArray<AttributeEdit> CreateJoinEdits(AttributeListSyntax first, StanzaOptions options)
	{
		// Nearly every declaration has one list, and it needs no join.
		if (!IsFirstOfItsOwner(first) || first.Parent is not { } owner || FindNeighbor(first.CloseBracketToken.GetNextToken(), owner) is null)
			return [];

		List<AttributeListSyntax> lists = CollectListsOfOwner(first);

		// A list being typed or one the parser recovered leaves no line to measure, so the declaration keeps its lists.
		if (lists.Any(static list => list.ContainsDiagnostics || list.Attributes.Count == 0))
			return [];

		// Each list is judged once, because both the join and the width of the joined line ask about it.
		bool[] judged = [.. lists.Select(IsJudged)];
		List<AttributeEdit>? edits = null;

		SourceText sourceText = first.SyntaxTree.GetText();

		// A join from a later line that left the declaration on one line would make a multi-line unit single-line,
		// which changes the blank lines other rules ask for beside it.
		bool joinsAcrossLines =
			owner is CompilationUnitSyntax
			|| StanzaSyntax.IsMultiLine(sourceText, TextSpan.FromBounds(lists[lists.Count - 1].Span.End, owner.Span.End));

		int column = ReadColumnAfterAttributes(sourceText, lists[0], options);

		for (int index = 1; index < lists.Count; index++)
		{
			AttributeListSyntax previous = lists[index - 1];
			AttributeListSyntax next = lists[index];

			bool sameLine = !StanzaSyntax.IsMultiLine(sourceText, TextSpan.FromBounds(previous.Span.End, next.SpanStart));

			if (CanJoin(lists, judged, index, sourceText) && (sameLine || joinsAcrossLines))
			{
				string piece = JoinSeparator + ReadAttributesText(sourceText, next);
				int pieceColumns = TextColumns.GetColumns(text: piece, tabColumns: options.TabColumns, startColumn: column, afterContent: true);

				// A join on one line never widens it, and a join from a later line stops where the line would pass the limit.
				if (sameLine || FitsAfterJoin(sourceText, lists, judged, index, column: column + pieceColumns, options))
				{
					var between = TextSpan.FromBounds(GetLastAttribute(previous).Span.End, next.Attributes[0].SpanStart);
					(edits ??= []).Add(new AttributeEdit(new TextChange(between, JoinSeparator), next.Span));
					column += pieceColumns;

					continue;
				}
			}

			var kept = TextSpan.FromBounds(GetLastAttribute(previous).Span.End, GetLastAttribute(next).Span.End);

			column = StanzaSyntax.IsMultiLine(sourceText, kept)
				? ReadColumnAfterAttributes(sourceText, next, options)
				: column
					+ TextColumns.GetColumns(
						text: sourceText.ToString(kept),
						tabColumns: options.TabColumns,
						startColumn: column,
						afterContent: true
					);
		}

		return edits is null ? [] : [.. edits];
	}

	public static List<AttributeEdit> CreateJoinEdits(SyntaxNode root, StanzaOptions options, CancellationToken cancellationToken)
	{
		List<AttributeEdit> edits = [];

		foreach (AttributeListSyntax list in root.DescendantNodes().OfType<AttributeListSyntax>())
		{
			cancellationToken.ThrowIfCancellationRequested();
			edits.AddRange(CreateJoinEdits(list, options));
		}

		return edits;
	}

	/// <summary>Creates the split of a list that holds several attributes, or nothing.</summary>
	/// <remarks>
	/// A list on a line of its own gives each new list a line, and any other list keeps them on its line.
	/// </remarks>
	public static AttributeEdit? CreateSplitEdit(AttributeListSyntax list)
	{
		if (list.Attributes.Count < 2 || !IsJudged(list))
			return null;

		SourceText sourceText = list.SyntaxTree.GetText();
		SeparatedSyntaxList<AttributeSyntax> attributes = list.Attributes;

		// The text inside the brackets, such as a `return:` target, opens and closes each new list as it does this one.
		string open = sourceText.ToString(TextSpan.FromBounds(list.OpenBracketToken.Span.End, attributes[0].SpanStart));
		string close = sourceText.ToString(TextSpan.FromBounds(attributes[attributes.Count - 1].Span.End, list.CloseBracketToken.SpanStart));
		string separator = ReadSplitSeparator(sourceText, list);

		var text = new StringBuilder();

		for (int index = 1; index < attributes.Count; index++)
		{
			text.Append(close).Append(']').Append(separator).Append('[').Append(open);

			if (index < attributes.Count - 1)
				text.Append(attributes[index].ToString());
		}

		var between = TextSpan.FromBounds(attributes[0].Span.End, attributes[attributes.Count - 1].SpanStart);
		return new AttributeEdit(new TextChange(between, text.ToString()), list.Span);
	}

	public static List<AttributeEdit> CreateSplitEdits(SyntaxNode root, CancellationToken cancellationToken)
	{
		List<AttributeEdit> edits = [];

		foreach (AttributeListSyntax list in root.DescendantNodes().OfType<AttributeListSyntax>())
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (CreateSplitEdit(list) is { } edit)
				edits.Add(edit);
		}

		return edits;
	}

	/// <summary>Whether the pair judges a list: one clean line of a declaration it covers.</summary>
	/// <remarks>
	/// A parameter's lists stand inside a signature, where <c>[In, Optional]</c> reads as one marker.
	/// </remarks>
	private static bool IsJudged(AttributeListSyntax list)
	{
		bool coversOwner =
			list.Parent
			is CompilationUnitSyntax
				or AccessorDeclarationSyntax
				or LocalFunctionStatementSyntax
				or LambdaExpressionSyntax
				or (MemberDeclarationSyntax and not IncompleteMemberSyntax and not GlobalStatementSyntax);

		// A list being typed has no declaration after it, so the parser makes up the tokens that follow.
		bool isComplete =
			list.Attributes.Count > 0 && !list.ContainsDiagnostics && !list.CloseBracketToken.GetNextToken(includeZeroWidth: true).IsMissing;

		return coversOwner && isComplete && !StanzaSyntax.IsMultiLine(list) && HasOnlyLayoutBetweenItsParts(list);
	}

	/// <summary>Whether only whitespace stands between the parts of a list, so no comment is lost or copied.</summary>
	/// <remarks>
	/// The trivia before the opening bracket and after the closing one lies outside the list, in the gap a join reads.
	/// </remarks>
	private static bool HasOnlyLayoutBetweenItsParts(AttributeListSyntax list)
	{
		if (!IsLayout(list.OpenBracketToken.TrailingTrivia) || !IsLayout(list.CloseBracketToken.LeadingTrivia))
			return false;

		if (list.Target is { } target && !(HasOnlyLayoutAround(target.Identifier) && HasOnlyLayoutAround(target.ColonToken)))
			return false;

		foreach (SyntaxToken separator in list.Attributes.GetSeparators())
		{
			if (!HasOnlyLayoutAround(separator))
				return false;
		}

		foreach (AttributeSyntax attribute in list.Attributes)
		{
			if (!HasOnlyLayoutAround(attribute.GetFirstToken()) || !HasOnlyLayoutAround(attribute.GetLastToken()))
				return false;
		}

		return true;
	}

	private static bool HasOnlyLayoutAround(SyntaxToken token) => IsLayout(token.LeadingTrivia) && IsLayout(token.TrailingTrivia);

	private static bool IsLayout(SyntaxTriviaList trivia)
	{
		foreach (SyntaxTrivia piece in trivia)
		{
			if (!StanzaTrivia.IsLayout(piece))
				return false;
		}

		return true;
	}

	/// <summary>Whether two neighboring lists of one target can join, with only whitespace between them.</summary>
	/// <remarks>
	/// A blank line between two file lists sets them apart, because no rule removes it.
	/// </remarks>
	private static bool CanJoin(List<AttributeListSyntax> lists, bool[] judged, int index, SourceText sourceText)
	{
		if (!judged[index - 1] || !judged[index])
			return false;

		AttributeListSyntax previous = lists[index - 1];
		AttributeListSyntax next = lists[index];

		if (previous.Target?.Identifier.ValueText != next.Target?.Identifier.ValueText)
			return false;

		SyntaxTriviaList after = previous.CloseBracketToken.TrailingTrivia;
		SyntaxTriviaList before = next.OpenBracketToken.LeadingTrivia;

		if (!IsLayout(after) || !IsLayout(before))
			return false;

		return previous.Parent is not CompilationUnitSyntax
			|| sourceText.Lines.GetLineFromPosition(next.SpanStart).LineNumber - sourceText.Lines.GetLineFromPosition(previous.Span.End).LineNumber
				<= 1;
	}

	/// <summary>Whether a join from a later line fits, with the lists after it on their line joined too.</summary>
	private static bool FitsAfterJoin(
		SourceText sourceText,
		List<AttributeListSyntax> lists,
		bool[] judged,
		int index,
		int column,
		StanzaOptions options
	)
	{
		if (!options.HasLineLimit)
			return true;

		AttributeListSyntax joined = lists[index];

		int lineEnd = sourceText.Lines.GetLineFromPosition(joined.Span.End).End;
		int start = GetLastAttribute(joined).Span.End;

		var rest = new StringBuilder();

		// The lists after it on its line join it whatever the width, so the line is measured as they will stand.
		for (int later = index + 1; later < lists.Count && lists[later].SpanStart < lineEnd; later++)
		{
			if (!CanJoin(lists, judged, index: later, sourceText))
				continue;

			rest.Append(sourceText.ToString(TextSpan.FromBounds(start, GetLastAttribute(lists[later - 1]).Span.End))).Append(JoinSeparator);
			start = lists[later].Attributes[0].SpanStart;
		}

		rest.Append(sourceText.ToString(TextSpan.FromBounds(start, lineEnd)));

		return column + TextColumns.GetColumns(text: rest.ToString(), tabColumns: options.TabColumns, startColumn: column, afterContent: true)
			<= options.MaxLineLength;
	}

	/// <summary>Whether a list opens the lists of its declaration, where their joins are decided.</summary>
	public static bool IsFirstOfItsOwner(AttributeListSyntax list) => FindNeighbor(list.OpenBracketToken.GetPreviousToken(), list.Parent) is null;

	/// <summary>Collects the lists of the declaration a first list opens, in their order.</summary>
	private static List<AttributeListSyntax> CollectListsOfOwner(AttributeListSyntax first)
	{
		List<AttributeListSyntax> lists = [first];

		while (FindNeighbor(lists[lists.Count - 1].CloseBracketToken.GetNextToken(), first.Parent) is { } next)
			lists.Add(next);

		return lists;
	}

	/// <summary>Finds the list a bracket belongs to when that list belongs to the same declaration, or none.</summary>
	private static AttributeListSyntax? FindNeighbor(SyntaxToken bracket, SyntaxNode? owner) =>
		bracket.Parent is AttributeListSyntax neighbor && neighbor.Parent == owner ? neighbor : null;

	private static AttributeSyntax GetLastAttribute(AttributeListSyntax list) => list.Attributes[list.Attributes.Count - 1];

	private static string ReadAttributesText(SourceText sourceText, AttributeListSyntax list) =>
		sourceText.ToString(TextSpan.FromBounds(list.Attributes[0].SpanStart, GetLastAttribute(list).Span.End));

	/// <summary>Reads the column at the end of the last attribute of a list, on the line where it stands.</summary>
	private static int ReadColumnAfterAttributes(SourceText sourceText, AttributeListSyntax list, StanzaOptions options)
	{
		int end = GetLastAttribute(list).Span.End;
		return StanzaText.GetColumns(sourceText, TextSpan.FromBounds(sourceText.Lines.GetLineFromPosition(end).Start, end), options.TabColumns);
	}

	/// <summary>Reads the text a split writes between two lists: a line break and indentation, or a space.</summary>
	private static string ReadSplitSeparator(SourceText sourceText, AttributeListSyntax list)
	{
		SyntaxToken after = list.CloseBracketToken.GetNextToken();
		int line = sourceText.Lines.GetLineFromPosition(list.SpanStart).LineNumber;

		bool standsAlone =
			StanzaText.StartsItsLine(sourceText, list.SpanStart)
			&& (after.IsKind(SyntaxKind.None) || sourceText.Lines.GetLineFromPosition(after.SpanStart).LineNumber > line);

		return standsAlone ? StanzaText.ReadPreferredLineEnding(sourceText, line) + StanzaText.GetIndentation(sourceText, list.SpanStart) : " ";
	}
}
