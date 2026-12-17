using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Counts the blank lines past a cap in each run that token trivia holds, and removes them.</summary>
internal static class BlankLineSurplus
{
	/// <summary>Collects the span of the lines past the cap in each run of blank lines.</summary>
	/// <remarks>
	/// A comment or a directive ends a run. A survey passes onFollowed, called for each run within the cap.
	/// </remarks>
	public static List<TextSpan> CollectSurplusSpans(
		SyntaxNode root,
		SourceText sourceText,
		int cap,
		CancellationToken cancellationToken,
		Action? onFollowed = null
	)
	{
		return CollectSpans(root, sourceText, minimumListCount: cap, capOf: (_, _) => cap, onFollowed, cancellationToken);
	}

	/// <summary>Collects every run of blank lines, less a line kept beside a comment or between imports.</summary>
	/// <remarks>
	/// A run at the start or the end of the file keeps nothing, as it separates nothing.
	/// </remarks>
	public static List<TextSpan> CollectResetSpans(SyntaxNode root, SourceText sourceText, CancellationToken cancellationToken)
	{
		int ReadCap(int firstLineIndex, int count)
		{
			int above = firstLineIndex - 1;
			int below = firstLineIndex + count;

			// An editor that reads no line break in a separator such as U+2028 shows the line below it as the end of the line above.
			int ending = above >= 0 && EndsInSeparator(sourceText, sourceText.Lines[above]) ? 1 : 0;

			if (above < 0 || StanzaText.IsWhitespaceOnly(sourceText, sourceText.Lines[below].Start, sourceText.Length))
				return ending;

			bool keepsOne =
				IsCommentOnlyLine(root, sourceText, above)
				|| IsCommentOnlyLine(root, sourceText, below)
				|| SeparatesTwoImports(root, sourceText, below);

			return Math.Min(count, (keepsOne ? 1 : 0) + ending);
		}

		return CollectSpans(root, sourceText, minimumListCount: 0, capOf: ReadCap, onFollowed: null, cancellationToken);
	}

	/// <summary>Creates the removal of a span of whole blank lines, or returns <see langword="null"/>.</summary>
	public static TextChange? CreateSurplusRemoval(SourceText sourceText, TextSpan span)
	{
		if (span.IsEmpty || span.End > sourceText.Length)
			return null;

		bool startsALine = sourceText.Lines.GetLineFromPosition(span.Start).Start == span.Start;
		bool endsALine = sourceText.Lines.GetLineFromPosition(span.End).Start == span.End;

		return startsALine && endsALine && StanzaText.IsWhitespaceOnly(sourceText, span) ? new TextChange(span, string.Empty) : null;
	}

	/// <summary>Whether every character of the line that is not whitespace belongs to a comment.</summary>
	/// <remarks>
	/// A documentation comment counts. A comment after code does not, nor do the later lines of one that starts there.
	/// </remarks>
	private static bool IsCommentOnlyLine(SyntaxNode root, SourceText sourceText, int lineIndex)
	{
		TextLine line = sourceText.Lines[lineIndex];
		int position = StanzaText.SkipWhitespace(sourceText, line.Start, line.End);

		if (position == line.End)
			return false;

		while (position < line.End)
		{
			// A documentation comment's span leaves out its first slashes, which its full span holds.
			SyntaxTrivia trivia = root.FindTrivia(position);

			if (!IsComment(trivia) || !trivia.FullSpan.Contains(position))
				return false;

			// A comment in the trailing trivia of a token starts on that token's line, after its code.
			if (trivia.FullSpan.Start < line.Start && trivia.FullSpan.Start >= trivia.Token.Span.End)
				return false;

			position = StanzaText.SkipWhitespace(sourceText, trivia.FullSpan.End, line.End);
		}

		return true;
	}

	private static bool EndsInSeparator(SourceText sourceText, TextLine line) =>
		line.EndIncludingLineBreak > line.End && sourceText[line.End] is '\u0085' or '\u2028' or '\u2029';

