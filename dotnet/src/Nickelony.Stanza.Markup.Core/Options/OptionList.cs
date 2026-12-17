using System;
using System.Collections.Generic;
using System.Linq;

namespace Nickelony.Stanza.Markup.Core.Options;

internal static class OptionList
{
	/// <summary>
	/// Only a whole value clears the list, so a trailing comma can name an element such as <c>None</c>.
	/// </summary>
	public static bool IsNone(string value) => string.Equals(value.Trim(), "none", StringComparison.OrdinalIgnoreCase);

	public static IEnumerable<string> Read(string key, string value)
	{
		if (IsNone(value))
			yield break;

		char[] separators = key == OptionKeys.FormatReportOnly ? s_idSeparators : s_separators;

		foreach (string entry in value.Split(separators, StringSplitOptions.RemoveEmptyEntries))
		{
			string item = key == OptionKeys.FormatReportOnly ? entry : entry.Trim();

			if (item.Length > 0)
				yield return item;
		}
	}

	public static string? FindInvalidId(IEnumerable<string> entries) => entries.FirstOrDefault(static entry => !IsDiagnosticId(entry));

	/// <summary>An ID starts with a letter, allows letters and underscores, and ends with digits.</summary>
	private static bool IsDiagnosticId(string entry)
	{
		int offset = 0;

		while (offset < entry.Length && (entry[offset] is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') || (offset > 0 && entry[offset] == '_')))
			offset++;

		if (offset == 0 || offset == entry.Length)
			return false;

		for (; offset < entry.Length; offset++)
		{
			if (entry[offset] is < '0' or > '9')
				return false;
		}

		return true;
	}

	private static readonly char[] s_separators = [','];
	private static readonly char[] s_idSeparators = [',', ' ', '\t'];
}
