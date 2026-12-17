using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Xml;

namespace Nickelony.Stanza.Markup.Formatting;

/// <summary>Rewrites the body of each member element with the documentation layout.</summary>
internal static class MarkupReprint
{
	/// <summary>Collects the bodies in document order, as the walk visits the elements.</summary>
	public static List<MarkupReprintedBody> Collect(
		MarkupElement? root,
		MarkupSourceText sourceText,
		DocLayoutOptions reprintLayout,
		DocCleanupOptions cleanup = default,
		bool skipsPropertyElements = false,
		CancellationToken cancellationToken = default
	)
	{
		List<MarkupReprintedBody> bodies = [];

		if (root is null)
			return bodies;

		// A DTD can supply attributes absent from the tags, even through a parameter entity.
		// A new paragraph could gain a namespace binding or lose one the original supplied.
		ReadOnlySpan<char> prolog = sourceText.Text.AsSpan(0, root.OpenTagStart);

		if (
			prolog.Contains("<!DOCTYPE", StringComparison.Ordinal)
			&& (
				prolog.Contains("<!ATTLIST", StringComparison.Ordinal)
				|| (prolog.Contains("<!ENTITY", StringComparison.Ordinal) && prolog.Contains('%'))
			)
		)
		{
			return bodies;
		}

		Stack<(MarkupElement Element, bool InsideMember)> pending = new();

		pending.Push((root, InsideMember: false));

		while (pending.Count > 0)
		{
			cancellationToken.ThrowIfCancellationRequested();

			(MarkupElement element, bool insideMember) = pending.Pop();

			if (skipsPropertyElements && element.IsPropertyElement)
				continue;

			if (BuildReprintedBody(element, sourceText, reprintLayout, cleanup, skipsPropertyElements) is { } body)
			{
				bodies.Add(body);
				continue;
			}

			// A declined member still protects each direct child holding a sample or pointer.
			// Once a branch is clear, nested members need no second search through it.
			bool checksChildren = !insideMember && DocElementNames.IsMember(element.Name);

			for (int index = element.ChildElements.Count - 1; index >= 0; index--)
			{
				MarkupElement child = element.ChildElements[index];

				if (checksChildren && HoldsKeptElement(child, skipsPropertyElements, cancellationToken))
					continue;

				pending.Push((child, insideMember || checksChildren));
			}
		}

		return bodies;
	}

	/// <summary>A sample can sit beyond the layout depth limit, so the search for one uses a stack.</summary>
	private static bool HoldsKeptElement(MarkupElement root, bool skipsPropertyElements, CancellationToken cancellationToken)
	{
		if (root.ChildElements.Count == 0)
			return IsKeptAsWritten(root);

		Stack<MarkupElement> pending = new();
		pending.Push(root);

		while (pending.Count > 0)
		{
			cancellationToken.ThrowIfCancellationRequested();

			MarkupElement element = pending.Pop();

			if (skipsPropertyElements && element.IsPropertyElement)
				continue;

			if (IsKeptAsWritten(element))
				return true;

			foreach (MarkupElement child in element.ChildElements)
				pending.Push(child);
		}

		return false;
	}

	private static bool IsKeptAsWritten(MarkupElement element) => DocElementNames.IsKeptAsWritten(element.LocalName) || HoldsLineStructure(element);

	/// <summary>Whether the text of the element is Markdown whose line breaks carry meaning.</summary>
	private static bool HoldsLineStructure(MarkupElement element)
	{
		return DocMarkdown.HoldsLineStructure(
			element.Body.OfType<MarkupText>().Select(static text => text.Text),
			opensWithText: element.Body.Count > 0 && element.Body[0] is MarkupText
		);
	}

