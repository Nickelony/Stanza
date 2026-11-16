using System.Text;

namespace Nickelony.Stanza.Markup.Core;

/// <summary>
/// Collapses whitespace and line breaks to single spaces, except inside quoted attribute values, which keep their
/// spaces and tabs and write each line break as one space, as an XML reader reads it.
/// </summary>
internal sealed class MarkupCollapser
{
	private readonly StringBuilder _builder = new();

	private bool _insideTag;
	private bool _pendingSpace;

	private char _quote;
	private char _lastSignificant;
	private char _previous;

	public static string Collapse(string text, int start, int end)
	{
		MarkupCollapser collapser = new();
		collapser.Append(text, start, end);

		return collapser.ToString();
	}

	public static string Collapse(string text) => Collapse(text, 0, text.Length);

	public void Append(string text) => Append(text, 0, text.Length);

	public void Append(string text, int start, int end)
	{
		for (int offset = start; offset < end; offset++)
		{
			char character = text[offset];
			char previous = _previous;

			_previous = character;

			if (character is '\r' or '\n')
			{
				AppendLineBreak(endsPair: character == '\n' && previous == '\r');
				continue;
			}

			if (MarkupWhitespace.IsXmlWhitespace(character))
			{
				if (_quote != '\0')
				{
					_builder.Append(character);
					continue;
				}

				_pendingSpace = _builder.Length > 0;
				continue;
			}

			// A tag broken before its closing bracket, as CSharpier breaks a long start tag, closes with no space before the bracket.
			if (_pendingSpace)
			{
				if (!(_insideTag && _quote == '\0' && character == '>'))
					_builder.Append(' ');

				_pendingSpace = false;
			}

			if (_quote != '\0')
			{
				if (character == _quote)
					_quote = '\0';
			}
			else if (_insideTag && character is '"' or '\'' && _lastSignificant == '=')
			{
				_quote = character;
			}
			else if (character == '<')
			{
				_insideTag = true;
			}
			else if (character == '>')
			{
				_insideTag = false;
			}

			_lastSignificant = character;
			_builder.Append(character);
		}
	}

	/// <summary>Writes a line break as an XML reader reads it, as one space inside a quoted value.</summary>
	/// <param name="endsPair">Whether the break ends a CRLF pair, which a reader reads as one break.</param>
	private void AppendLineBreak(bool endsPair)
	{
		if (_quote == '\0')
			_pendingSpace = _builder.Length > 0;
		else if (!endsPair)
			_builder.Append(' ');
	}

	public override string ToString() => _builder.ToString();
}
