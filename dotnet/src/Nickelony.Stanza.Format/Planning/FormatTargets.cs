using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>The solution and projects a run formats through, and the filter each one takes.</summary>
internal static class FormatTargets
{
	/// <summary>Keeps a whole pass in the repository, as a solution's pass formats the projects it loads.</summary>
	/// <remarks>
	/// <c>dotnet format</c> reads <c>./</c> as its working directory, the repository root, and <c>.</c> as no file.
	/// </remarks>
	public static readonly ImmutableArray<string> RepositoryFilter = ["--include", "./"];

	/// <summary>Holds a file of several views out of the solution's pass, and formats it per view in turn.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#shared-source"/>
	public static ImmutableArray<FormatTarget> ForSolution(FormatFacts facts)
	{
		Dictionary<string, ImmutableArray<string>> views = ReadViews(facts.CompiledFiles);
		ImmutableArray<string> shared = [.. views.Where(static view => view.Value.Length > 1).Select(static view => view.Key)];

		if (shared.IsEmpty)
			return [new FormatTarget(facts.Solution, Filter: RepositoryFilter)];

		ImmutableArray<string> excluded = [.. CollectExclusions(shared, views.Keys).Select(ArgumentPath.ToPrefixed)];

		// Exclusions cannot span commands, so batch the files the solution includes when the exclusions do not fit.
		if (CommandBatches.Measure(excluded) > CommandBatches.ArgumentBudget)
			return ForIncludedFiles(facts, sources: views.Keys, views, throughSolution: static _ => true);

		FormatTarget solution = new(facts.Solution, Filter: [.. RepositoryFilter, "--exclude", .. excluded]);

		return [solution, .. ForIncludedFiles(facts, sources: shared, views, throughSolution: static _ => false)];
	}

	/// <summary>Routes a selected source by its views, and leaves one no project compiles to the layout step.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#shared-source"/>
	public static ImmutableArray<FormatTarget> ForSelectedSources(FormatFacts facts, ImmutableArray<string> sources)
	{
		Dictionary<string, ImmutableArray<string>> views = ReadViews(facts.CompiledFiles);

		// Projects of the same view can suppress different diagnostics, so a file they share needs the solution.
		HashSet<string> linked = new(PathComparison.Comparer);

		foreach (CompiledFile file in facts.CompiledFiles)
		{
			if (!PathComparison.Comparer.Equals(file.Project, views[file.Path][0]))
				linked.Add(file.Path);
		}

		// Each project starts a process per pass, so a wider selection shares a solution pass for the files of one view.
		const int projectLimit = 2;

		bool useSolution = sources
			.Where(source => !linked.Contains(source))
			.Select(source => views.GetValueOrDefault(source))
			.Where(static owners => !owners.IsDefault && owners.Length == 1)
			.Select(static owners => owners[0])
			.Distinct(PathComparison.Comparer)
			.Skip(projectLimit)
			.Any();

		return ForIncludedFiles(facts, sources, views, throughSolution: source => useSolution || linked.Contains(source));
	}

	private static ImmutableArray<FormatTarget> ForIncludedFiles(
		FormatFacts facts,
		IEnumerable<string> sources,
		Dictionary<string, ImmutableArray<string>> views,
		Func<string, bool> throughSolution
	)
	{
		List<string> solutionFiles = [];
		Dictionary<string, List<string>> includes = new(PathComparison.Comparer);

		foreach (string source in sources)
		{
			if (!views.TryGetValue(source, out ImmutableArray<string> owners))
				continue;

			if (owners.Length == 1 && throughSolution(source))
			{
				solutionFiles.Add(ArgumentPath.ToPrefixed(source));
				continue;
			}

			foreach (string owner in owners)
			{
				if (!includes.TryGetValue(owner, out List<string>? files))
					includes[owner] = files = [];

				files.Add(ArgumentPath.ToPrefixed(source));
			}
		}

		return
		[
			.. CommandBatches.Split(solutionFiles).Select(batch => new FormatTarget(facts.Solution, Filter: ["--include", .. batch])),

			.. from project in CollectProjects(facts.CompiledFiles)
			where includes.ContainsKey(project)
			from batch in CommandBatches.Split(includes[project])
			select new FormatTarget(project, Filter: ["--include", .. batch]),
		];
	}

	/// <summary>Maps each compiled file to the first project in solution order of each view that compiles it.</summary>
	private static Dictionary<string, ImmutableArray<string>> ReadViews(ImmutableArray<CompiledFile> compiledFiles)
	{
		Dictionary<string, ImmutableArray<string>> views = new(PathComparison.Comparer);

		foreach (IGrouping<string, CompiledFile> copies in compiledFiles.GroupBy(static file => file.Path, PathComparison.Comparer))
			views[copies.Key] = [.. copies.GroupBy(static copy => copy.View, StringComparer.Ordinal).Select(static view => view.First().Project)];

		return views;
	}

	private static ImmutableArray<string> CollectProjects(ImmutableArray<CompiledFile> compiledFiles) =>
		[.. compiledFiles.Select(static file => file.Project).Distinct(PathComparison.Comparer)];

	/// <summary>
	/// Excludes a directory whose compiled files are all shared, and any other shared file alone, for a short list.
	/// </summary>
	private static ImmutableArray<string> CollectExclusions(ImmutableArray<string> shared, IEnumerable<string> compiled)
	{
		HashSet<string> sharedFiles = new(shared, PathComparison.Comparer);
		Dictionary<string, bool> sharedDirectories = new(PathComparison.Comparer);

		foreach (string path in compiled)
		{
			bool isShared = sharedFiles.Contains(path);

			for (string directory = SlashPath.GetDirectory(path); directory.Length > 0; directory = SlashPath.GetDirectory(directory))
				sharedDirectories[directory] = isShared && sharedDirectories.GetValueOrDefault(directory, true);
		}

		return
		[
			.. shared
				.Select(path => FindTopSharedDirectory(path, sharedDirectories) ?? path)
				.Distinct(PathComparison.Comparer)
				.Order(PathComparison.Comparer),
		];
	}

	private static string? FindTopSharedDirectory(string path, Dictionary<string, bool> sharedDirectories)
	{
		string? top = null;

		for (
			string directory = SlashPath.GetDirectory(path);
			directory.Length > 0 && sharedDirectories[directory];
			directory = SlashPath.GetDirectory(directory)
		)
		{
			top = directory;
		}

		return top;
	}
}
