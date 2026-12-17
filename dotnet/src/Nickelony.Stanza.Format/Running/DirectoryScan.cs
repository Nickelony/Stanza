using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Threading;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Running;

/// <summary>The tools scan the solution directory independently of the files git lists.</summary>
internal static class DirectoryScan
{
	private static readonly ImmutableHashSet<string> s_layoutSkips = ImmutableHashSet.Create(
		StringComparer.Ordinal,
		".git",
		"bin",
		"obj",
		"node_modules"
	);

	/// <summary>Checks even ignored directories, as a project can compile files from any of them.</summary>
	public static bool HasLinks(string root, CancellationToken cancellationToken)
	{
		// Read attributes from the directory listing, so an ordinary file costs no separate lookup.
		FileSystemEnumerable<bool> links = new(
			root,
			static (ref entry) => true,

			new EnumerationOptions
			{
				RecurseSubdirectories = true,
				AttributesToSkip = 0,
				IgnoreInaccessible = false,
			}
		)
		{
			ShouldRecursePredicate = static (ref entry) => (entry.Attributes & FileAttributes.ReparsePoint) == 0,

			ShouldIncludePredicate = (ref entry) =>
			{
				cancellationToken.ThrowIfCancellationRequested();
				return (entry.Attributes & FileAttributes.ReparsePoint) != 0;
			},
		};

		return links.Any();
	}

	/// <summary>A filter that removes no file keeps the warning when CSharpier itself ignores every file.</summary>
	public static LayoutSelection ReadLayout(string root, string directory, ExcludeSet excludes, CancellationToken cancellationToken)
	{
		// A CSharpier override can claim any extension, so the child must decide which files it supports.
		List<string> files = [];
		bool filtered = excludes.CoversPath(directory);

		foreach (FileSystemInfo entry in EnumerateEntries(directory, skipped: s_layoutSkips, excludes, cancellationToken))
		{
			if (entry is DirectoryInfo || entry.LinkTarget is not null || excludes.IsExcluded(entry.FullName))
				filtered = true;
			else
				files.Add(SlashPath.ToRelative(root, entry.FullName));
		}

		return new([.. files.Order(StringComparer.Ordinal)], ReportEmpty: !filtered);
	}

	/// <summary>
	/// A directory scan keeps the markup tool's warnings for links and for a scan that inspects nothing.
	/// </summary>
	public static MarkupSelection ReadMarkup(
		string directory,
		string workingDirectory,
		ImmutableArray<string> patterns,
		ExcludeSet excludes,
		CancellationToken cancellationToken
	)
	{
		List<string> kept = [];
		bool filtered = false;

		if (excludes.CoversPath(directory))
			return new(IsDirectory: false, []);

		foreach (FileSystemInfo entry in EnumerateEntries(directory, skipped: MarkupDirectories.Skipped, excludes, cancellationToken))
		{
			string relative = SlashPath.ToRelative(directory, entry.FullName);

			if (entry is DirectoryInfo || excludes.IsExcluded(entry.FullName))
				filtered = true;
			else
				kept.Add(relative);
		}

		// An exclusion still applies to a file created by restore. Only the original working directory can reuse the globs.
		bool reportEmpty = !filtered || kept.Any(MarkupFileExtensions.IsMarkup);

		if (reportEmpty && PathComparison.Comparer.Equals(directory, workingDirectory))
			return new(IsDirectory: true, patterns);

		// Explicit names keep a scan of another directory within its selection and let a profile key claim any extension.
		return new(IsDirectory: false, [.. kept.Order(StringComparer.Ordinal)], ReportEmpty: reportEmpty);
	}

	/// <summary>Yields the files and the roots of excluded subtrees, never following a directory link.</summary>
	private static IEnumerable<FileSystemInfo> EnumerateEntries(
		string directory,
		ImmutableHashSet<string> skipped,
		ExcludeSet excludes,
		CancellationToken cancellationToken
	)
	{
		Stack<DirectoryInfo> pending = [];

		if (!excludes.CoversPath(directory))
			pending.Push(new DirectoryInfo(directory));

		while (pending.TryPop(out DirectoryInfo? current))
		{
			foreach (FileSystemInfo entry in current.EnumerateFileSystemInfos())
			{
				cancellationToken.ThrowIfCancellationRequested();

				if (entry is not DirectoryInfo child)
				{
					yield return entry;
					continue;
				}

				if (skipped.Contains(child.Name))
					continue;

				if (child.LinkTarget is not null || excludes.CoversPath(child.FullName))
					yield return child;
				else
					pending.Push(child);
			}
		}
	}
}
