using System;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>A rule whose layout CSharpier undoes, always or only while an option reads a value.</summary>
internal sealed record CSharpierUndoneRule(string Id, string? OptionKey = null, string? Value = null)
{
	/// <summary>
	/// Whether CSharpier undoes the rule under the option values that <paramref name="read"/> resolves.
	/// </summary>
	public bool IsUndone(Func<string, string?> read) =>
		OptionKey is null || string.Equals(read(OptionKey), Value, StringComparison.OrdinalIgnoreCase);
}
