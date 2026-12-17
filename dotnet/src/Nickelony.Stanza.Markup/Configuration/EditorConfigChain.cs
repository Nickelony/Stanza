using System;
using System.Collections.Generic;
using System.IO;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Configuration;

/// <summary>The sections that may reach a file, nearest last, evaluated into the values that apply to it.</summary>
/// <param name="sections">The sections of the chain, the outermost file's first.</param>
/// <param name="reportTimeout">Told of a section the first time its header runs out of time.</param>
internal sealed class EditorConfigChain(IReadOnlyList<EditorConfigSection> sections, Action<EditorConfigSection>? reportTimeout = null)
{
	private const string UnsetValue = "unset";

	public IReadOnlyDictionary<string, string> Evaluate(string filePath)
	{
		Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

		string? directory = null;
		string relativePath = string.Empty;

		foreach (EditorConfigSection section in sections)
		{
			// The sections of one file are neighbors, so the path is made relative to each directory once.
			if (!string.Equals(section.Directory, directory, StringComparison.Ordinal))
			{
				directory = section.Directory;
				relativePath = Path.GetRelativePath(directory, filePath);
			}

			// A glob is read against the directory of the .editorconfig that holds the section, and a path that leaves it never matches.
			if (RelativePathScope.LeavesDirectory(relativePath))
				continue;

			// A header that once ran out of time in a file reaches no path from then on, and that file reports it once.
			if (section.Timeout.HasTimedOut)
				continue;

			if (!SectionGlob.IsMatch(section.Glob, relativePath, out bool timedOut))
			{
				if (timedOut && section.Timeout.MarkTimedOut())
					reportTimeout?.Invoke(section);

				continue;
			}

			foreach (KeyValuePair<string, string> pair in section.Values)
			{
				if (IsUnset(pair.Value))
					values.Remove(pair.Key);
				else
					values[pair.Key] = pair.Value;
			}
		}

		return values;
	}

	public static bool IsUnset(string value) => string.Equals(value, UnsetValue, StringComparison.OrdinalIgnoreCase);
}
