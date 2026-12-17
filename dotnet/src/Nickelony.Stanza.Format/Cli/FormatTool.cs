using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Format.Running;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Cli;

/// <summary>Runs a <c>stanza-format</c> command: reads the repository's facts, plans the steps and runs them.</summary>
internal sealed class FormatTool(TextWriter output, TextWriter error, string workingDirectory, CancellationToken cancellationToken)
{
	/// <summary>A run names this many skipped sources, so one line stays short when a tree holds hundreds.</summary>
	private const int MaxNamedSkippedSources = 5;

	private const string ToolName = "stanza-format";
	private const string NothingChangedToFormat = "No changed source, project or markup file to format.";
	private const string NothingIncludedToFormat = "No source, project or markup file under --include to format.";
	private const string FormattingFinished = "Formatting finished. Review the changes and commit them.";

	private const string NotSettled =
		"https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Troubleshooting.md#stanza-format-says-the-run-did-not-settle";

	private readonly SourcePrefixes _prefixes = new();

	public static int Run(
		string[] args,
		TextWriter output,
		TextWriter error,
		string workingDirectory,
		CancellationToken cancellationToken = default
	) => ToolHost.RunGuarded(() => new FormatTool(output, error, workingDirectory, cancellationToken).RunReportingFailures(args), error);

	private int RunReportingFailures(string[] args)
	{
		try
		{
			return RunCommand(args);
		}
		catch (FormatRunException exception)
		{
			error.WriteLine($"{ToolHost.ErrorPrefix}{ToolHost.ToReportLine(exception.Message)}");
			return ToolHost.FailedExitCode;
		}
	}

	private int RunCommand(string[] args)
	{
		// An unreadable option is reported before --help or --version, so a typo cannot pass for either.
		if (!FormatCommandLine.TryParse(args, out FormatCommandLine? commandLine, out string? parseError))
			return ToolHost.FailUsage(ToolName, parseError, error);

		bool answered = ToolHost.TryAnswerInformation(
			help: commandLine.Help,
			version: commandLine.Version,
			usage: FormatCommandLine.Usage,
			assembly: typeof(FormatTool).Assembly,
			output
		);

		if (answered)
			return 0;

		FormatOptions options = commandLine.Options;

		ExcludeSet excludes = options.Excludes.IsEmpty
			? ExcludeSet.Empty
			: ExcludeSet.Resolve(options.Excludes, workingDirectory, static message => throw new FormatRunException(message));

		string solution = ResolveSolution(options.Path);
		string solutionDirectory = Path.GetDirectoryName(solution) ?? workingDirectory;
		string root = GitRepository.ReadRoot(solutionDirectory, cancellationToken);

		CheckSolutionPath(root, solution);

		if (options.IsWhole && DirectoryScan.HasLinks(root, cancellationToken))
			options = options with { FilterLinks = true };

		ImmutableArray<string> includes = ResolveIncludes(options.Includes, root);

		// The manifest decides the layout, so a run refuses a layout it cannot use before it reads the changes.
		var manifest = ToolManifest.Read(solutionDirectory);
		FormatLayout layout = FormatPlanner.ResolveLayout(options, manifest.HasCSharpier);

		if (layout == FormatLayout.CSharpier && !manifest.HasCSharpier)
			throw new FormatRunException("the csharpier layout needs CSharpier in the tool manifest. Add it with 'dotnet tool install csharpier'.");

		if (layout == FormatLayout.CSharpier && manifest.PinsOldCSharpier)
		{
			throw new FormatRunException(
				$"the tool manifest pins CSharpier {manifest.CSharpierVersion}, "
					+ "but stanza-format needs CSharpier 1.1 or later. "
					+ "Update it with 'dotnet tool update csharpier', or pass '--layout whitespace'."
			);
		}

		ImmutableDictionary<string, string> projectEnvironment = BuildProjectEnvironment(options, solutionDirectory);

		FormatFacts facts = ReadFacts(
			options: options with
			{
				Includes = includes,
			},

			root,
			fullSolution: solution,
			projectEnvironment,
			layout,
			manifest,
			excludes
		);

		if (OperatingSystem.IsWindows() && !facts.CompiledFiles.IsEmpty)
			SourceIdentity.CheckCaseCollisions(facts, options.IsWhole, path => SourceIdentity.Find(Path.Combine(root, path)));

		return RunSteps(options, root, projectEnvironment, facts, layout);
	}

