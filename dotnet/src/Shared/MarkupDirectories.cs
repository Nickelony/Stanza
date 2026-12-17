using System;
using System.Collections.Immutable;

namespace Nickelony.Stanza.Shared;

internal static class MarkupDirectories
{
	public static readonly ImmutableHashSet<string> Skipped = ImmutableHashSet.Create(
		StringComparer.OrdinalIgnoreCase,
		".git",
		".hg",
		".svn",
		".vs",
		".idea",
		"bin",
		"obj",
		"node_modules",
		".venv",
		"venv",
		"__pycache__",
		"dist"
	);
}
