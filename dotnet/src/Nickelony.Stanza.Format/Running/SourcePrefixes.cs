using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nickelony.Stanza.Format.Running;

/// <summary>Checks each pair of spellings once per run, so siblings share one directory scan.</summary>
internal sealed class SourcePrefixes
{
	private readonly Dictionary<(string Actual, string Expected), bool> _matches = [];

	/// <summary>Two hard links share a file ID, but replacing one directory entry leaves the other alone.</summary>
	public bool MatchesPrefix(string path, string prefix, string? root = null)
	{
		if (path.StartsWith(prefix, StringComparison.Ordinal))
			return true;

		if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			return false;

		string actual = path[..prefix.Length];
		string expected = prefix;

		if (root is not null)
		{
			actual = Path.Combine(root, actual);
			expected = Path.Combine(root, expected);
		}

		if (!_matches.TryGetValue((actual, expected), out bool matches))
		{
			matches = IsSameEntry(actual, expected);
			_matches.Add((actual, expected), matches);
		}

		return matches;
	}

	private static bool IsSameEntry(string actual, string expected)
	{
		if (SourceIdentity.Find(expected) is not { } identity || SourceIdentity.Find(actual) != identity)
			return false;

		// An alias has one listed spelling at each level. Two entries can differ at a parent alone.
		while (actual != expected && Path.GetDirectoryName(actual) is { } parent)
		{
			string name = Path.GetFileName(actual);

			if (name != Path.GetFileName(expected) && !HasOneSpelling(parent, name))
				return false;

			actual = parent;
			expected = Path.GetDirectoryName(expected)!;
		}

		return true;
	}

	private static bool HasOneSpelling(string directory, string name)
	{
		return Directory
				.EnumerateFileSystemEntries(directory)
				.Count(entry => string.Equals(Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase)) == 1;
	}
}
