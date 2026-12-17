using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Paths;

/// <summary>The working directory of a run, and how a report writes a path.</summary>
internal sealed class MarkupPaths(string workingDirectory)
{
	public string WorkingDirectory { get; } = workingDirectory;

	/// <summary>Writes a path relative to the working directory, or in full when it leaves it.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-command-reference.md#output"/>
	public string GetDisplayPath(string path)
	{
		string relativePath = SlashPath.ToRelative(WorkingDirectory, path);
		string shown = RelativePathScope.LeavesDirectory(relativePath) ? GlobMatcher.Normalize(path) : relativePath;

		return ToolHost.EscapeNonPrintingCharacters(shown);
	}
}
