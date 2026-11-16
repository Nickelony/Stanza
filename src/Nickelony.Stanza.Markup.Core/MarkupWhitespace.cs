namespace Nickelony.Stanza.Markup.Core;

internal static class MarkupWhitespace
{
	/// <summary>
	/// Narrower than .NET's on purpose: a character such as U+00A0, U+0085 or U+2028 is character data, not layout.
	/// </summary>
	public static bool IsXmlWhitespace(char character) => character is ' ' or '\t' or '\r' or '\n';
	public static bool IsBlank(string text) => IsBlank(text, 0, text.Length);

	/// <summary>Whether the text between the offsets holds nothing but XML whitespace.</summary>
	public static bool IsBlank(string text, int start, int end)
	{
		for (int offset = start; offset < end; offset++)
		{
			if (!IsXmlWhitespace(text[offset]))
				return false;
		}

		return true;
	}
}