	/// <summary>Whether the line opens an import directive that another one directly precedes.</summary>
	private static bool SeparatesTwoImports(SyntaxNode root, SourceText sourceText, int lineIndex)
	{
		TextLine line = sourceText.Lines[lineIndex];
		SyntaxToken token = root.FindToken(StanzaText.SkipWhitespace(sourceText, line.Start, line.End));

		return IsImport(token.Parent) && token.Parent!.GetFirstToken() == token && IsImport(token.GetPreviousToken().Parent);
	}

	private static bool IsImport(SyntaxNode? node) => node is UsingDirectiveSyntax or ExternAliasDirectiveSyntax;

	private static bool IsComment(SyntaxTrivia trivia)
	{
		return trivia.Kind()
			is SyntaxKind.SingleLineCommentTrivia
				or SyntaxKind.MultiLineCommentTrivia
				or SyntaxKind.SingleLineDocumentationCommentTrivia
				or SyntaxKind.MultiLineDocumentationCommentTrivia;
	}

	private static List<TextSpan> CollectSpans(
		SyntaxNode root,
		SourceText sourceText,
		int minimumListCount,
		Func<int, int, int> capOf,
		Action? onFollowed,
		CancellationToken cancellationToken
	)
	{
		List<TextSpan> spans = [];

		// A file of nothing but whitespace stays as written.
		if (StanzaText.IsWhitespaceOnly(sourceText, new TextSpan(0, sourceText.Length)))
			return spans;

		foreach (SyntaxToken token in root.DescendantTokens())
		{
			cancellationToken.ThrowIfCancellationRequested();

			SyntaxTriviaList leading = token.LeadingTrivia;

			// Every blank line of a run is a line break of its own, so a list with no more than the cap holds no surplus.
			if (leading.Count > minimumListCount || (onFollowed is not null && leading.Count > 0))
				CollectFromList(leading, sourceText, capOf, spans, onFollowed);
		}

		return spans;
	}

	private static void CollectFromList(
		SyntaxTriviaList leading,
		SourceText sourceText,
		Func<int, int, int> capOf,
		List<TextSpan> spans,
		Action? onFollowed
	)
	{
		// A list that opens mid-line is a token on the line of the one before it, which has no blank line to count.
		bool onBlankLine = IsLineStart(sourceText, leading.FullSpan.Start);

		int firstLineIndex = 0;
		int count = 0;

		foreach (SyntaxTrivia trivia in leading)
		{
			if (trivia.IsKind(SyntaxKind.WhitespaceTrivia))
				continue;

			if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
			{
				if (onBlankLine)
				{
					firstLineIndex = count == 0 ? sourceText.Lines.GetLineFromPosition(trivia.SpanStart).LineNumber : firstLineIndex;
					count++;
				}
				else
				{
					AddSurplus(spans, sourceText, firstLineIndex, count, capOf, onFollowed);
					count = 0;
				}

				onBlankLine = true;
				continue;
			}

			// Any other trivia holds text, so it ends the run, and a directive or a documentation comment takes its own line break.
			AddSurplus(spans, sourceText, firstLineIndex, count, capOf, onFollowed);

			count = 0;
			onBlankLine = IsLineStart(sourceText, trivia.FullSpan.End);
		}

		AddSurplus(spans, sourceText, firstLineIndex, count, capOf, onFollowed);
	}

	/// <summary>Adds the span of the first lines of a run past the cap, which keeps the last ones.</summary>
	private static void AddSurplus(
		List<TextSpan> spans,
		SourceText sourceText,
		int firstLineIndex,
		int count,
		Func<int, int, int> capOf,
		Action? onFollowed
	)
	{
		if (count == 0)
			return;

		int cap = capOf(firstLineIndex, count);

		if (count <= cap)
		{
			onFollowed?.Invoke();
			return;
		}

		int surplus = count - cap;

		spans.Add(TextSpan.FromBounds(sourceText.Lines[firstLineIndex].Start, sourceText.Lines[firstLineIndex + surplus].Start));
	}

	private static bool IsLineStart(SourceText sourceText, int position) => sourceText.Lines.GetLineFromPosition(position).Start == position;
}