	private int RunSteps(
		FormatOptions options,
		string root,
		ImmutableDictionary<string, string> projectEnvironment,
		FormatFacts facts,
		FormatLayout layout
	)
	{
		ImmutableArray<FormatStep> steps = FormatPlanner.Plan(options, facts, layout);

		output.WriteLine(
			$"==> {DescribeScope(options, facts.InScopeFiles.Length)} of {ToolHost.EscapeNonPrintingCharacters(facts.Solution)}, "
				+ $"laid out by {layout.ToString().ToLowerInvariant()}"
		);

		if (!facts.SkippedSources.IsEmpty)
			output.WriteLine(DescribeSkippedSources(facts.SkippedSources, options));

		if (!facts.ReportOnly.IsEmpty)
			output.WriteLine($"Listed rules, whose fixes no step applies: {string.Join(", ", facts.ReportOnly)}.");

		// A write run of the marker step alone formatted nothing, so it does not ask for a review of its changes.
		bool formatsNothing = !options.Check && steps.All(static step => step.Kind == FormatStepKind.Markers);

		string nothingToFormat = options switch
		{
			{ ReadsChanges: true } => NothingChangedToFormat,
			{ FilterLinks: true } => "No source, project or markup file left to format after skipping links.",
			{ FiltersWhole: true } => "No source, project or markup file left to format after --exclude.",
			_ => NothingIncludedToFormat,
		};

		if (steps.IsEmpty)
		{
			output.WriteLine(nothingToFormat);
			return 0;
		}

		FormatRunner runner = new(root, output, error, cancellationToken, projectEnvironment, facts);
		ImmutableArray<FormatStep> failed = runner.Run(steps, options.Check);

		if (failed.IsEmpty && formatsNothing)
		{
			output.WriteLine(nothingToFormat);
			return 0;
		}

		if (failed.IsEmpty && !options.Check)
			return CheckSettled(runner, FormatPlanner.PlanSettleCheck(options, facts, layout));

		ReportOutcome(failed, options);

		return GetExitCode(failed, options.Check);
	}

	/// <summary>Checks the files a write run formatted, as two passes that undo each other never settle.</summary>
	private int CheckSettled(FormatRunner runner, ImmutableArray<FormatStep> checks)
	{
		output.WriteLine();
		output.WriteLine("Checking the formatted files, so a run that did not settle says so.");

		ImmutableArray<FormatStep> unsettled = runner.Run(checks, check: true);

		output.WriteLine();

		if (unsettled.IsEmpty)
		{
			output.WriteLine(FormattingFinished);
			return 0;
		}

		error.WriteLine($"{ToolHost.ErrorPrefix}the run did not settle, as a check of the files it formatted still finds work in these steps:");

		foreach (FormatStep step in unsettled)
			error.WriteLine($"  - {step.Title}");

		foreach (string fix in unsettled.Select(static step => ToSettleFix(step.Kind)).Distinct(StringComparer.Ordinal))
			error.WriteLine(fix);

		return ToolHost.NeedsFormattingExitCode;
	}

	/// <summary>A write run applied every fix, so a check finds a fix by hand or a pair that disagrees.</summary>
	private static string ToSettleFix(FormatStepKind kind)
	{
		return kind switch
		{
			FormatStepKind.Diagnostics => "Fix by hand each diagnostic the check printed, or set its severity below info; "
				+ $"one the run fixed means a rule and the layout disagree: {NotSettled}",

			FormatStepKind.Markup => "Fix by hand each markup warning or defect the check printed.",
			_ => $"A rule's fix undid the layout, so the rule and the layout disagree: {NotSettled}",
		};
	}

