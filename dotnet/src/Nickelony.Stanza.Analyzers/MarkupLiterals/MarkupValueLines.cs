using System;
using System.Collections.Generic;

namespace Nickelony.Stanza.Analyzers.MarkupLiterals;

/// <summary>
/// Maps each line of a markup literal's value to its line in the file, read once for each report pass.
/// </summary>
internal sealed class MarkupValueLines
{
	private readonly string _text;

	/// <summary>For each value line, the file line it starts on and where it starts in the value.</summary>
	private readonly List<(int FileLine, int Start)> _lines = [(0, 0)];

	/// <summary>
	/// Where each extra line break stands in the value, in order, so an offset reads the ones before it by a search.
	/// </summary>
	private readonly List<int> _extraBreaks = [];

	private readonly int _fileLineAtEnd;

	public MarkupValueLines(string text)
	{
		_text = text;

		int line = 0;

		for (int offset = 0; offset < text.Length; offset++)
		{
			char current = text[offset];

			if (current is '\r' or '\n')
			{
				if (current == '\r' && offset + 1 < text.Length && text[offset + 1] == '\n')
					offset++;

				line++;
				_lines.Add((line, offset + 1));
			}
			else if (StanzaText.IsExtraLineBreak(current))
			{
				line++;
				_extraBreaks.Add(offset);
			}
		}

		_fileLineAtEnd = line;
	}

	public int GetFileLineIndex(int lineIndex) => GetFileLineAndOffset(lineIndex, offsetInLine: 0, indentationLength: 0).FileLineIndex;

	/// <summary>
	/// The file line and column of an offset of a value line, which a break inside the line moves down and back to
	/// the indentation.
	/// </summary>
	public (int FileLineIndex, int FileLineOffset) GetFileLineAndOffset(int lineIndex, int offsetInLine, int indentationLength)
	{
		// A line past the value's last stands at its end.
		(int line, int start) = lineIndex < _lines.Count ? _lines[lineIndex] : (_fileLineAtEnd, _text.Length);
		int end = start + Math.Min(Math.Max(offsetInLine, 0), _text.Length - start);

		// The extra breaks between the start of the line and the offset are found by a search, so the cost does not grow with the offset.
		int before = CountExtraBreaksBefore(start);
		int inside = CountExtraBreaksBefore(end) - before;

		if (inside == 0)
			return (line, indentationLength + end - start);

		int lastBreak = _extraBreaks[before + inside - 1];

		return (line + inside, indentationLength + end - lastBreak - 1);
	}

	private int CountExtraBreaksBefore(int offset)
	{
		int index = _extraBreaks.BinarySearch(offset);

		// An offset that holds a break is not before it, so a hit counts the breaks below it.
		return index < 0 ? ~index : index;
	}
}
