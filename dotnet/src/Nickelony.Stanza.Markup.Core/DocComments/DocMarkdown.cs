using System;
using System.Collections.Generic;
using System.Linq;

namespace Nickelony.Stanza.Markup.Core.DocComments;

/// <summary>Finds Markdown whose line breaks carry meaning, which a fill would join into prose.</summary>
internal static class DocMarkdown
{
	private static readonly char[] s_whitespace = [' ', '\t', '\r'];

	/// <summary>What stands for an element in the line it shares with text; no mark reads as this character.</summary>
	private const string ElementMark = "\uFFFC";

	/// <summary>Whether the texts of one body hold a code fence, a table, or two lines of a list.</summary>
	/// <remarks>
	/// One line that opens with a hyphen, a number or a pipe can be wrapped prose, so it takes two of them.
	/// </remarks>
	public static bool HoldsLineStructure(IEnumerable<string> texts, bool opensWithText)
	{
		HashSet<char> openings = [];
		string previous = string.Empty;

		// An element stands between two texts, and before the first one of a body that opens with an element.
		string body = (opensWithText ? string.Empty : ElementMark) + string.Join(ElementMark, texts);

		foreach (string text in body.Split('\n'))
		{
			string line = text.TrimStart(s_whitespace);

			if (OpensAFence(line) || (ReadOpening(line) is { } opening && !openings.Add(opening)) || IsTableHead(previous, line))
				return true;

			previous = line;
		}

		return false;
	}

	/// <summary>Whether the texts of the body, without those of its elements, hold such Markdown.</summary>
	public static bool HoldsLineStructure(IReadOnlyList<DocNode> body) =>
		HoldsLineStructure(body.OfType<DocText>().Select(static text => text.Text), opensWithText: body.Count > 0 && body[0] is DocText);

	/// <summary>
	/// Whether a line that starts with the words would read as Markdown, so a fill may not start one with them.
	/// </summary>
	public static bool OpensALine(string word, string? next) =>
		OpensAFence(word) || ReadOpening(word + " ") is not null || OpensADelimiterRow(word, next ?? string.Empty);

	private static bool OpensAFence(string line) =>
		line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal);

	/// <summary>
	/// Whether the words start the row of hyphens of a table; a dash in prose has no pipe in or after it.
	/// </summary>
	private static bool OpensADelimiterRow(string word, string next) =>
		word.Contains("-") && word.All(static character => character is '-' or ':' or '|') && (word + next.FirstOrDefault()).Contains("|");

	/// <summary>
	/// Whether the line is the row of hyphens under the header of a table, with a cell for each of the header.
	/// </summary>
	private static bool IsTableHead(string header, string line)
	{
		// A line of hyphens without a pipe is an underline or a rule.
		if (!line.Contains("|"))
			return false;

		List<string> cells = ReadCells(line);

		return cells.Count > 0 && cells.TrueForAll(IsDelimiter) && ReadCells(header).Count == cells.Count;
	}

	/// <summary>Reads the cells of a table row, whose outer pipes are optional; an escaped pipe is text.</summary>
	private static List<string> ReadCells(string line)
	{
		string row = line.Trim(s_whitespace);
		List<string> cells = [];
		int start = 0;

		for (int index = 0; index < row.Length; index++)
		{
			if (row[index] == '\\')
			{
				index++;
			}
			else if (row[index] == '|')
			{
				if (index > 0)
					cells.Add(row.Substring(start, index - start));

				start = index + 1;
			}
		}

		if (start < row.Length)
			cells.Add(row.Substring(start));

		return cells;
	}

	/// <summary>Whether the cell holds hyphens alone, with a colon on each side that the column aligns to.</summary>
	private static bool IsDelimiter(string cell)
	{
		string text = cell.Trim(s_whitespace);

		int start = text.StartsWith(":", StringComparison.Ordinal) ? 1 : 0;
		int end = text.EndsWith(":", StringComparison.Ordinal) ? text.Length - 1 : text.Length;

		return start < end && text.Substring(start, end - start).All(static character => character == '-');
	}

	/// <summary>Reads the mark a list or table line opens with; every number reads as one mark.</summary>
	private static char? ReadOpening(string line)
	{
		if (line.Length == 0)
			return null;

		char mark = line[0];

		// Two bars in a row are an operator in prose.
		if (mark == '|')
			return line.Length > 1 && line[1] == '|' ? null : mark;

		int end = 1;

		if (mark is >= '0' and <= '9')
		{
			while (end < line.Length && line[end] is >= '0' and <= '9')
				end++;

			if (end >= line.Length || line[end] is not ('.' or ')'))
				return null;

			mark = '0';
			end++;
		}
		else if (mark is not ('-' or '*' or '+'))
		{
			return null;
		}

		return end < line.Length && line[end] is ' ' or '\t' ? mark : null;
	}
}