	private static string DescribeScope(FormatOptions options, int selectedFiles)
	{
		string verb =
			options.Check ? "Check"
			: options.Reset ? "Reset and format"
			: "Format";

		string included = options.Includes.IsEmpty ? string.Empty : " under --include";

		if (!options.Excludes.IsEmpty)
			included += " after --exclude";

		if (options.FilterLinks)
			return $"{verb} the whole solution, skipping links";

		if (options.FiltersWhole)
			return $"{verb} the files left after --exclude";

		if (options.Since is not null)
			return $"{verb} {selectedFiles} file(s) changed since {ToolHost.EscapeNonPrintingCharacters(options.Since)}{included}";

		if (options.ReadsChanges)
			return $"{verb} {selectedFiles} changed file(s){included}";

		return options.IsWhole ? $"{verb} the whole solution" : $"{verb} {selectedFiles} file(s){included}";
	}

	/// <summary>Keeps the files of the mode that an include selects and no exclude matches.</summary>
	private ImmutableArray<string> ReadSelected(FormatOptions options, string root, ExcludeSet excludes)
	{
		ImmutableArray<string> includes = options.Includes;

		ImmutableArray<string> selected = options switch
		{
			{ Since: { } since } => GitRepository.CollectChangedFilesSince(root, since, cancellationToken),
			{ ReadsChanges: true } => GitRepository.CollectChangedFiles(root, cancellationToken),
			{ IsWhole: true } => [],

			_ => GitRepository.CollectFiles(
				root,
				path => includes.IsEmpty || includes.Any(include => FormatPlanner.IsIncluded(path, include)),
				cancellationToken
			),
		};

		if (!includes.IsEmpty && options.ReadsChanges)
			selected = FormatPlanner.CollectIncluded(selected, includes);

		// Git lists a file link by its own name and can list files through a junction on Windows.
		selected = [.. selected.Where(path => IsKept(root, path, excludes))];

		// Git may list two names that the lexical include filter treats as one.
		if (OperatingSystem.IsWindows() && !includes.IsEmpty)
		{
			return
			[
				.. selected.Where(path =>
					includes.Any(include =>
						include == "." || (FormatPlanner.IsIncluded(path, include) && _prefixes.MatchesPrefix(path, include, root))
					)
				),
			];
		}

		return selected;
	}

	/// <summary>
	/// Opening a project alone loses the SolutionDir that dotnet format supplies when it opens the solution.
	/// </summary>
	private static ImmutableDictionary<string, string> BuildProjectEnvironment(FormatOptions options, string solutionDirectory)
	{
		if (options.IsWhole)
			return ImmutableDictionary<string, string>.Empty;

		string directory = Path.EndsInDirectorySeparator(solutionDirectory) ? solutionDirectory : solutionDirectory + Path.DirectorySeparatorChar;
		return ImmutableDictionary<string, string>.Empty.Add("SolutionDir", directory);
	}