	private static MarkupReprintedBody? BuildReprintedBody(
		MarkupElement element,
		MarkupSourceText sourceText,
		DocLayoutOptions reprintLayout,
		DocCleanupOptions cleanup,
		bool skipsPropertyElements
	)
	{
		// A member body that is not block-shaped, or that holds something the engine cannot read,
		// is left as written.
		if (!DocElementNames.IsMember(element.Name) || element.IsEmpty || element.CloseTagStart < element.OpenTagEnd || element.IsSpacePreserved)
			return null;

		// The parser gives an element its source text when it opens it, so an element with an end tag always has one.
		Debug.Assert(element.SourceText is not null, "An element with an end tag has no source text.");

		string source = sourceText.Text;

		int start = element.OpenTagEnd;
		int end = element.CloseTagStart;

		// The walk judges each member inside one it leaves as written, so no check copies the body,
		// and the checks that read all of it run once its elements are read, which stops within the depth bound.
		// Otherwise a nest of members would cost the square of its depth.
		if (!TryReadShape(sourceText, start, end, out string baseIndent, out string memberIndent))
			return null;

		// The member itself stands at depth 0, so its children stand at depth 1.
		if (BuildMemberBody(element.Body, baseIndent, skipsPropertyElements) is not { } body)
			return null;

		// A bare carriage return is a line break the shape does not see, so a body that holds one is left as written.
		// So is a body holding `&`, CDATA, a comment or a processing instruction.
		// The reader expands a character reference and resolves a CDATA section,
		// so the check reads the raw text, where the source still shows them.
		if (HoldsBareCarriageReturn(source, start, end) || HoldsUnreadableText(source, start, end))
			return null;

		if (HoldsLineStructure(element))
			return null;

		DocLayoutOptions layout = reprintLayout.NarrowBy(TextColumns.GetColumns(baseIndent, reprintLayout.TabColumns));

		// The body begins on the line its start tag closes on, which a tag broken across lines leaves apart from the one it opens on.
		string lineEnding = sourceText.GetLineEnding(sourceText.GetLineFromOffset(start).LineIndex);
		MemberBodyShape shape = new(BaseIndent: baseIndent, LineEnding: lineEnding, MemberIndent: memberIndent);

		return Write(body, layout, cleanup, shape) is { } written
			? new MarkupReprintedBody(Span: new MarkupSpan(start, end - start), Text: written, LineIndex: element.StartLineIndex)
			: null;
	}

	private static bool HoldsUnreadableText(string source, int start, int end)
	{
		int length = end - start;

		return source.IndexOf('&', start, length) >= 0
			|| source.IndexOf(value: "<![CDATA[", startIndex: start, count: length, comparisonType: StringComparison.Ordinal) >= 0
			|| source.IndexOf(value: "<!--", startIndex: start, count: length, comparisonType: StringComparison.Ordinal) >= 0
			|| source.IndexOf(value: "<?", startIndex: start, count: length, comparisonType: StringComparison.Ordinal) >= 0;
	}

	/// <summary>
	/// Reads the indentation of the body between the offsets, or fails when the body is not block-shaped.
	/// </summary>
	private static bool TryReadShape(MarkupSourceText sourceText, int start, int end, out string baseIndent, out string memberIndent)
	{
		baseIndent = string.Empty;
		memberIndent = string.Empty;

		// The line table finds a body on one line without reading it.
		if (sourceText.GetLineFromOffset(start).LineIndex == sourceText.GetLineFromOffset(end).LineIndex)
			return false;

		string source = sourceText.Text;
		int firstBreak = source.IndexOf('\n', start, end - start);

		if (firstBreak < 0)
			return false;

		int lastBreak = source.LastIndexOf('\n', end - 1, end - start);

		// The member's opening line holds nothing but the layout that follows its tag,
		// and its closing line holds the indentation its end tag stands at.
		if (!MarkupWhitespace.IsBlank(source, start, firstBreak) || !MarkupWhitespace.IsBlank(source, lastBreak + 1, end))
			return false;

		memberIndent = source[(lastBreak + 1)..end];

		// Each line between the two breaks ends at a break, the last of them at the last break.
		for (int lineStart = firstBreak + 1; lineStart <= lastBreak; )
		{
			int lineEnd = source.IndexOf('\n', lineStart, lastBreak + 1 - lineStart);

			if (MarkupWhitespace.IsBlank(source, lineStart, lineEnd))
			{
				lineStart = lineEnd + 1;
				continue;
			}

			// The indentation is the spaces and tabs before the text; a CRLF break leaves its carriage return at the line's end.
			int offset = lineStart;

			while (offset < lineEnd && source[offset] is ' ' or '\t')
				offset++;

			baseIndent = source[lineStart..offset];

			return true;
		}

		return false;
	}

