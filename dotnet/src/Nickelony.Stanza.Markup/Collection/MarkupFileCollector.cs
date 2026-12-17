using System;
using System.Collections.Generic;
using System.IO;
using Nickelony.Stanza.Markup.Configuration;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Paths;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Collection;

/// <summary>Expands the path and glob arguments into the files a run reads, and notes each file it skips.</summary>
internal sealed class MarkupFileCollector(MarkupCollectionContext context)
{
	/// <summary>The real paths named so far, so a path named again in another spelling is collected once.</summary>
	private readonly HashSet<string> _named = new(StringComparer.Ordinal);

	/// <summary>The real paths named so far that name nothing, so another spelling of one is reported once.</summary>
	/// <remarks>
	/// A path that names nothing has no case a directory lists, so its spellings compare as the system's paths do.
	/// </remarks>
	private readonly HashSet<string> _missing = new(PathComparison.Comparer);

	/// <summary>The globs given so far, as written, since two spellings of a glob can select different files.</summary>
	private readonly HashSet<string> _globs = new(StringComparer.Ordinal);

	/// <summary>The real paths collected so far, each name in the case its directory lists it.</summary>
	private readonly HashSet<string> _collected = new(StringComparer.Ordinal);
	private readonly MarkupRealPaths _realPaths = new();

	public List<MarkupInput> Collect(string argument)
	{
		// An empty argument is reported here rather than resolved, so it cannot select the working directory.
		if (string.IsNullOrWhiteSpace(argument))
		{
			context.Notices.AddError("an empty path was given.");
			return [];
		}

		string fullPath;

		try
		{
			fullPath = Path.GetFullPath(argument, context.Paths.WorkingDirectory);
		}
		catch (Exception exception) when (FileFailures.IsUnresolvable(exception))
		{
			// A bad path is an argument problem, not a reason to stop the run.
			context.Notices.AddError($"'{argument}' could not be resolved to a path: {exception.Message}");
			return [];
		}

		string trimmed = Path.TrimEndingDirectorySeparator(fullPath);

		// A link named on the command line is scanned like any other directory;
		// only a link the walk finds is never entered, which keeps a self-referencing junction from looping.
		if (Directory.Exists(fullPath))
			return _named.Add(_realPaths.GetRealPath(trimmed)) ? CollectScan(directory: fullPath) : [];

		if (File.Exists(fullPath))
			return _named.Add(_realPaths.GetRealPath(trimmed)) ? CollectNamed(fullPath) : [];

		if (GlobMatcher.IsGlob(argument))
			return _globs.Add(argument) ? CollectGlob(argument) : [];

		if (_missing.Add(_realPaths.GetRealPath(trimmed)))
			context.Notices.AddError($"'{argument}' does not exist.");

		return [];
	}

	private List<MarkupInput> CollectNamed(string fullPath)
	{
		string displayPath = context.Paths.GetDisplayPath(fullPath);

		// A file named and excluded at once is a skip the user asked for, so it gets a note rather than silence.
		if (context.Excludes.IsExcluded(fullPath))
		{
			context.Notices.AddNote("is excluded by --exclude, so it was skipped.", displayPath);
			return [];
		}

		// A disabled file and a file of another type get a note, and the link check is never read for them,
		// so neither is a link warning that --strict escalates; a hook names every changed file, links included.
		string settingsPath = _realPaths.GetListedPath(fullPath);

		if (FindInput(new FileInfo(fullPath), settingsPath, out MarkupSkipReason? skipped) is { } input)
			return TryAddCollected(input) ? [input] : [];

		if (skipped is MarkupSkipReason.Disabled)
		{
			context.Notices.AddNote("is disabled by its .editorconfig, so it was skipped.", displayPath);
		}
		else if (skipped is MarkupSkipReason.Unclaimed)
		{
			context.Notices.AddNote(
				$"is not a file type any profile claims, so it was skipped. Name one with --profile or with a '{OptionKeys.MarkupProfile}' entry.",
				displayPath
			);
		}

		return [];
	}

	private List<MarkupInput> CollectGlob(string argument)
	{
		bool valid = GlobPath.TryResolveValid(
			argument,
			workingDirectory: context.Paths.WorkingDirectory,
			out GlobTarget target,
			out GlobProblem problem
		);

		// A pattern the dialect refuses matches nothing, so it is reported as refused rather than as a miss.
		// Like a path that does not exist, it fails the run, because a script that names it expects files.
		if (!valid)
		{
			context.Notices.AddError(problem.Describe(unresolvedName: $"'{argument}'", refusedName: $"the pattern '{argument}'"));
			return [];
		}

		// The directory part resolved above, so the search root of the same argument resolves too.
		string searchRoot = GlobPath.GetSearchRoot(argument, context.Paths.WorkingDirectory);

		// A missing directory part cannot match anything, and is reported like any empty glob.
		if (!Directory.Exists(searchRoot))
		{
			context.Notices.AddError($"'{argument}' does not match any file.");
			return [];
		}

		List<MarkupInput> inputs = [];
		MarkupGlobTally tally = new();
		List<(string Directory, int? MaxDepth)> excluded = [];
		string listedRoot = _realPaths.GetListedPath(searchRoot);
		int found = 0;

		// The target and the path are both resolved, so any spelling of the glob selects the same files.
		foreach (FileSystemInfo file in MarkupDirectoryWalker.EnumerateFiles(directory: searchRoot, context, maxDepth: target.MaxDepth, excluded))
		{
			if (!target.IsMatch(file.FullName))
				continue;

			tally.Matched++;

			if (context.Excludes.IsExcluded(file.FullName))
			{
				tally.Excluded++;
				continue;
			}

			if (FindInput(file, GetSettingsPath(file, searchRoot, listedRoot), out MarkupSkipReason? skipped) is { } input)
			{
				found++;

				if (TryAddCollected(input))
					inputs.Add(input);
			}
			else if (skipped is MarkupSkipReason.Unclaimed)
			{
				tally.Unclaimed++;
			}
			else if (skipped is MarkupSkipReason.Disabled)
			{
				tally.Disabled++;
			}
		}

		if (tally.Matched == tally.Excluded && excluded.Count > 0)
			CountExcluded(target, excluded, tally);

		tally.Report(argument, collected: found, context.Notices);

		return inputs;
	}

