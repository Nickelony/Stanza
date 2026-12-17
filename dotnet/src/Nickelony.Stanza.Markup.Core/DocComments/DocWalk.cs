using System.Collections.Generic;

namespace Nickelony.Stanza.Markup.Core.DocComments;

/// <summary>Writes a documentation body as the lines its layout gives it.</summary>
internal static partial class DocWalk
{
	/// <summary>A cap on element depth: the walk recurses, and a stack overflow cannot be caught.</summary>
	public const int MaxElementDepth = 32;

	/// <summary>Returns the laid-out lines, or <see langword="null"/> when the body is left as written.</summary>
	/// <remarks>
	/// A paragraph the walk wraps takes the capital and period the clean-ups ask for, as the next pass judges it alone.
	/// </remarks>
	public static List<string>? Write(IReadOnlyList<DocNode> body, DocLayoutOptions layout, bool markParagraphs, DocCleanupOptions cleanup = default)
	{
		BodyWriter writer = new(layout, markParagraphs, cleanup);

		foreach (DocNode node in body)
		{
			if (!writer.TryWrite(node))
				return null;
		}

		return writer.Finish();
	}

	public static DocContent? ReadParagraphs(DocElement element, int depth)
	{
		// A preserved element keeps its whitespace as content, whether it sets xml:space or inherits it,
		// so the block it stands in is left as written.
		if (element.IsSpacePreserved)
			return null;

		if (depth >= MaxElementDepth)
			return null;

		ParagraphReader reader = new(depth);

		foreach (DocNode node in element.Body)
		{
			if (!reader.TryRead(node))
				return null;
		}

		DocContent? content = reader.Finish();

		if (
			content is { IsProseOnly: true }
			&& DocElementNames.IsParagraphMarker(element.Name)
			&& !CanWriteParagraphs(element.OpenTag, content.Paragraphs)
		)
		{
			return null;
		}

		return content;
	}

	/// <summary>Whether a marker can take the first paragraph's place and leave the rest beside it.</summary>
	private static bool CanWriteParagraphs(string openTag, IReadOnlyList<DocParagraph> paragraphs)
	{
		// The outer tag replaces the first nested one, so only a bare marker may disappear.
		if (paragraphs[0].OpenTag is not (null or "<para>"))
			return false;

		if (paragraphs.Count == 1)
			return true;

		// The tags have collapsed whitespace. A new sibling would lose the language, base or default namespace.
		if (openTag.Contains(" xml:") || openTag.Contains(" xmlns=") || openTag.Contains(" xmlns "))
			return false;

		// Plain text needs no prefix, but a tag moved out of scope could bind to another namespace or none.
		if (openTag.Contains(" xmlns:"))
		{
			for (int index = 1; index < paragraphs.Count; index++)
			{
				DocParagraph paragraph = paragraphs[index];

				if (paragraph.OpenTag is not null || paragraph.Atoms.Exists(static atom => atom.Text.IndexOf('<') >= 0))
					return false;
			}
		}

		return true;
	}

	private static bool TryAddTextLines(List<string> lines, IReadOnlyList<DocAtom> atoms, DocLayoutOptions layout, int depth)
	{
		string indent = layout.GetIndent(depth, text: true);
		DocLayoutOptions textLayout = layout.NarrowBy(layout.GetIndentationColumns(depth, text: true));

		// An element left no columns is not laid out:
		// a block cut into one word per line is worse than the one its author wrote.
		if (textLayout.ContentWidth <= 0)
			return false;

		foreach (string line in DocFill.LayOut(atoms, textLayout))
			lines.Add(indent + line);

		return true;
	}

	private static DocBlock StartProse()
	{
		DocBlock prose = new();
		prose.Paragraphs.Add(new DocParagraph());

		return prose;
	}

	private static void CloseProse(List<DocBlock> blocks, DocBlock prose)
	{
		prose.Paragraphs.RemoveAll(static paragraph => paragraph.Atoms.Count == 0);

		if (prose.Paragraphs.Count > 0)
			blocks.Add(prose);
	}

	private static MarkupSpan? FindBreak(DocText text, int index) => text.Breaks is { } breaks && index < breaks.Count ? breaks[index] : null;

	/// <summary>
	/// An element that holds nothing, a self-closing tag or an open tag and its end tag, stands as the author wrote it.
	/// </summary>
	public static bool IsContentless(DocElement element)
	{
		if (element.IsEmpty)
			return true;

		// A list owns its lines, so an empty one is laid out as a list rather than kept as a pair of tags.
		if (element.IsSpacePreserved || DocElementNames.ListElements.Contains(element.Name))
			return false;

		foreach (DocNode node in element.Body)
		{
			if (node is not DocText text || !MarkupWhitespace.IsBlank(text.Text))
				return false;
		}

		return true;
	}

	private static string GetContentlessTags(DocElement element) => element.IsEmpty ? element.OpenTag : element.OpenTag + element.CloseTag;

	private static List<DocAtom> CloseParagraph(List<DocAtom> atoms)
	{
		if (atoms.Count == 0 || DocTextRules.FindPeriodEnd(atoms[atoms.Count - 1].Text) is not { } end)
			return atoms;

		DocAtom last = atoms[atoms.Count - 1];
		List<DocAtom> closed = [.. atoms];

		closed[closed.Count - 1] = last with { Text = DocTextRules.WritePeriod(last.Text, end) };

		return closed;
	}

	private static List<DocAtom> OpenParagraph(List<DocAtom> atoms, MarkupNameSet keywords)
	{
		if (atoms.Count == 0 || DocTextRules.FindCapital(atoms[0].Text, keywords) is not { } offset)
			return atoms;

		List<DocAtom> capitalized = [.. atoms];

		capitalized[0] = atoms[0] with { Text = DocTextRules.WriteCapital(atoms[0].Text, offset) };

		return capitalized;
	}
}
