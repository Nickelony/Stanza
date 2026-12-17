using System;
using System.Linq;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Markup.Configuration;

/// <summary>Reads and judges the value of a key the tool reads from <c>.editorconfig</c>.</summary>
internal static class MarkupKeyCheck
{
	/// <summary>The problem a value has, or <see langword="null"/> when it has none.</summary>
	public static string? FindProblem(string key, string value)
	{
		if (key.StartsWith(OptionKeys.StanzaPrefix, StringComparison.Ordinal) && !OptionKeys.Known.Contains(key))
			return DescribeUnknownKey(key);

		string? problem = OptionValueCheck.FindMarkupProblem(key, value);

		return key == OptionKeys.MarkupProfile && problem is not null ? $"{problem}; the profiles are {MarkupProfiles.Summary}" : problem;
	}

	private static string DescribeUnknownKey(string key)
	{
		const string problem = "not a key this tool reads, so it was ignored";
		return OptionKeySuggestions.FindNearest(key) is { } nearest ? $"{problem}; the nearest known key is '{nearest}'" : problem;
	}
}