	private static bool HoldsBareCarriageReturn(string source, int start, int end)
	{
		for (int offset = source.IndexOf('\r', start, end - start); offset >= 0; offset = source.IndexOf('\r', offset + 1, end - (offset + 1)))
		{
			if (offset + 1 >= end || source[offset + 1] != '\n')
				return true;
		}

		return false;
	}

	private static string? Write(List<DocNode> body, DocLayoutOptions layout, DocCleanupOptions cleanup, MemberBodyShape shape)
	{
		// The clean-ups rewrite the body the walk lays out rather than the lines it writes,
		// so a sentence that gains a period is filled into the width the way any other is.
		body = DocCleanup.Apply(body, cleanup);

		if (DocWalk.Write(body, layout, markParagraphs: true, cleanup) is not { } lines)
			return null;

		StringBuilder builder = new();

		foreach (string line in lines)
		{
			builder.Append(shape.LineEnding);

			if (line.Length > 0)
				builder.Append(shape.BaseIndent);

			builder.Append(line);
		}

		builder.Append(shape.LineEnding).Append(shape.MemberIndent);

		return builder.ToString();
	}

	/// <summary>Reads the nodes of a member, keeping an element that holds a sample or a pointer as written.</summary>
	private static List<DocNode>? BuildMemberBody(IReadOnlyList<IMarkupBodyNode> nodes, string baseIndent, bool skipsPropertyElements)
	{
		List<DocNode> body = [];

		foreach (IMarkupBodyNode node in nodes)
		{
			DocNode? built;

			if (node is MarkupElement element)
			{
				if (!TryReadSubtree(element, depth: 1, skipsPropertyElements, out bool kept))
					return null;

				built = kept ? BuildKeptElement(element, baseIndent) : BuildElement(element, depth: 1);
			}
			else
			{
				built = BuildNode(node, depth: 1);
			}

			if (built is null)
				return null;

			body.Add(built);
		}

		return body;
	}

	/// <summary>
	/// Even a subtree copied as written must respect the depth limit and the elements the profile skips.
	/// </summary>
	private static bool TryReadSubtree(MarkupElement element, int depth, bool skipsPropertyElements, out bool kept)
	{
		kept = false;

		if (depth >= DocWalk.MaxElementDepth || element.IsSpacePreserved || (skipsPropertyElements && element.IsPropertyElement))
			return false;

		kept = IsKeptAsWritten(element);

		foreach (MarkupElement child in element.ChildElements)
		{
			if (!TryReadSubtree(element: child, depth: depth + 1, skipsPropertyElements, kept: out bool childKept))
				return false;

			kept |= childKept;
		}

		return true;
	}

