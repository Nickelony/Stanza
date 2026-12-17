using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Reads the plain comments that open a file, the header, and the blank line below them.</summary>
/// <remarks>
/// The header is read as IDE0073 reads it, so one header means the same to both.
/// </remarks>
internal static class BlankLineFileHeaders
{
	public static void ReportFileHeaderGap(SyntaxNodeAnalysisContext context, StanzaRule rule)
	{
		var unit = (CompilationUnitSyntax)context.Node;

		// A comment above a type or a statement may describe it, so only an extern alias, an import, a namespace or an assembly or module attribute makes a header.
		if (!IsHeaderBelow(unit.ChildNodes().FirstOrDefault()))
			return;

		if (ReadHeader(unit.GetFirstToken()) is not { } header)
			return;

		string? template = StanzaOptions.From(context.Options, unit.SyntaxTree).FileHeaderTemplate;

		// With a template, the header is that text exactly, and IDE0073 reports any other comment.
		if (template is not null && !MatchesTemplate(header.Lines, template, Path.GetFileName(unit.SyntaxTree.FilePath)))
			return;

		context.ReportDiagnostic(Diagnostic.Create(rule.Descriptor, Location.Create(unit.SyntaxTree, header.Last.Span)));
	}

	/// <summary>
	/// Creates the change that writes the blank line below the header the first token of a file carries.
	/// </summary>
	public static TextChange? CreateInsertion(SourceText sourceText, SyntaxToken firstToken)
	{
		if (ReadHeader(firstToken) is not { } header)
			return null;

		int lastLineIndex = sourceText.Lines.GetLineFromPosition(header.Last.Span.End).LineNumber;

		return StanzaText.CreateBlankLineAt(sourceText, lastLineIndex + 1);
	}

	private static bool IsHeaderBelow(SyntaxNode? firstUnit)
	{
		return firstUnit switch
		{
			ExternAliasDirectiveSyntax or UsingDirectiveSyntax or BaseNamespaceDeclarationSyntax => true,
			AttributeListSyntax attributes => attributes.Target?.Identifier.Kind() is SyntaxKind.AssemblyKeyword or SyntaxKind.ModuleKeyword,
			_ => false,
		};
	}

	/// <summary>
	/// Reads the header as IDE0073 does, or nothing when a blank line, a directive or a documentation
	/// comment follows it, because the gap below it is then as written.
	/// </summary>
	private static FileHeader? ReadHeader(SyntaxToken firstToken)
	{
		SyntaxTriviaList leading = firstToken.LeadingTrivia;
		int index = 0;

		while (index < leading.Count && StanzaTrivia.IsLayout(leading[index]))
			index++;

		ImmutableArray<string>.Builder lines = ImmutableArray.CreateBuilder<string>();
		SyntaxTrivia last = default;

		int lastIndex = -1;
		int endOfLineCount = 0;

		bool done = false;

		for (; index < leading.Count && !done; index++)
		{
			SyntaxTrivia trivia = leading[index];

			switch (trivia.Kind())
			{
				case SyntaxKind.WhitespaceTrivia:
					endOfLineCount = 0;
					break;

				case SyntaxKind.SingleLineCommentTrivia:
					endOfLineCount = 0;
					lines.Add(ReadCommentText(trivia).Trim());

					last = trivia;
					lastIndex = index;

					break;

				case SyntaxKind.MultiLineCommentTrivia:
					// A block comment is the header only when no line comment came first, and it ends the search either way.
					if (lines.Count == 0)
					{
						lines.AddRange(
							ReadCommentText(trivia).Trim().Replace("\r\n", "\n").Split('\n').Select(static line => line.TrimStart(' ', '*'))
						);

						last = trivia;
						lastIndex = index;
					}

					done = true;
					break;

				case SyntaxKind.EndOfLineTrivia:
					endOfLineCount++;
					done = endOfLineCount > 1;

					break;

				default:
					// Only a directive above the comments is stepped over: disabled text, skipped tokens and documentation comments stop the search.
					done = !trivia.IsDirective || lastIndex >= 0;
					break;
			}
		}

		return lastIndex < 0 || !IsTightBelow(leading, lastIndex) ? null : new FileHeader(last, lines.ToImmutable());
	}

	/// <summary>
	/// Whether exactly one line break follows the trivia, with a comment or nothing else after it, so the gap is the
	/// tight one this rule fills.
	/// </summary>
	private static bool IsTightBelow(SyntaxTriviaList leading, int index)
	{
		int lineBreaks = 0;

		for (index++; index < leading.Count && StanzaTrivia.IsLayout(leading[index]); index++)
		{
			if (leading[index].IsKind(SyntaxKind.EndOfLineTrivia))
				lineBreaks++;
		}

		// A blank line is the separation already, and no line break means more text shares the line.
		if (lineBreaks != 1)
			return false;

		// A directive or a documentation comment below the header keeps the gap as written.
		return index == leading.Count || IsPlainComment(leading[index]);
	}

	private static bool IsPlainComment(SyntaxTrivia trivia) =>
		trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia && !StanzaTrivia.IsDocumentationComment(trivia);

	/// <summary>Reads the text of a comment without its marks, as IDE0073 does.</summary>
	/// <remarks>
	/// A block that lacks its closing mark counts too, as it does while a file is being edited.
	/// </remarks>
	private static string ReadCommentText(SyntaxTrivia comment)
	{
		string text = comment.ToFullString();

		if (comment.IsKind(SyntaxKind.SingleLineCommentTrivia))
			return text.Substring(2);

		int start = text.IndexOf("/*", StringComparison.Ordinal) + 2;
		int end = text.LastIndexOf("*/", StringComparison.Ordinal);

		return end < start ? text.Substring(start) : text.Substring(start, end - start);
	}

	/// <summary>Whether the header reads as the template, line by line, as IDE0073 compares them.</summary>
	/// <remarks>
	/// Only <c>\r\n</c> and <c>\n</c> split lines, and <c>{fileName}</c> is replaced after the escapes.
	/// </remarks>
	private static bool MatchesTemplate(ImmutableArray<string> headerLines, string template, string fileName)
	{
		string expected = template.Replace("\\r", "\r").Replace("\\n", "\n").Replace("{fileName}", fileName);

		string[] expectedLines = expected.Replace("\r\n", "\n").Split('\n');
		string[] actualLines = [.. headerLines.SelectMany(static line => line.Replace("\r\n", "\n").Split('\n'))];

		return expectedLines.Length == actualLines.Length
			&& expectedLines
				.Zip(actualLines, static (left, right) => string.Equals(left.Trim(), right.Trim(), StringComparison.Ordinal))
				.All(static same => same);
	}

	private readonly record struct FileHeader(SyntaxTrivia Last, ImmutableArray<string> Lines);
}
