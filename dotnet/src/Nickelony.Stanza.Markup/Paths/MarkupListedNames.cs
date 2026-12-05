using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Paths;

/// <summary>The names one directory lists, which give a name the case it is stored in.</summary>
internal sealed class MarkupListedNames
{
	private readonly HashSet<string> _exact;

	/// <summary>Each name by its letters in any case, or <see langword="null"/> where two names share them.</summary>
	private readonly Dictionary<string, string?> _folded = new(StringComparer.OrdinalIgnoreCase);

	public MarkupListedNames(IEnumerable<string> names)
	{
		_exact = new HashSet<string>(names, StringComparer.Ordinal);

		foreach (string name in _exact)
			_folded[name] = _folded.ContainsKey(name) ? null : name;
	}

	/// <summary>A directory that cannot be listed lists no name, so each name keeps its own spelling.</summary>
	public static MarkupListedNames Read(string directory)
	{
		try
		{
			return new MarkupListedNames(Directory.EnumerateFileSystemEntries(directory).Select(static entry => Path.GetFileName(entry)));
		}
		catch (Exception exception) when (FileFailures.IsFileFailure(exception))
		{
			return new MarkupListedNames([]);
		}
	}

	/// <summary>Gives the listed name the name spells, in any case, or the name itself.</summary>
	/// <remarks>
	/// A name listed as written is itself, and one that matches two listed names in another case names neither.
	/// </remarks>
	public string ToListedName(string name) =>
		_exact.Contains(name) || !_folded.TryGetValue(name, out string? listed) || listed is null ? name : listed;
}
