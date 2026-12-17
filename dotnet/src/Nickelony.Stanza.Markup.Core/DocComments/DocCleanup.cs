using System;
using System.Collections.Generic;
using System.Text;

namespace Nickelony.Stanza.Markup.Core.DocComments;

/// <summary>Applies the clean-ups to a documentation body, or finds the changes of one against the body.</summary>
internal static class DocCleanup
{
	/// <summary>Cleans the body up, as the tool writes it.</summary>
	public static List<DocNode> Apply(IReadOnlyList<DocNode> body, in DocCleanupOptions cleanup) => Apply(body, cleanup, changes: null);

	/// <summary>Finds the changes of one clean-up, each against the body as written.</summary>
	public static List<MarkupChange> FindChanges(
		IReadOnlyList<DocNode> body,
		DocCleanupKind kind,
		bool spacedSlash = false,
		MarkupNameSet? keywords = null
	)
	{
		DocCleanupOptions cleanup = kind switch
		{
			DocCleanupKind.Padding => DocCleanupOptions.None with { Padding = true },
			DocCleanupKind.Keyword => DocCleanupOptions.None with { Keywords = keywords ?? DocTextRules.DefaultKeywords, SpacedSlash = spacedSlash },
			DocCleanupKind.Capital => DocCleanupOptions.None with { Capital = keywords ?? DocTextRules.DefaultKeywords },
			DocCleanupKind.Period => DocCleanupOptions.None with { Period = true },
			DocCleanupKind.EmptyElement => DocCleanupOptions.None with { EmptyElement = true, SpacedSlash = spacedSlash },
			DocCleanupKind.SlashShape => DocCleanupOptions.None with { SlashShape = true, SpacedSlash = spacedSlash },
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, message: null),
		};

		List<MarkupChange> changes = [];

		// A recorded change must refer to the source as written, so only one clean-up runs.
		_ = Apply(body, cleanup, changes);

