using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Arguments;

/// <summary>Builds the text changes that add or remove argument names.</summary>
internal static class ArgumentEdits
{
	public static ImmutableArray<TextChange> CreateNameInsertions(SyntaxNode root, Diagnostic diagnostic, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		ImmutableArray<(int Index, string Name)> names = FixOptions.Parse(diagnostic).ArgumentNames;

		if (
			names.IsDefaultOrEmpty
			|| root.FindToken(diagnostic.Location.SourceSpan.Start).Parent?.FirstAncestorOrSelf<BaseArgumentListSyntax>() is not { } argumentList
			|| argumentList.Span != diagnostic.Location.SourceSpan
		)
		{
			return [];
		}

		ImmutableArray<TextChange>.Builder changes = ImmutableArray.CreateBuilder<TextChange>(names.Length);

		// An index past the list or an argument that has a name now means the call changed since the report, so nothing is written.
		foreach ((int index, string name) in names)
		{
			if (index >= argumentList.Arguments.Count || argumentList.Arguments[index] is not { NameColon: null } argument)
				return [];

			changes.Add(new TextChange(new TextSpan(argument.SpanStart, 0), FormatName(name)));
		}

		return changes.MoveToImmutable();
	}

	/// <summary>Removes every name of the set the diagnostic carries, which the analyzer checked together.</summary>
	/// <remarks>
	/// One name removed alone could let another overload win, so each report of a call removes the same set.
	/// </remarks>
	public static ImmutableArray<TextChange> CreateNameRemovals(
		SyntaxNode root,
		SourceText sourceText,
		Diagnostic diagnostic,
		CancellationToken cancellationToken
	)
	{
		cancellationToken.ThrowIfCancellationRequested();

		ImmutableArray<(int Index, string Name)> names = FixOptions.Parse(diagnostic).ArgumentNames;

		if (
			names.IsDefaultOrEmpty
			|| root.FindToken(diagnostic.Location.SourceSpan.Start).Parent?.FirstAncestorOrSelf<NameColonSyntax>() is not { } nameColon
			|| nameColon.Span != diagnostic.Location.SourceSpan
			|| nameColon.Parent is not ArgumentSyntax { Parent: BaseArgumentListSyntax argumentList } reported
		)
		{
			return [];
		}

		int reportedIndex = argumentList.Arguments.IndexOf(reported);
		bool coversTheReport = false;

		ImmutableArray<TextChange>.Builder changes = ImmutableArray.CreateBuilder<TextChange>();

		// An index past the list or an argument that writes no such name now means the call changed since the report,
		// and a set without the reported name is not the one checked for it, so nothing is written.
		// Before C# 7.2 the set holds every name before the reported one.
		foreach ((int index, string name) in names)
		{
			if (
				index >= argumentList.Arguments.Count
				|| argumentList.Arguments[index] is not { NameColon: { } written } argument
				|| !string.Equals(written.Name.Identifier.ValueText, name, StringComparison.Ordinal)
			)
			{
				return [];
			}

			coversTheReport |= index == reportedIndex;
			changes.AddRange(CreateRemovals(sourceText, written, argument));
		}

		return coversTheReport ? changes.ToImmutable() : [];
	}

	private static ImmutableArray<TextChange> CreateRemovals(SourceText sourceText, NameColonSyntax nameColon, ArgumentSyntax argument)
	{
		// A `ref`, `out` or `in` argument writes its keyword before the expression,
		// so the argument starts at the keyword rather than at the expression.
		int contentStart = argument.RefKindKeyword.IsKind(SyntaxKind.None) ? argument.Expression.SpanStart : argument.RefKindKeyword.SpanStart;

		var gap = TextSpan.FromBounds(nameColon.ColonToken.Span.End, contentStart);
		bool gapIsWhitespace = StanzaText.IsWhitespaceOnly(sourceText, gap);

		if (gapIsWhitespace && StanzaText.IsWhitespaceOnly(sourceText, TextSpan.FromBounds(nameColon.Name.Span.End, nameColon.ColonToken.SpanStart)))
			return [new TextChange(TextSpan.FromBounds(nameColon.SpanStart, contentStart), string.Empty)];

		// A comment keeps its place, and the colon takes one space beside it with it,
		// so the comment ends up beside what stood before the name rather than a space away from it.
		TextSpan colon = nameColon.ColonToken.Span;
		TextSpan name = FindNameRemoval(sourceText, nameColon, out bool endsOnDirective);

		TextSpan colonRemoval =
			gapIsWhitespace && !endsOnDirective
				? ReadSpanThroughPrecedingSpaces(sourceText, colon, limit: nameColon.Name.Span.End)
				: ReadSpanThroughFollowingSpaces(sourceText, colon, limit: contentStart);

		return [new TextChange(name, string.Empty), new TextChange(colonRemoval, string.Empty)];
	}

	/// <summary>Finds the name and the whitespace after it, up to a directive that has to keep its own line.</summary>
	private static TextSpan FindNameRemoval(SourceText sourceText, NameColonSyntax nameColon, out bool endsOnDirective)
	{
		SyntaxToken name = nameColon.Name.Identifier;
		int end = StanzaText.SkipWhitespace(sourceText, name.Span.End, nameColon.ColonToken.SpanStart);

		// A directive starts its line, so the line break before it has to stay, or it would join the text before the name.
		endsOnDirective = end < nameColon.ColonToken.SpanStart && sourceText[end] == '#';

		if (!endsOnDirective)
			return TextSpan.FromBounds(name.SpanStart, end);

		TextLine directiveLine = sourceText.Lines.GetLineFromPosition(end);
		TextLine nameLine = sourceText.Lines.GetLineFromPosition(name.SpanStart);

		// A name that stands alone on its line takes the line with it; one that follows other text leaves the line break.
		return StanzaText.StartsItsLine(sourceText, name.SpanStart)
			? TextSpan.FromBounds(nameLine.Start, directiveLine.Start)
			: TextSpan.FromBounds(name.SpanStart, sourceText.Lines[directiveLine.LineNumber - 1].End);
	}

	private static TextSpan ReadSpanThroughFollowingSpaces(SourceText sourceText, TextSpan span, int limit) =>
		TextSpan.FromBounds(span.Start, StanzaText.SkipBlanksForward(sourceText, span.End, limit));

	private static TextSpan ReadSpanThroughPrecedingSpaces(SourceText sourceText, TextSpan span, int limit) =>
		TextSpan.FromBounds(StanzaText.SkipBlanksBackward(sourceText, span.Start, limit), span.End);

	private static string FormatName(string name) => $"{ArgumentBinding.EscapeName(name)}: ";
}