	/// <summary>
	/// Reads the list, the selected files and, when the run needs them, the files each project compiles.
	/// </summary>
	private FormatFacts ReadFacts(
		FormatOptions options,
		string root,
		string fullSolution,
		ImmutableDictionary<string, string> projectEnvironment,
		FormatLayout layout,
		ToolManifest manifest,
		ExcludeSet excludes
	)
	{
		string solution = SlashPath.ToRelative(root, fullSolution);
		string directory = Path.GetDirectoryName(fullSolution) ?? workingDirectory;

		// One listing serves the run, and a failed one fails again only where the run needs the projects.
		Lazy<ImmutableArray<string>> projects = new(() => CompileItems.ReadSolutionProjects(root, solution, cancellationToken));

		ImmutableArray<string> selected = ReadSelected(options, root, excludes);

		// A whole check reads the solution whole, and a run with no selected source formats no project, so neither needs the projects' files.
		bool readsProjects = options.IsWhole ? !options.Check : options.FiltersWhole || selected.Any(FormatPlanner.IsSource);

		// A run that needs the projects fails on a failed listing itself, so the check stays silent about it.
		ImmutableArray<string> reportOnly = ReportOnlyKey.Read(
			solutionDirectory: directory,
			layout,
			error,
			listProjects: readsProjects ? () => FindProjects(projects) : () => projects.Value,
			reset: options.Reset
		);

		ImmutableArray<CompiledFile> compiled = readsProjects
			? CompileItems.Collect(root, projects: projects.Value, cancellationToken, projectEnvironment)
			: [];

		ImmutableArray<string> inScope = FormatPlanner.CollectInScopeFiles(solution, selected, compiled);

		if (OperatingSystem.IsWindows() && !options.FiltersWhole)
			CheckSolutionDirectory(root, solution, inScope);

		return new FormatFacts(
			Solution: solution,
			HasMarkup: manifest.HasMarkup,
			SelectedFiles: selected,
			InScopeFiles: inScope,
			SkippedSources: FormatPlanner.CollectSkippedSources(selected, inScope),
			CompiledFiles: compiled
		)
		{
			ReportOnly = reportOnly,

			SolutionSources = options.FiltersWhole
				? [.. compiled.Select(static file => file.Path).Where(path => IsKept(root, path, excludes)).Distinct(PathComparison.Comparer)]
				: default,

			LayoutScan =
				options.FiltersWhole && layout == FormatLayout.CSharpier
					? DirectoryScan.ReadLayout(root, directory, excludes, cancellationToken)
					: null,

			MarkupScan =
				options.FiltersWhole && manifest.HasMarkup
					? DirectoryScan.ReadMarkup(directory, workingDirectory, patterns: options.Excludes, excludes, cancellationToken)
					: null,
		};
	}

	/// <summary>Removing a differently cased directory prefix could redirect a tool to a sibling's file.</summary>
	private void CheckSolutionDirectory(string root, string solution, ImmutableArray<string> inScope)
	{
		string directory = SlashPath.GetDirectory(solution);

		if (directory.Length == 0)
			return;

		foreach (string path in inScope)
		{
			if (RelativePathScope.IsBelow(path, directory) && !_prefixes.MatchesPrefix(path, directory, root))
			{
				throw new FormatRunException(
					$"the directory of '{path}' differs only in case from the solution directory '{directory}' but names a different directory. "
						+ "Rename one or narrow the selection before formatting on Windows."
				);
			}
		}
	}

	/// <summary>A link could name a file the run excluded by its own path, so no filtered run follows one.</summary>
	private static bool IsKept(string root, string path, ExcludeSet excludes) =>
		!excludes.IsExcluded(Path.Combine(root, path)) && File.Exists(Path.Combine(root, path)) && FindLink(root, path) is null;

	/// <summary>Lists the projects, or none when the listing fails.</summary>
	private static ImmutableArray<string>? FindProjects(Lazy<ImmutableArray<string>> projects)
	{
		try
		{
			return projects.Value;
		}
		catch (FormatRunException)
		{
			return null;
		}
	}

	private ImmutableArray<string> ResolveIncludes(ImmutableArray<string> includes, string root) =>
		[.. includes.Select(include => ResolveInclude(include, root)).Distinct(StringComparer.Ordinal)];

	/// <summary>Writes an include relative to the root, or refuses it as missing, outside or a link.</summary>
	/// <remarks>
	/// A path resolves from the working directory, as the solution's path does, and the root is written <c>.</c>.
	/// </remarks>
	private string ResolveInclude(string include, string root)
	{
		string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(include, workingDirectory));

		if (!Path.Exists(fullPath))
			throw new FormatRunException($"the included path '{include}' does not exist.");

		// GetRelativePath folds case on Windows, so check the original prefix before it can lose a sibling's spelling.
		if (OperatingSystem.IsWindows() && !_prefixes.MatchesPrefix(fullPath, root))
			throw new FormatRunException($"the included path '{include}' lies outside the git repository at '{root}'.");

		string relative = Path.GetRelativePath(root, fullPath).Replace('\\', '/');

		// A run writes and reports no file outside the repository, so an include there could select nothing.
		if (RelativePathScope.LeavesDirectory(relative))
			throw new FormatRunException($"the included path '{include}' lies outside the git repository at '{root}'.");