	/// <summary>
	/// A glob with no match outside the exclusions needs the full count to report a miss or an exclusion.
	/// </summary>
	private void CountExcluded(GlobTarget target, List<(string Directory, int? MaxDepth)> excluded, MarkupGlobTally tally)
	{
		// Listing these names must never open a file, read its settings or report an unreadable excluded directory.
		MarkupCollectionContext probe = new(
			paths: context.Paths,
			forced: context.Forced,
			configuration: context.Configuration,
			excludes: ExcludeSet.Empty,
			notices: new(strict: false),
			cancellationToken: context.CancellationToken
		);

		foreach ((string directory, int? maxDepth) in excluded)
		{
			foreach (FileSystemInfo file in MarkupDirectoryWalker.EnumerateFiles(directory, probe, maxDepth))
			{
				if (target.IsMatch(file.FullName))
					tally.Excluded++;
			}
		}

		tally.Matched = tally.Excluded;
	}

	private List<MarkupInput> CollectScan(string directory)
	{
		List<MarkupInput> inputs = [];
		int found = 0;

		string listedRoot = _realPaths.GetListedPath(Path.TrimEndingDirectorySeparator(directory));

		foreach (FileSystemInfo file in MarkupDirectoryWalker.EnumerateFiles(directory, context))
		{
			// An excluded file is left out before the no-file check, so a scan that excludes everything reports it.
			if (context.Excludes.IsExcluded(file.FullName))
				continue;

			// A forced profile narrows a scan to the extensions it claims.
			if (context.Forced is not null && !context.Forced.ClaimsExtension(file.Extension))
				continue;

			if (FindInput(file, GetSettingsPath(file, directory, listedRoot), out _) is { } input)
			{
				found++;

				if (TryAddCollected(input))
					inputs.Add(input);
			}
		}

		if (found == 0)
			context.Notices.AddWarning("holds no file this run inspects.", displayPath: context.Paths.GetDisplayPath(directory));

		return inputs;
	}

	/// <summary>The walk supplies the case below its root, so only the argument needs a lookup.</summary>
	private static string GetSettingsPath(FileSystemInfo file, string root, string listedRoot) =>
		root == listedRoot ? file.FullName : Path.Join(listedRoot, Path.GetRelativePath(root, file.FullName));

	/// <summary>Adds the file by its real path, and says whether no earlier argument reached it.</summary>
	private bool TryAddCollected(MarkupInput input) => _collected.Add(_realPaths.GetRealPath(input.Path));

	/// <summary>The length the listing gave the file, free where the listing carries one.</summary>
	private static long? FindListedLength(FileSystemInfo entry)
	{
		try
		{
			return (entry as FileInfo)?.Length;
		}
		catch (Exception exception) when (FileFailures.IsFileFailure(exception))
		{
			// A file that vanished since the listing is read, and refused, by the reader.
			return null;
		}
	}

	/// <summary>Reads the input of a file that is enabled, claimed by a profile and not a link.</summary>
	/// <remarks>
	/// A link is reported after the other checks, so a disabled or unclaimed file is never inspected.
	/// </remarks>
	private MarkupInput? FindInput(FileSystemInfo entry, string settingsPath, out MarkupSkipReason? skipped)
	{
		MarkupConfiguration configuration = context.Configuration;

		skipped = null;

		if (!configuration.IsEnabled(settingsPath))
		{
			skipped = MarkupSkipReason.Disabled;
			return null;
		}

		MarkupProfile? profile = configuration.FindProfile(settingsPath, context.Forced);

		if (profile is null)
		{
			skipped = MarkupSkipReason.Unclaimed;
			return null;
		}

		if (MarkupLinks.TryReportLink(entry, context))
			return null;

		return new(
			Path: entry.FullName,
			ListedPath: settingsPath,
			Options: configuration.GetOptions(settingsPath, profile),
			Values: configuration.GetValues(settingsPath),
			ReprintLayout: configuration.ResolveReprintLayout(settingsPath),
			Length: FindListedLength(entry)
		);
	}
}
