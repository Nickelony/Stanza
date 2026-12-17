using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Paths;

/// <summary>Resolves the links, short names and case of a path, so two spellings of one file give one path.</summary>
/// <remarks>
/// A name takes the case its directory lists, so two names that differ in case alone stay two files where it has both.
/// </remarks>
internal sealed class MarkupRealPaths
{
	/// <summary>Each directory resolves once for all its files, not once for each file.</summary>
	/// <remarks>
	/// A spelling is its own key, as another case of it can name another directory.
	/// </remarks>
	private readonly Dictionary<string, string> _directories = new(StringComparer.Ordinal);

	/// <summary>The names each resolved directory lists, read once for all its files.</summary>
	private readonly Dictionary<string, MarkupListedNames> _listings = new(StringComparer.Ordinal);

	public string GetRealPath(string filePath)
	{
		string? directory = Path.GetDirectoryName(filePath);
		return directory is null ? filePath : ResolveEntry(GetRealDirectory(directory), Path.GetFileName(filePath));
	}

	/// <summary>Section headers match each name as listed, including the name of a link in the path.</summary>
	public string GetListedPath(string path)
	{
		string? parent = Path.GetDirectoryName(path);
		return parent is null ? ResolveRoot(path) : ResolveEntry(GetListedPath(parent), Path.GetFileName(path));
	}

	private string GetRealDirectory(string directory)
	{
		if (_directories.TryGetValue(directory, out string? cached))
			return cached;

		string? parent = Path.GetDirectoryName(directory);
		string resolved = parent is null ? ResolveRoot(directory) : ResolveEntry(GetRealDirectory(parent), Path.GetFileName(directory));

		if (FindLinkTarget(resolved) is { } target)
			resolved = target;

		_directories.Add(directory, resolved);

		return resolved;
	}

	/// <summary>
	/// Spells an entry of a resolved directory with its long name, in the case the directory lists it.
	/// </summary>
	private string ResolveEntry(string directory, string name)
	{
		string longName = Path.GetFileName(ResolveShortName(Path.Combine(directory, name)));

		if (!_listings.TryGetValue(directory, out MarkupListedNames? listing))
			_listings.Add(directory, listing = MarkupListedNames.Read(directory));

		return Path.Combine(directory, listing.ToListedName(longName));
	}

	/// <summary>A Windows volume or share root ignores case, and a Unix root is a slash.</summary>
	private static string ResolveRoot(string root) => OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;

	/// <summary>Writes a short 8.3 name as its long one, so two spellings of a directory compare equal.</summary>
	/// <remarks>
	/// .NET already expands a short name in the paths it returns, so this step is defense in depth.
	/// </remarks>
	private static string ResolveShortName(string path)
	{
		// A short name always holds a tilde, and only Windows writes one.
		if (!OperatingSystem.IsWindows() || !Path.GetFileName(path).Contains('~'))
			return path;

		StringBuilder buffer = new(capacity: path.Length + 1);
		uint length = GetLongPathName(path, buffer, (uint)buffer.Capacity);

		if (length > buffer.Capacity)
		{
			buffer.EnsureCapacity((int)length);
			length = GetLongPathName(path, buffer, (uint)buffer.Capacity);
		}

		// A path that does not exist, or that the call cannot read, keeps its own spelling.
		return length == 0 ? path : buffer.ToString(startIndex: 0, length: (int)length);
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetLongPathNameW")]
	private static extern uint GetLongPathName(string shortPath, StringBuilder longPath, uint length);

	private static string? FindLinkTarget(string directory)
	{
		try
		{
			return new DirectoryInfo(directory).ResolveLinkTarget(returnFinalTarget: true)?.FullName;
		}
		catch (Exception exception) when (FileFailures.IsFileFailure(exception))
		{
			// A directory whose link cannot be read keeps its own spelling.
			return null;
		}
	}
}