		return changes;
	}

	private static List<DocNode> Apply(IReadOnlyList<DocNode> body, in DocCleanupOptions cleanup, List<MarkupChange>? changes)
	{
		List<DocNode> ordered = body as List<DocNode> ?? [.. body];

		if (cleanup.IsNone)
			return ordered;

		// The layout leaves a comment alone when its own text, outside every element, is Markdown such as a list,
		// and then only the shape of its tags may change.
		if (DocMarkdown.HoldsLineStructure(ordered))
			return ApplyToTags(ordered, cleanup, changes);

		if (cleanup.Padding)
			ordered = RemovePadding(ordered, changes);

		if (cleanup.ElementOrder)
			ordered = Reorder(ordered);

		CleanupPass pass = new(Cleanup: cleanup, Changes: changes, KeywordsAreProse: true, Prefix: string.Empty);

		return Transform(body: ordered, pass, depth: 0);
	}

	private static List<DocNode> ApplyToTags(List<DocNode> body, in DocCleanupOptions cleanup, List<MarkupChange>? changes)
	{
		DocCleanupOptions tags = DocCleanupOptions.None with
		{
			EmptyElement = cleanup.EmptyElement,
			SlashShape = cleanup.SlashShape,
			SpacedSlash = cleanup.SpacedSlash,
		};

		return Transform(body, new CleanupPass(Cleanup: tags, Changes: changes, KeywordsAreProse: true, Prefix: string.Empty), depth: 0);
	}

	/// <summary>
	/// An element whose content is not prose leaves the whole body as it is: the body yields no padding.
	/// </summary>
	private static List<DocNode> RemovePadding(List<DocNode> body, List<MarkupChange>? changes) =>
		HoldsOpaqueElement(body, depth: 0) ? body : RemovePadding(body, changes, elementsAreProse: false, depth: 0);

	private static List<DocNode> RemovePadding(List<DocNode> body, List<MarkupChange>? changes, bool elementsAreProse, int depth)
	{
		List<DocNode>? trimmed = null;

		for (int index = 0; index < body.Count; index++)
		{
			DocNode? kept = body[index] switch
			{
				DocText text => TrimPadding(
					text,
					precededByProse: StandsAsProse(body, index - 1, elementsAreProse),
					followedByProse: StandsAsProse(body, index + 1, elementsAreProse),
					changes
				),

				DocElement element => TrimElementPadding(element, changes, depth),
				_ => null,
			};

			if (kept is null)
				continue;

			trimmed ??= [.. body];
			trimmed[index] = kept;
		}

		return trimmed ?? body;
	}

	/// <summary>
	/// Inside an element every element stands as prose, so only the blank lines at its edges are padding.
	/// </summary>
	private static DocElement? TrimElementPadding(DocElement element, List<MarkupChange>? changes, int depth)
	{
		if (element.IsEmpty || element.IsSpacePreserved || depth + 1 >= DocWalk.MaxElementDepth)
			return null;

		// The layout keeps a top-level element with Markdown such as a list as written, and its blank lines with it.
		if (depth == 0 && HoldsKeptElement(element, depth: 0))
			return null;

		List<DocNode> body = [.. element.Body];
		List<DocNode> trimmed = RemovePadding(body, changes, elementsAreProse: true, depth: depth + 1);

		return ReferenceEquals(trimmed, body) ? null : WithBody(element, trimmed);
	}

	private static DocText? TrimPadding(DocText text, bool precededByProse, bool followedByProse, List<MarkupChange>? changes)
	{
		if (DocTextRules.FindPadding(text.Text, precededByProse, followedByProse) is not { } padding)
			return null;

		StringBuilder trimmed = new(text.Text.Length);
		int kept = 0;

		foreach (MarkupSpan span in padding)
		{
			Record(
				changes,
				start: text.FindFileOffset(span.Start, startsSpan: false),
				end: text.FindFileOffset(span.Start + span.Length, startsSpan: false),
				newText: string.Empty
			);

			trimmed.Append(text.Text, kept, span.Start - kept);
			kept = span.Start + span.Length;
		}

		return new DocText(trimmed.Append(text.Text, kept, text.Text.Length - kept).ToString());
	}

	private static bool StandsAsProse(List<DocNode> body, int index, bool elementsAreProse) =>
		index >= 0 && index < body.Count && IsProse(body[index], elementsAreProse);

	private static bool IsProse(DocNode node, bool elementsAreProse)
	{
		return node switch
		{
			DocText text => !MarkupWhitespace.IsBlank(text.Text),
			DocElement element => elementsAreProse || DocElementNames.InlineElements.Contains(element.Name),
			_ => false,
		};
	}

	private static bool HoldsOpaqueElement(IReadOnlyList<DocNode> body, int depth)
	{
		foreach (DocNode node in body)
		{
			if (node is not DocElement element)
				continue;

			if (DocElementNames.HoldsNoProse(element.Name) || element.HoldsOpaqueContent)
				return true;

			if (depth + 1 < DocWalk.MaxElementDepth && HoldsOpaqueElement(element.Body, depth + 1))
				return true;
		}

		return false;
	}

	private static List<DocNode> Reorder(List<DocNode> body) => ReorderRuns(body, DocElementOrder.ElementOrder) ?? body;

	private static List<DocNode>? ReorderRuns(IReadOnlyList<DocNode> body, IReadOnlyList<string> order)
	{
		// Layout whitespace neither joins nor ends a run, so the runs are read over the other nodes alone.
		List<int> places = [];
		List<int> ranks = [];

		for (int index = 0; index < body.Count; index++)
		{
			if (IsLayoutWhitespace(body[index]))
				continue;

			places.Add(index);
			ranks.Add(FindRunRank(body[index], order));
		}

		List<DocNode>? reordered = null;

		foreach (DocMisorderedRun run in DocElementOrder.FindMisorderedRuns(ranks))
		{
			reordered ??= [.. body];

			for (int index = 0; index < run.Arrangement.Length; index++)
				reordered[places[run.Start + index]] = body[places[run.Start + run.Arrangement[index]]];
		}

		return reordered;
	}

	private static int FindRunRank(DocNode node, IReadOnlyList<string> order) =>
		node is DocElement element ? DocElementOrder.FindRank(order, element.Name) : -1;

	private static bool IsLayoutWhitespace(DocNode node) => node is DocText text && MarkupWhitespace.IsBlank(text.Text);

	private static DocElement OrderList(DocElement list, in DocCleanupOptions cleanup, int depth) =>
		cleanup.ListOrder ? OrderListElements(list, depth) : list;

	private static DocElement OrderListElements(DocElement element, int depth)
	{
		if (depth >= DocWalk.MaxElementDepth)
			return element;

		List<DocNode>? body = ReorderRuns(element.Body, DocElementOrder.ListElementOrder);

		for (int index = 0; index < element.Body.Count; index++)
		{
			DocNode node = body is null ? element.Body[index] : body[index];

			if (node is not DocElement { IsEmpty: false } row || !DocElementOrder.IsRow(row.Name))
				continue;

			DocElement ordered = OrderListElements(row, depth + 1);

			if (ReferenceEquals(ordered, row))
				continue;

			body ??= [.. element.Body];
			body[index] = ordered;
		}

		return body is null ? element : WithBody(element, body);
	}

	private static DocElement WithBody(DocElement element, IReadOnlyList<DocNode> body)
	{
		return new(
			name: element.Name,
			openTag: element.OpenTag,
			closeTag: element.CloseTag,
			isEmpty: element.IsEmpty,
			body,
			phrase: DocElement.BuildPhrase(element.OpenTag, body, element.CloseTag),
			isSpacePreserved: element.IsSpacePreserved
		);
	}

	private static List<DocNode> Transform(List<DocNode> body, in CleanupPass pass, int depth)
	{
		List<DocNode> transformed = new(body.Count);

		for (int index = 0; index < body.Count; index++)
		{
			switch (body[index])
			{
				case DocText text:
					DocNode? next = index + 1 < body.Count ? body[index + 1] : null;

					bool startsParagraph =
						index == 0
						|| (
							body[index - 1] is DocElement previous
							&& (DocElementNames.IsParagraphMarker(previous.Name) || DocElementNames.ListElements.Contains(previous.Name))
							&& !DocWalk.IsContentless(previous)
						);

					AddText(body: transformed, text, pass, startsElement: startsParagraph, next);
					break;

				case DocElement element:
					transformed.Add(TransformChild(element, pass, depth));
					break;

				default:
					transformed.Add(body[index]);
					break;
			}
		}

		return transformed;
	}

	private static DocElement TransformChild(DocElement element, in CleanupPass pass, int depth)
	{
		// Only the element order reaches inside a list, and it rewrites the items themselves.
		if (DocElementNames.ListElements.Contains(element.Name))
			return OrderList(element, pass.Cleanup, depth);

		bool rewritesProse = pass.Cleanup.Keywords is not null || pass.Cleanup.Capital is not null || pass.Cleanup.Period;

		// The layout keeps a top-level element that holds a sample, a pointer or Markdown as written, and all its prose stays so too.
		CleanupPass inner =
			depth == 0 && rewritesProse && HoldsKeptElement(element, depth: 0)
				? pass with
				{
					Cleanup = pass.Cleanup with { Keywords = null, Capital = null, Period = false },
				}
				: pass;

		return MarkCodeKeyword(element, inner) ?? TransformElement(element, inner, depth);
	}

	private static bool HoldsKeptElement(DocElement element, int depth)
	{
		if (DocElementNames.IsKeptAsWritten(element.Name) || DocMarkdown.HoldsLineStructure(element.Body))
			return true;

		if (depth >= DocWalk.MaxElementDepth)
			return false;

		foreach (DocNode node in element.Body)
		{
			if (node is DocElement child && HoldsKeptElement(child, depth + 1))
				return true;
		}

		return false;
	}

	/// <summary>Writes a listed keyword that the author set as code as a keyword element.</summary>
	private static DocElement? MarkCodeKeyword(DocElement element, in CleanupPass pass)
	{
		if (
			pass.Cleanup.Keywords is not { } keywords
			|| !pass.KeywordsAreProse
			|| element.IsEmpty
			|| element.Body.Count != 1
			|| element.Body[0] is not DocText { Text: var word }
		)
		{
			return null;
		}

		// The author has marked the word as code, so it needs no phrase; `null` stays as it is written.
		if (word == "null" || !keywords.Contains(word) || element.Name != "c" || element.OpenTag != $"<{GetPrefix(element.OpenTag)}c>")
			return null;

		string markup = DocTextRules.GetKeywordMarkup(word, pass.Cleanup.SpacedSlash, pass.Prefix);

		Record(changes: pass.Changes, start: element.Source?.Start, end: element.Source?.End, newText: markup);

		return BuildSelfClosingElement("see", markup);
	}

	private static void AddText(List<DocNode> body, DocText text, in CleanupPass pass, bool startsElement, DocNode? next)
	{
		if (pass.Cleanup.Keywords is not { } keywords || !pass.KeywordsAreProse)
		{
			body.Add(text);
			return;
		}

		bool followedByKeyword = next is DocElement element && IsKeywordElement(element);
		List<DocKeyword> found = DocTextRules.FindKeywords(text: text.Text, words: keywords, startsElement, followedByKeyword);

		if (found.Count == 0)
		{
			body.Add(text);
			return;
		}

		int copied = 0;

		foreach (DocKeyword keyword in found)
		{
			int end = keyword.Offset + keyword.Word.Length;
			string markup = DocTextRules.GetKeywordMarkup(keyword.Word, pass.Cleanup.SpacedSlash, pass.Prefix);

			Record(
				changes: pass.Changes,
				start: text.FindFileOffset(keyword.Offset, startsSpan: true),
				end: text.FindFileOffset(end, startsSpan: false),
				newText: markup
			);

			if (keyword.Offset > copied)
				body.Add(new DocText(text.Text.Substring(copied, keyword.Offset - copied)));

			body.Add(BuildSelfClosingElement("see", markup));
			copied = end;
		}

		if (copied < text.Text.Length)
			body.Add(new DocText(text.Text.Substring(copied)));
	}

	private static DocElement TransformElement(DocElement element, in CleanupPass pass, int depth)
	{
		// The recursion stops at the cap the callers share, so a nest deeper than any caller admits is left as it is.
		// An element kept as written holds no body to clean up.
		if (depth >= DocWalk.MaxElementDepth || element.VerbatimLines is not null)
			return element;

		if (element.IsEmpty)
			return ShapeEmptyElement(element, pass);

		bool inline = DocElementNames.InlineElements.Contains(element.Name);
		bool opaque = DocElementNames.OpaqueElements.Contains(element.Name);

		// Content that is not prose, or that keeps its whitespace, stays as written, and only the element's own shape may change.
		bool untouched = opaque || element.IsSpacePreserved;

		// An inline element wraps the text around it and an opaque one carries data rather than prose,
		// so neither takes the capital, the period or the keyword clean-up.
		bool carriesProse = !inline && !opaque;
		bool keywordsInside = carriesProse && (pass.KeywordsAreProse || DocElementNames.IsParagraphMarker(element.Name));

		List<DocNode> body = [.. element.Body];

		if (!untouched)
		{
			// Marking a keyword can change the first word or leave a keyword element at the end.
			body = Transform(body, pass with { KeywordsAreProse = keywordsInside, Prefix = GetPrefix(element.OpenTag) }, depth: depth + 1);

			if (carriesProse && pass.Cleanup.Period)
				AddPeriod(body, pass.Changes);

			if (carriesProse && pass.Cleanup.Capital is { } keywords)
				AddCapital(body, keywords, pass.Changes);
		}

		// The whitespace of an element that keeps it is content, so only an element with no text at all shortens.
		if (pass.Cleanup.EmptyElement && (untouched ? HoldsNoText(body) : HoldsNothing(body)))
		{
			string tag = DocTextRules.BuildSelfClosingTag(element.OpenTag, pass.Cleanup.SpacedSlash);

			Record(changes: pass.Changes, start: element.Source?.Start, end: element.Source?.End, newText: tag);

			return BuildSelfClosingElement(element.Name, tag);
		}

		if (untouched)
			return element;

		return new DocElement(
			name: element.Name,
			openTag: element.OpenTag,
			closeTag: element.CloseTag,
			isEmpty: false,
			body,
			phrase: DocElement.BuildPhrase(element.OpenTag, body, element.CloseTag),
			isSpacePreserved: element.IsSpacePreserved
		)
		{
			Source = element.Source,
		};
	}

	/// <summary>Shapes the slash of an empty element, the one clean-up that reaches it.</summary>
	private static DocElement ShapeEmptyElement(DocElement element, in CleanupPass pass)
	{
		DocCleanupOptions cleanup = pass.Cleanup;

		if (!cleanup.SlashShape)
			return element;

		// A reader that kept the gap as written lets the clean-up change the gap alone, where the collapsed tag cannot say where it stood.
		if (element.SlashGap is { } gap && element.Source is { } source)
		{
			if (DocTextRules.ResolveSlashGap(gap, cleanup.SpacedSlash) is { } wanted)
				Record(changes: pass.Changes, start: source.End - 2 - gap.Length, end: source.End - 2, newText: wanted);

			return element;
		}

		string shaped = DocTextRules.ShapeSlash(element.OpenTag, cleanup.SpacedSlash);
		return string.Equals(shaped, element.OpenTag, StringComparison.Ordinal) ? element : BuildSelfClosingElement(element.Name, shaped);
	}

	/// <summary>The namespace prefix of a tag, with its colon, or nothing for a tag without one.</summary>
	private static string GetPrefix(string tag)
	{
		int end = 1;

		while (end < tag.Length && !MarkupWhitespace.IsXmlWhitespace(tag[end]) && tag[end] is not ('>' or '/'))
			end++;

		int colon = tag.LastIndexOf(':', end - 1, end - 1);

		return colon < 0 ? string.Empty : tag.Substring(1, colon);
	}

	private static DocElement BuildSelfClosingElement(string name, string tag) =>
		new(name, openTag: tag, closeTag: null, isEmpty: true, body: NoChildren, phrase: tag);

	private static bool HoldsNoText(IReadOnlyList<DocNode> body)
	{
		foreach (DocNode node in body)
		{
			if (node is not DocText { Text.Length: 0 })
				return false;
		}

		return true;
	}

	private static bool HoldsNothing(IReadOnlyList<DocNode> body)
	{
		foreach (DocNode node in body)
		{
			if (node is not DocText text || !MarkupWhitespace.IsBlank(text.Text))
				return false;
		}

		return true;
	}

	private static void AddPeriod(List<DocNode> body, List<MarkupChange>? changes)
	{
		for (int index = body.Count - 1; index >= 0; index--)
		{
			switch (body[index])
			{
				case DocText text when DocTextRules.ScanTextEnd(text.Text, out _) == DocTextEnd.Blank:
					continue;

				// A text that ends on a mark takes no period, however a word stands before it.
				case DocText text when DocTextRules.FindPeriodEnd(text.Text) is { } end:
					int? fileOffset = text.FindFileOffset(end, startsSpan: false);

					Record(changes, start: fileOffset, end: fileOffset, newText: ".");

					body[index] = new DocText(DocTextRules.WritePeriod(text.Text, end), text.Breaks);
					return;

				// A keyword element stands for the last word, so the period follows it, and so does one the short-tag clean-up would close.
				case DocElement element when IsKeywordElement(element):
					Record(changes, start: element.Source?.End, end: element.Source?.End, newText: ".");

					body.Insert(index + 1, new DocText("."));
					return;

				default:
					return;
			}
		}
	}

	private static void AddCapital(List<DocNode> body, MarkupNameSet keywords, List<MarkupChange>? changes)
	{
		for (int index = 0; index < body.Count; index++)
		{
			switch (body[index])
			{
				case DocText text when MarkupWhitespace.IsBlank(text.Text):
					continue;

				// The capital replaces one letter, so the text keeps its length and the file spans it was read from.
				case DocText text when DocTextRules.FindCapital(text.Text, keywords) is { } offset:
					int? fileOffset = text.FindFileOffset(offset, startsSpan: true);

					Record(changes, start: fileOffset, end: fileOffset + 1, newText: DocTextRules.ToCapital(text.Text[offset]));

					body[index] = new DocText(DocTextRules.WriteCapital(text.Text, offset), text.Breaks) { Pieces = text.Pieces };
					return;

				// A text that opens on an element keeps its start, since the first word belongs to that element.
				default:
					return;
			}
		}
	}

	/// <summary>Whether the element represents a keyword, including one the short-tag clean-up would close.</summary>
	private static bool IsKeywordElement(DocElement element)
	{
		if (element.Name != "see")
			return false;

		string tag =
			!element.IsEmpty && HoldsNothing(element.Body) ? DocTextRules.BuildSelfClosingTag(element.OpenTag, spaced: false) : element.Phrase;

		return DocTextRules.EndsOnKeywordElement(tag, tag.Length);
	}

	private static void Record(List<MarkupChange>? changes, int? start, int? end, string newText)
	{
		if (changes is not null && start is { } from && end is { } to && to >= from)
			changes.Add(new MarkupChange(new MarkupSpan(from, to - from), newText));
	}

	private static IReadOnlyList<DocNode> NoChildren => [];

	/// <summary>What a pass carries down a body: the clean-ups, the recorded changes and how it reads text.</summary>
	private readonly record struct CleanupPass(DocCleanupOptions Cleanup, List<MarkupChange>? Changes, bool KeywordsAreProse, string Prefix);
}
