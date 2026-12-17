using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Braces;

/// <summary>Writes a body level with its header one step deeper, with the braces of every body in it.</summary>
internal static class FlatNest
{
	/// <summary>Reads the text from the end of the header to the closing brace of the outermost body.</summary>
	public static string Write(SourceText sourceText, BraceInsertion outermost, StatementSyntax body, string step, string lineEnding, int tabColumns)
	{
		// One change covers the body, so a Fix All cannot add the braces of a nested body beside it.
		SyntaxNode[] nodes = [.. body.DescendantNodesAndSelf(static node => node is not InterpolatedStringExpressionSyntax)];

		List<BraceInsertion> insertions = [outermost, .. FindNested(sourceText, nodes, tabColumns).OrderBy(static nested => nested.OpenPosition)];
		TextSpan[] strings = [.. FindMultiLineStrings(sourceText, nodes)];

		StringBuilder text = new();
		Stack<BraceInsertion> open = new();

		int next = 0;
		int nextString = 0;
		int stringEnd = 0;
		int steps = 0;
		int position = outermost.OpenPosition;

		do
		{
			if (next < insertions.Count && insertions[next].OpenPosition == position)
			{
				BraceInsertion opened = insertions[next++];

				AppendBrace(opened, brace: '{');
				text.Append(lineEnding);

				open.Push(opened);

				steps += opened.StandsDeeper ? 0 : 1;
				position = opened.BodyPosition;
			}

			TextLine line = sourceText.Lines.GetLineFromPosition(position);

			if (position == line.Start)
			{
				for (; nextString < strings.Length && strings[nextString].Start < position; nextString++)
					stringEnd = Math.Max(stringEnd, strings[nextString].End);

				// A blank line takes no indentation, and neither does a line that starts inside a string, as it can be content there.
				if (stringEnd <= position && !StanzaText.IsWhitespaceOnly(sourceText, line.Span))
					AppendSteps();
			}

			int end = Math.Min(line.EndIncludingLineBreak, open.Peek().ClosePosition);

			if (next < insertions.Count)
				end = Math.Min(end, insertions[next].OpenPosition);

			text.Append(sourceText.ToString(TextSpan.FromBounds(position, end)));
			position = end;

			while (open.Count > 0 && open.Peek().ClosePosition == position)
			{
				BraceInsertion closed = open.Pop();

				steps -= closed.StandsDeeper ? 0 : 1;
				AppendBrace(closed, brace: '}');
			}
		} while (open.Count > 0);

		return text.ToString();

		void AppendBrace(BraceInsertion insertion, char brace)
		{
			text.Append(lineEnding);
			AppendSteps();
			text.Append(insertion.Indentation).Append(brace);
		}

		void AppendSteps()
		{
			for (int index = 0; index < steps; index++)
				text.Append(step);
		}
	}

	/// <summary>Finds the braces the rule adds to the statements among the nodes.</summary>
	private static IEnumerable<BraceInsertion> FindNested(SourceText sourceText, SyntaxNode[] nodes, int tabColumns)
	{
		int[] emptyBlocks =
		[
			.. nodes
				.Where(node =>
					StanzaBraces.FindBracePair(node) is { } braces
					&& StanzaEmptyBlocks.CreateCollapse(sourceText, braces.Previous, braces.Next) is not null
				)
				.Select(static node => node.SpanStart),
		];

		foreach (SyntaxNode node in nodes)
		{
			// An empty block can be all that makes the statement multi-line, and then the rule waits for its collapse.
			if (node is not StatementSyntax || HoldsOneOf(emptyBlocks, node.Span))
				continue;

			foreach (BraceTarget target in BraceEdits.FindBodiesToWrap(sourceText, BraceTargets.GetTargets(node), tabColumns))
			{
				if (BraceEdits.FindInsertion(sourceText, headerSpan: target.HeaderSpan, body: target.Body, tabColumns) is { } insertion)
					yield return insertion;
			}
		}
	}

	private static bool HoldsOneOf(int[] positions, TextSpan span)
	{
		int index = Array.BinarySearch(positions, span.Start);

		if (index < 0)
			index = ~index;

		return index < positions.Length && positions[index] < span.End;
	}

	private static IEnumerable<TextSpan> FindMultiLineStrings(SourceText sourceText, SyntaxNode[] nodes)
	{
		return nodes
			.Where(node => node is LiteralExpressionSyntax or InterpolatedStringExpressionSyntax && StanzaSyntax.IsMultiLine(sourceText, node.Span))
			.Select(static node => node.Span);
	}
}