	/// <summary>Reads an element as its lines only if the writer can reproduce each one.</summary>
	private static DocElement? BuildKeptElement(MarkupElement element, string baseIndent)
	{
		if (element.SourceText is not { } sourceText)
			return null;

		string source = sourceText.Text;

		int start = element.OpenTagStart;
		int end = element.IsEmpty ? element.OpenTagEnd : element.CloseTagEnd;

		// The first line keeps the indentation before the element, unless other text stands there too.
		int lineStart = start;

		while (lineStart > 0 && source[lineStart - 1] != '\n' && MarkupWhitespace.IsXmlWhitespace(source[lineStart - 1]))
			lineStart--;

		if (lineStart == 0 || source[lineStart - 1] == '\n')
		{
			if (
				start - lineStart < baseIndent.Length
				|| string.CompareOrdinal(strA: source, indexA: lineStart, strB: baseIndent, indexB: 0, length: baseIndent.Length) != 0
			)
			{
				return null;
			}

			start = lineStart + baseIndent.Length;
		}

		for (int index = element.StartLineIndex + 1; index <= element.EndLineIndex; index++)
		{
			MarkupLine line = sourceText.GetLine(index);

			if (
				!MarkupWhitespace.IsBlank(source, line.Start, line.End)
				&& string.CompareOrdinal(strA: source, indexA: line.Start, strB: baseIndent, indexB: 0, length: baseIndent.Length) != 0
			)
			{
				return null;
			}
		}

		string name = element.LocalName;

		return new DocElement(
			name,
			openTag: element.OpenTag,
			closeTag: element.CloseTag,
			isEmpty: element.IsEmpty,
			body: [],
			phrase: GetElementText(element, depth: 0)
		)
		{
			// Emit the whole block at once so the writer adds indentation only to its first line.
			// The other lines keep their exact whitespace and line endings.
			VerbatimLines = [source[start..end]],
			HoldsOpaqueContent = HoldsOpaqueContent(element),
		};
	}

	/// <summary>
	/// Whether the content of the element or of one inside it is no prose, within the depth already checked.
	/// </summary>
	private static bool HoldsOpaqueContent(MarkupElement element) =>
		DocElementNames.HoldsNoProse(element.LocalName) || element.ChildElements.Any(HoldsOpaqueContent);

	private static List<DocNode>? BuildBody(IReadOnlyList<IMarkupBodyNode> nodes, int depth)
	{
		List<DocNode> body = [];

		foreach (IMarkupBodyNode node in nodes)
		{
			if (BuildNode(node, depth) is not { } built)
				return null;

			body.Add(built);
		}

		return body;
	}

	private static DocNode? BuildNode(IMarkupBodyNode node, int depth)
	{
		return node switch
		{
			MarkupText text => new DocText(text.Text),
			MarkupElement element => BuildElement(element, depth),
			_ => null,
		};
	}

	public static DocElement? BuildElement(MarkupElement element, int depth)
	{
		if (depth >= DocWalk.MaxElementDepth)
			return null;

		string name = element.LocalName;

		// An element the engine may not re-wrap leaves the whole body as written.
		if (
			DocElementNames.IsUnreadable(name)
			|| DocElementNames.TakesContentFromElsewhere(name)
			|| element.IsSpacePreserved
			|| BuildBody(element.Body, depth: depth + 1) is not { } body
		)
		{
			return null;
		}

		string openTag = element.OpenTag;
		string? closeTag = element.CloseTag;
		bool isEmpty = element.IsEmpty;
		string phrase = DocElement.BuildPhrase(openTag, body, closeTag);

		return new DocElement(name, openTag, closeTag, isEmpty, body, phrase);
	}

	public static string GetElementText(MarkupElement element, int depth)
	{
		MarkupCollapser collapser = new();

		AppendElementText(collapser, element, depth);

		return collapser.ToString();
	}

	private static void AppendElementText(MarkupCollapser collapser, MarkupElement element, int depth)
	{
		if (depth >= DocWalk.MaxElementDepth)
			return;

		collapser.Append(element.OpenTag);

		if (element.IsEmpty)
			return;

		foreach (IMarkupBodyNode node in element.Body)
		{
			if (node is MarkupText text)
			{
				collapser.Append(text.Text);
				continue;
			}

			if (node is MarkupElement child)
				AppendElementText(collapser, child, depth + 1);
		}

		collapser.Append(element.CloseTag ?? string.Empty);
	}

	private readonly record struct MemberBodyShape(string BaseIndent, string LineEnding, string MemberIndent);
}