		// Git lists a link as one entry and never what lies below it, so an include through a link would select nothing.
		if (FindLink(root, relative) is not { } link)
			return relative;

		if (link == relative)
		{
			string target = Directory.Exists(fullPath) ? "directory" : "file";
			throw new FormatRunException($"the included path '{include}' is a link, which a run never follows. Name the {target} it points to.");
		}

		throw new FormatRunException(
			$"the included path '{include}' lies below the link '{link}', which a run never follows. Name the directory it points to."
		);
	}

	/// <summary>
	/// Scanning a linked solution under another name could bypass an exclusion on the real directory.
	/// </summary>
	private static void CheckSolutionPath(string root, string solution)
	{
		string relative = SlashPath.ToRelative(root, solution);

		if (RelativePathScope.LeavesDirectory(relative))
			throw new FormatRunException($"the solution path '{solution}' lies outside the git repository at '{root}'.");

		if (FindLink(root, relative) is { } link)
			throw new FormatRunException($"the solution path '{relative}' goes through the link '{link}'. Name the real path.");
	}

	/// <summary>Finds the first path below the root, down to the entry, that is a link.</summary>
	/// <remarks>
	/// The root itself is not read, as a run may reach the repository through a link.
	/// </remarks>
	private static string? FindLink(string root, string relative)
	{
		if (relative == ".")
			return null;

		string[] segments = relative.Split('/');

		for (int count = 1; count <= segments.Length; count++)
		{
			string path = string.Join('/', segments[..count]);
			string fullPath = Path.Combine(root, path);

			FileSystemInfo entry = Directory.Exists(fullPath) ? new DirectoryInfo(fullPath) : new FileInfo(fullPath);

			if (entry.LinkTarget is not null)
				return path;
		}

		return null;
	}

	/// <summary>Names the first few selected sources a run leaves out, so a run that formats none says why.</summary>
	private static string DescribeSkippedSources(ImmutableArray<string> skipped, FormatOptions options)
	{
		string names = string.Join(", ", skipped.Take(MaxNamedSkippedSources).Select(static name => ToolHost.EscapeNonPrintingCharacters(name)));
		string more = skipped.Length > MaxNamedSkippedSources ? $" and {skipped.Length - MaxNamedSkippedSources} more" : string.Empty;

		string kind =
			options.ReadsChanges ? "changed"
			: options.FiltersWhole ? "selected"
			: "included";

		return $"Skipped {skipped.Length} {kind} source(s) outside the solution's directory that no project compiles: {names}{more}.";
	}

	/// <summary>
	/// Searches a directory for its one solution, as <c>dotnet format</c> searches the working directory.
	/// </summary>
	private string ResolveSolution(string path)
	{
		string fullPath = Path.GetFullPath(path, workingDirectory);

		if (File.Exists(fullPath))
			return IsSolution(fullPath) ? fullPath : throw new FormatRunException($"'{path}' is not a solution file (.sln or .slnx).");

		if (!Directory.Exists(fullPath))
			throw new FormatRunException($"'{path}' does not exist.");

		string[] found = [.. Directory.EnumerateFiles(fullPath).Where(IsSolution).Order(StringComparer.Ordinal)];
		string names = string.Join(", ", found.Select(Path.GetFileName));

		return found.Length switch
		{
			1 => found[0],
			0 => throw new FormatRunException($"'{path}' holds no solution. Name a solution file or a directory that holds one."),
			_ => throw new FormatRunException($"'{path}' holds {found.Length} solutions ({names}). Name one of them."),
		};
	}

	/// <summary>
	/// Compares the extension whole, as a search for <c>*.sln</c> on Windows also finds a <c>.slnx</c> file.
	/// </summary>
	private static bool IsSolution(string path) => Path.GetExtension(path).ToUpperInvariant() is ".SLN" or ".SLNX";

	private void ReportOutcome(ImmutableArray<FormatStep> failed, FormatOptions options)
	{
		output.WriteLine();

		if (failed.IsEmpty)
		{
			// Only a check passes here, as a write run that ran every step ends with the settle check.
			output.WriteLine("The working tree is formatted.");
			return;
		}

		string reason = options.Check
			? "the working tree is not formatted. These steps would change a file or hold one to fix by hand:"
			: "a step found a file to fix by hand:";

		error.WriteLine($"{ToolHost.ErrorPrefix}{reason}");

		foreach (FormatStep step in failed)
			error.WriteLine($"  - {step.Title}");

		foreach (string fix in failed.Select(step => ToFix(step.Kind, options)).Distinct(StringComparer.Ordinal))
			error.WriteLine(fix);
	}

	/// <summary>
	/// A write run fixes what a formatting step finds, but no line ending, conflict or diagnostic without a fix.
	/// </summary>
	private static string ToFix(FormatStepKind kind, FormatOptions options)
	{
		return kind switch
		{
			FormatStepKind.LineEndings => "Convert each file under Line endings to the ending .gitattributes pins.",
			FormatStepKind.Markers => "Resolve the conflict in each file under Merge markers.",

			FormatStepKind.Diagnostics =>
				$"Run {BuildWriteCommand(options)}, then fix by hand each diagnostic it leaves, or set its severity below info.",

			FormatStepKind.Markup =>
				$"Run {BuildWriteCommand(options)}, then fix by hand each markup warning or defect it leaves, as the Markup files step reports them.",

			_ => $"Run {BuildWriteCommand(options)}, then review the changes and commit them.",
		};
	}

	/// <summary>
	/// Writes the run that fixes a check, with the path filters, the layout and the path of the run that was checked.
	/// </summary>
	internal static string BuildWriteCommand(FormatOptions options)
	{
		// The same quoted argument can expand differently in different shells. Keep those arguments in the original command.
		if (
			!CanShowArgument(options.Path)
			|| options.Includes.Any(static path => !CanShowArgument(path))
			|| options.Excludes.Any(static pattern => !CanShowGlob(pattern))
			|| (options.Since is { } reference && !CanShowArgument(reference))
		)
		{
			return options.Since is not null || options.All ? "the same command without --check" : "the same command with --all in place of --check";
		}

		string layout = options.Layout is { } named ? $" --layout {named.ToString().ToLowerInvariant()}" : string.Empty;

		string path =
			options.Path == "." ? string.Empty
			: options.Path.StartsWith('-') ? $" -- {BuildShownArgument(options.Path)}"
			: $" {BuildShownArgument(options.Path)}";

		string scope = options.Since is { } since ? $"--since {BuildShownArgument(since)}" : "--all";

		// An include that starts with a dash is read only after an equals sign, as any other option's value is.
		string includes = string.Concat(
			options.Includes.Select(static include =>
				include.StartsWith('-') ? $" {BuildShownArgument($"--include={include}")}" : $" --include {BuildShownArgument(include)}"
			)
		);

		string excludes = string.Concat(
			options.Excludes.Select(static pattern => pattern.StartsWith('-') ? $" --exclude=\"{pattern}\"" : $" --exclude \"{pattern}\"")
		);

		return $"stanza-format {scope}{includes}{ToolHost.EscapeNonPrintingCharacters(excludes)}{layout}{path}";
	}

	private static bool CanShowArgument(string value) =>
		!value.StartsWith('~') && value.All(static c => char.IsAsciiLetterOrDigit(c) || "-._/: ~".Contains(c));

	private static bool CanShowGlob(string pattern)
	{
		return !pattern.EndsWith('\\')
			&& !pattern.Contains(@"\\", StringComparison.Ordinal)
			&& pattern.All(static c => char.IsAsciiLetterOrDigit(c) || @"-._/\: ~*?[]{},@".Contains(c));
	}

	private static string BuildShownArgument(string argument) =>
		ToolHost.EscapeNonPrintingCharacters(argument.Contains(' ') ? $"\"{argument}\"" : argument);

	private static int GetExitCode(ImmutableArray<FormatStep> failed, bool check)
	{
		if (failed.IsEmpty)
			return 0;

		return check ? ToolHost.NeedsFormattingExitCode : ToolHost.FailedExitCode;
	}
}
