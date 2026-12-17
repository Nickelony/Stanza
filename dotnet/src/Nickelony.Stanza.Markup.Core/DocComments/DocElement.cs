using System.Collections.Generic;
using System.Text;

namespace Nickelony.Stanza.Markup.Core.DocComments;

/// <summary>An element of a documentation body, with its tags, its body and its collapsed text.</summary>
/// <remarks>
/// The constructor takes one parameter for each part the walk reads, since the one job is to hold them together.
/// </remarks>
internal sealed class DocElement(
	string name,
	string openTag,
	string? closeTag,
	bool isEmpty,
	IReadOnlyList<DocNode> body,
	string phrase,
	bool isSpacePreserved = false
) : DocNode
{
	/// <summary>The name without its namespace prefix.</summary>
	public string Name { get; } = name;
	public string OpenTag { get; } = openTag;
	public string? CloseTag { get; } = closeTag;
	public bool IsEmpty { get; } = isEmpty;
	public IReadOnlyList<DocNode> Body { get; } = body;
	public string Phrase { get; } = phrase;
	public bool IsSpacePreserved { get; } = isSpacePreserved;

	/// <summary>The whitespace before the slash of a self-closing tag, as written, when the reader knows it.</summary>
	public string? SlashGap { get; init; }

	/// <summary>The lines of an element kept as written, or <see langword="null"/> for one laid out.</summary>
	public IReadOnlyList<string>? VerbatimLines { get; init; }

	/// <summary>Whether an element kept as written holds one whose content is no prose, such as a sample.</summary>
	public bool HoldsOpaqueContent { get; init; }

	/// <summary>
	/// The tags and child phrases already have their layout, so only the text between them needs one.
	/// </summary>
	public static string BuildPhrase(string openTag, IReadOnlyList<DocNode> body, string? closeTag)
	{
		StringBuilder phrase = new(openTag);

		foreach (DocNode node in body)
		{
			if (node is DocText text)
				AppendText(phrase, text.Text);
			else if (node is DocElement element)
				phrase.Append(element.Phrase);
		}

		return phrase.Append(closeTag).ToString();
	}

	private static void AppendText(StringBuilder phrase, string text)
	{
		bool[]? within = text.IndexOf('`') >= 0 ? DocWordReader.MarkSpanCharacters(text) : null;

		for (int offset = 0; offset < text.Length; offset++)
		{
			if (!MarkupWhitespace.IsXmlWhitespace(text[offset]))
			{
				phrase.Append(text[offset]);
				continue;
			}

			int start = offset;
			bool hasBreak = false;

			while (offset < text.Length && MarkupWhitespace.IsXmlWhitespace(text[offset]))
			{
				hasBreak |= text[offset] is '\r' or '\n';
				offset++;
			}

			if (!hasBreak && within is not null && within[start])
				phrase.Append(text, start, offset - start);
			else
				phrase.Append(' ');

			offset--;
		}
	}
}
