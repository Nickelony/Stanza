using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>Turns the options and the facts into the steps of a run, which a test reads without a process.</summary>
internal static class FormatPlanner
{
	/// <summary>These rules judge a member's line count, so they run after the layout step.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Working-with-formatters.md#run-order"/>
	public static readonly ImmutableArray<string> BodyRules = ["ZA0301", "ZA0302", "ZA0303", "ZA0304", "ZA0305", "ZA0306", "ZA0307"];

	/// <summary>
	/// The rules with a fix whose layout CSharpier undoes, so a CSharpier run cannot leave the fix to the user.
	/// </summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Working-with-formatters.md#layout-that-csharpier-undoes"/>
	public static readonly ImmutableArray<CSharpierUndoneRule> CSharpierUndoneRules =
	[
		new("ZA0016"),
		new("ZA0020"),
		new("ZA0101"),
		new("ZA0141"),
		new("ZA0151"),
		new("ZA0161"),
		new("ZA0171"),
		new("ZA0197"),
		new("ZA0199"),
		new("ZA0201"),
		new("ZA0307"),
		new("ZA0402", OptionKey: OptionKeys.ConditionalBlockPadding, Value: "padded"),
		new("ZA2009"),
	];

	/// <summary>The ID of the reset rule, which only a <c>--reset</c> run enables.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#reset"/>
	public const string ResetRule = "ZA0099";

	/// <summary>
	/// The variable that MSBuild reads as the property which adds the file enabling <see cref="ResetRule"/>.
	/// </summary>
	public const string ResetVariable = "StanzaResetBlankLines";

	/// <summary>The markup IDs that only <c>stanza-markup</c> reports, which no analyzer descriptor has.</summary>
	public static readonly ImmutableArray<string> MarkupToolRules =
	[
		MarkupDiagnostics.ReportUnreadableFileId,
		MarkupDiagnostics.ReprintDocumentationMemberBodyId,
	];

	/// <summary>
	/// The style passes leave out IDE0130, whose fix changes a namespace declaration to match the file's directory,
	/// as <c>dotnet format</c> stops on that fix.
	/// </summary>
	private const string StyleExclusion = "IDE0130";
	private const string ExcludeOption = "--exclude-diagnostics";
	private const string MarkupRulePrefix = "ZA";
	private const string StyleRulePrefix = "IDE";
	private const string ReportOnlyTitle = "Listed rules";
	private const string ReportOnlyMarkupTitle = "Listed rules (markup files)";

	/// <summary>
	/// The code <c>dotnet format --verify-no-changes</c> exits with when it would change a file; 1 means it failed.
	/// </summary>
	private const int DotnetFormatChangeExitCode = 2;

	/// <summary>
	/// The code <c>csharpier check</c> exits with when it would change a file, and when it reports an error.
	/// </summary>
	private const int CSharpierChangeExitCode = 1;

	/// <summary>The directory of the repository root, which the restore and <c>dotnet format</c> run in.</summary>
	private const string RootDirectory = ".";
	private const string SourceLayoutTitle = "Source layout (CSharpier, blank lines aside)";
	private const string LocalToolsTitle = "Local tools";
	private const string RestoreTitle = "Restore";

	public static FormatLayout ResolveLayout(FormatOptions options, bool hasCSharpier) =>
		options.Layout ?? (hasCSharpier ? FormatLayout.CSharpier : FormatLayout.Whitespace);

	/// <summary>Plans the run for the layout the caller resolved from the options and the manifest.</summary>
	public static ImmutableArray<FormatStep> Plan(FormatOptions options, FormatFacts facts, FormatLayout layout)
	{
		if (!options.Check)
			return PlanWrite(options, facts, layout);

		return options.IsWhole ? PlanCheck(facts, layout) : PlanScopedCheck(facts, layout);
	}

	/// <summary>Plans the check that ends a write run, so a run whose passes undo each other says so.</summary>
	/// <remarks>
	/// It runs the checks of the run's steps over the files it formatted; it restores nothing and runs no git check.
	/// </remarks>
	public static ImmutableArray<FormatStep> PlanSettleCheck(FormatOptions options, FormatFacts facts, FormatLayout layout)
	{
		ImmutableArray<FormatStep> checks = options.IsWhole ? PlanCheck(facts, layout) : PlanScopedCheck(facts, layout);

		return
		[
			.. checks.Where(static step =>
				step.Kind is not (FormatStepKind.LineEndings or FormatStepKind.Markers) && step.Title is not (LocalToolsTitle or RestoreTitle)
			),
		];
	}

	/// <summary>Checks the selected files alone, and plans no step for a run that selected none.</summary>
	private static ImmutableArray<FormatStep> PlanScopedCheck(FormatFacts facts, FormatLayout layout)
	{
		string directory = GetSolutionDirectory(facts.Solution);
		ImmutableArray<string> inDirectory = [.. facts.InScopeFiles.Where(path => IsInDirectory(directory, path))];
		FormatFacts directoryFacts = facts with { InScopeFiles = inDirectory };

		ImmutableArray<FormatTarget> targets = FormatTargets.ForSelectedSources(facts, CollectSources(facts));

		ImmutableArray<ImmutableArray<string>> layoutCommands = BuildScopedLayoutCommands(directoryFacts, layout, targets);

		ImmutableArray<ImmutableArray<string>> markupCommands = BuildMarkupFileCommands(
			directoryFacts,
			["stanza-markup", "check", "--strict", .. BuildMarkupExclusion(facts)]
		);

		List<FormatStep> steps = [];

		if ((layout == FormatLayout.CSharpier && !layoutCommands.IsEmpty) || !markupCommands.IsEmpty)
			AddLocalTools(steps, facts, layout);

		AddRestore(steps, facts, targets);

		steps.Add(ForRuleCheck(title: "Analyzers", targets, pass: "analyzers", reportOnly: facts.ReportOnly));
		steps.Add(ForRuleCheck(title: "IDE style rules", targets, pass: "style", reportOnly: facts.ReportOnly));

		ImmutableArray<string> scope = facts.LayoutScan is { ReportEmpty: true } ? default : facts.SelectedFiles;

		if (ForLayoutCheck(layout, directory, commands: layoutCommands, scope) is { } layoutCheck)
			steps.Add(layoutCheck);

		steps.Add(ForMarkupCheck(directory, markupCommands));
		steps.AddRange(PlanReportOnly(facts, targets, directory, markupCommands: BuildMarkupReportCommands(directoryFacts, whole: false)));

		if (!facts.SelectedFiles.IsEmpty)
		{
			steps.Add(ForCheck("Line endings", FormatStepKind.LineEndings) with { Scope = facts.SelectedFiles });
			steps.Add(ForCheck("Merge markers", FormatStepKind.Markers) with { Scope = facts.SelectedFiles });
		}

		// A step that runs commands but has none to run is left out, and a git check has none of its own.
		return [.. steps.Where(static step => step.Kind is FormatStepKind.LineEndings or FormatStepKind.Markers || !step.Commands.IsEmpty)];
	}

	/// <summary>The layout check of the changed files: those CSharpier takes, or the changed sources.</summary>
	private static ImmutableArray<ImmutableArray<string>> BuildScopedLayoutCommands(
		FormatFacts facts,
		FormatLayout layout,
		ImmutableArray<FormatTarget> targets
	)
	{
		if (layout == FormatLayout.None)
			return [];

		if (layout == FormatLayout.Whitespace)
			return BuildFormatCommands(targets, ["whitespace", "--verify-no-changes"]);

		string directory = GetSolutionDirectory(facts.Solution);

		// The log format follows the paths, which end each command; each path starts with `./`, as CSharpier reads `@` as a response file.
		return
		[
			.. BuildFileCommands(
					["csharpier", "check"],
					CollectLayoutFiles(facts).Select(path => ArgumentPath.ToPrefixed(ToDirectoryPath(directory, path)))
				)
				.Select(static command => (ImmutableArray<string>)[.. command, "--log-format", "MsBuild"]),
		];
	}

	private static ImmutableArray<FormatStep> PlanCheck(FormatFacts facts, FormatLayout layout)
	{
		string directory = GetSolutionDirectory(facts.Solution);
		List<FormatStep> steps = [];

		AddLocalTools(steps, facts, layout);

		ImmutableArray<FormatTarget> solution = [new FormatTarget(facts.Solution, FormatTargets.RepositoryFilter)];

		AddRestore(steps, facts, solution);

		steps.Add(ForRuleCheck(title: "Analyzers", targets: solution, pass: "analyzers", reportOnly: facts.ReportOnly));
		steps.Add(ForRuleCheck(title: "IDE style rules", targets: solution, pass: "style", reportOnly: facts.ReportOnly));

		// The Stanza rules put back blank lines that CSharpier drops, so a source's gaps of one blank line or none are not compared.
		ImmutableArray<ImmutableArray<string>> layoutCommands = layout switch
		{
			FormatLayout.CSharpier => ToCommands("csharpier", "check", ".", "--log-format", "MsBuild"),
			FormatLayout.Whitespace => BuildFormatCommands(solution, ["whitespace", "--verify-no-changes"]),
			_ => [],
		};

		if (ForLayoutCheck(layout, directory, commands: layoutCommands, scope: default) is { } layoutCheck)
			steps.Add(layoutCheck);

		// A markup warning that no write can fix still fails a check, so the check passes `--strict`.
		if (facts.HasMarkup)
			steps.Add(ForMarkupCheck(directory, ToCommands(["stanza-markup", "check", ".", "--strict", .. BuildMarkupExclusion(facts)])));

		steps.AddRange(PlanReportOnly(facts, targets: solution, directory, markupCommands: BuildMarkupReportCommands(facts, whole: true)));

		steps.Add(ForCheck("Line endings", FormatStepKind.LineEndings));
		steps.Add(ForCheck("Merge markers", FormatStepKind.Markers));

		return [.. steps];
	}

	/// <summary>
	/// The selected files of the solution's directory, and the selected sources the solution compiles.
	/// </summary>
	public static ImmutableArray<string> CollectInScopeFiles(
		string solution,
		ImmutableArray<string> selected,
		ImmutableArray<CompiledFile> compiledFiles
	)
	{
		string directory = GetSolutionDirectory(solution);
		HashSet<string> compiled = new(compiledFiles.Select(static file => file.Path), PathComparison.Comparer);

		return [.. selected.Where(path => IsInDirectory(directory, path) || compiled.Contains(path))];
	}

	/// <summary>The files an include names, or that lie below a directory it names; <c>.</c> names the root.</summary>
	/// <remarks>
	/// Each include is relative to the repository root, and names compare as the file system compares them.
	/// </remarks>
	public static ImmutableArray<string> CollectIncluded(ImmutableArray<string> files, ImmutableArray<string> includes) =>
		[.. files.Where(path => includes.Any(include => IsIncluded(path, include)))];

	public static bool IsIncluded(string path, string include) =>
		include == "." || PathComparison.Comparer.Equals(path, include) || RelativePathScope.IsBelow(path, include);

	/// <summary>The selected sources outside the solution's directory that no project compiles.</summary>
	public static ImmutableArray<string> CollectSkippedSources(ImmutableArray<string> selected, ImmutableArray<string> inScope) =>
		[.. selected.Where(IsSource).Except(inScope, PathComparison.Comparer)];

	private static ImmutableArray<string> CollectSources(FormatFacts facts) =>
		facts.SolutionSources.IsDefault ? [.. facts.InScopeFiles.Where(IsSource)] : facts.SolutionSources;

	private static ImmutableArray<FormatStep> PlanWrite(FormatOptions options, FormatFacts facts, FormatLayout layout)
	{
		// A default run formats what the check reads: a source through the projects that compile it, wherever it lies,
		// and the layout and markup files of the solution's directory.
		string directory = GetSolutionDirectory(facts.Solution);
		FormatFacts directoryFacts = facts with { InScopeFiles = [.. facts.InScopeFiles.Where(path => IsInDirectory(directory, path))] };

		ImmutableArray<string> sources = CollectSources(facts);
		ImmutableArray<FormatTarget> targets = options.IsWhole ? FormatTargets.ForSolution(facts) : FormatTargets.ForSelectedSources(facts, sources);

		ImmutableArray<ImmutableArray<string>> layoutCommands = BuildLayoutCommands(options, facts: directoryFacts, layout, targets);
		ImmutableArray<ImmutableArray<string>> markupCommands = BuildMarkupCommands(options, directoryFacts);

		// A whole run reads the markers of the repository, and any other run those of its selected files, which it may not write.
		FormatStep markers = ForCheck("Merge markers", FormatStepKind.Markers) with
		{
			Scope = options.IsWhole ? default : facts.SelectedFiles,
		};

		if (targets.IsEmpty && layoutCommands.IsEmpty && markupCommands.IsEmpty)
			return facts.SelectedFiles.IsEmpty ? [] : [markers];

		ImmutableArray<string> watched = options.IsWhole
			? [.. facts.CompiledFiles.Select(static file => file.Path).Distinct(PathComparison.Comparer)]
			: sources;

		ImmutableArray<ImmutableArray<string>> allButBodies = BuildFormatCommands(
			targets,
			["analyzers", "--severity", "info", .. BuildExclusion([.. BodyRules, .. facts.ReportOnly])]
		);

		ImmutableArray<ImmutableArray<string>> styleFixes = BuildFormatCommands(
			targets,
			["style", "--severity", "info", .. BuildStyleExclusion(facts.ReportOnly)]
		);

		string layoutTitle = layout == FormatLayout.CSharpier ? "CSharpier" : "Whitespace";
		string layoutDirectory = layout == FormatLayout.CSharpier ? directory : RootDirectory;

		List<FormatStep> steps = [];

		AddLocalTools(steps, facts, layout);
		AddRestore(steps, facts, targets);

		if (options.Reset)
		{
			steps.Add(
				ForCommands("Reset blank lines", BuildFormatCommands(targets, ["analyzers", "--severity", "info", "--diagnostics", ResetRule])) with
				{
					Environment = ImmutableDictionary<string, string>.Empty.Add(ResetVariable, "true"),
				}
			);
		}

		// The fixes and the IDE style fixes run first, so the layout step lays out the code they write.
		// The body shapes judge the layout's lines, the layout step lays out the bodies they write,
		// and the last pass puts back the blank lines the layout drops.
		// The style pass runs again while it changes a file too, because `dotnet format style` can leave a fix for its next run.
		steps.Add(ForCommands("Analyzers, body shapes aside", allButBodies));
		steps.Add(ForCommands("IDE style fixes", styleFixes) with { Watched = watched });

		// CSharpier fails on the syntax error of a merge marker, so the marker check runs before it and ends the run there.
		if (layout == FormatLayout.CSharpier)
			steps.Add(markers);

		steps.Add(ForCommands(layoutTitle, layoutCommands) with { WorkingDirectory = layoutDirectory });
		steps.Add(ForCommands("Body shapes", BuildBodyShapeCommands(targets, facts)));

		// The layout step runs again over the bodies the body shapes wrote, so a run that formats no project has none to lay out.
		if (!targets.IsEmpty)
		{
			if (layout == FormatLayout.CSharpier)
				steps.Add(markers);

			steps.Add(ForCommands($"{layoutTitle} again", layoutCommands) with { WorkingDirectory = layoutDirectory });
		}

		steps.Add(ForCommands("Analyzers, body shapes aside, again", allButBodies) with { Watched = watched });
		steps.Add(ForCommands("Markup files", markupCommands) with { WorkingDirectory = directory });
		steps.Add(markers);

		return [.. steps.Where(static step => step.Kind != FormatStepKind.Commands || !step.Commands.IsEmpty)];
	}

	/// <summary>Restores the manifest of the solution's directory, which is the one the tool commands run in.</summary>
	private static void AddLocalTools(List<FormatStep> steps, FormatFacts facts, FormatLayout layout)
	{
		if (layout == FormatLayout.CSharpier || facts.HasMarkup)
			steps.Add(ForCommand(LocalToolsTitle, "tool", "restore") with { WorkingDirectory = GetSolutionDirectory(facts.Solution) });
	}

	/// <summary>Restores the solution once, so no <c>dotnet format</c> command of the run restores it again.</summary>
	/// <remarks>
	/// A run that formats no project runs no <c>dotnet format</c> command, so it restores nothing.
	/// </remarks>
	private static void AddRestore(List<FormatStep> steps, FormatFacts facts, ImmutableArray<FormatTarget> targets)
	{
		if (!targets.IsEmpty)
			steps.Add(ForCommand(RestoreTitle, "restore", ArgumentPath.ToProtected(facts.Solution)));
	}

	/// <summary>
	/// A whole run lays out the files of the solution's directory, as CSharpier does when it is given that directory.
	/// </summary>
	private static ImmutableArray<ImmutableArray<string>> BuildLayoutCommands(
		FormatOptions options,
		FormatFacts facts,
		FormatLayout layout,
		ImmutableArray<FormatTarget> targets
	)
	{
		if (layout == FormatLayout.None)
			return [];

		if (layout == FormatLayout.Whitespace)
			return BuildFormatCommands(targets, ["whitespace"]);

		if (options.IsWhole)
			return ToCommands("csharpier", "format", ".");

		string directory = GetSolutionDirectory(facts.Solution);

		// Each path starts with `./`, as CSharpier reads a name that starts with `@` as a response file.
		return BuildFileCommands(
			["csharpier", "format"],
			CollectLayoutFiles(facts).Select(path => ArgumentPath.ToPrefixed(ToDirectoryPath(directory, path)))
		);
	}

	private static ImmutableArray<ImmutableArray<string>> BuildMarkupCommands(FormatOptions options, FormatFacts facts)
	{
		if (!facts.HasMarkup)
			return [];

		if (options.IsWhole)
			return ToCommands(["stanza-markup", "format", ".", .. BuildMarkupExclusion(facts)]);

		return BuildMarkupFileCommands(facts, ["stanza-markup", "format", .. BuildMarkupExclusion(facts)]);
	}

	/// <summary>The selected markup files of the solution's directory, as the commands there read them.</summary>
	private static ImmutableArray<ImmutableArray<string>> BuildMarkupFileCommands(FormatFacts facts, ImmutableArray<string> command)
	{
		if (!facts.HasMarkup)
			return [];

		string directory = GetSolutionDirectory(facts.Solution);

		if (facts.MarkupScan is { IsDirectory: true } scan)
			return ToCommands([.. command, .. scan.Paths.Select(static path => $"--exclude={path}"), "--", "."]);

		// Only stanza-markup knows which files a profile key claims, including names without an extension.
		IEnumerable<string> candidates = facts.MarkupScan is { } files
			? files.Paths
			: facts.InScopeFiles.Select(path => ToDirectoryPath(directory, path));

		return BuildFileCommands([.. command, "--"], candidates.Select(ArgumentPath.ToProtected));
	}

	/// <summary>Writes a path below the directory relative to it, as a command that runs there reads it.</summary>
	private static string ToDirectoryPath(string directory, string path) => directory == "." ? path : path[(directory.Length + 1)..];
	private static string GetSolutionDirectory(string solution) => SlashPath.GetDirectory(solution) is { Length: > 0 } directory ? directory : ".";
	private static bool IsInDirectory(string directory, string path) => directory == "." || RelativePathScope.IsBelow(path, directory);

	private static ImmutableArray<ImmutableArray<string>> BuildFormatCommands(ImmutableArray<FormatTarget> targets, ImmutableArray<string> pass)
	{
		return
		[
			.. targets.Select(target =>
				(ImmutableArray<string>)["format", ArgumentPath.ToProtected(target.Path), .. pass, "--no-restore", .. target.Filter]
			),
		];
	}

	private static ImmutableArray<ImmutableArray<string>> BuildFileCommands(ImmutableArray<string> command, IEnumerable<string> paths) =>
		[.. CommandBatches.Split(paths).Select(batch => (ImmutableArray<string>)[.. command, .. batch])];

	public static bool IsSource(string path) => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

	private static ImmutableArray<string> CollectLayoutFiles(FormatFacts facts) => facts.LayoutScan?.Files ?? facts.InScopeFiles;
	private static FormatStep ForCommand(string title, params ImmutableArray<string> command) => ForCommands(title, ToCommands(command));
	private static ImmutableArray<ImmutableArray<string>> ToCommands(params ImmutableArray<string> command) => [command];

	/// <summary>A rule check of the solution, or of the changed sources, a shared one once through each view.</summary>
	private static FormatStep ForRuleCheck(string title, ImmutableArray<FormatTarget> targets, string pass, ImmutableArray<string> reportOnly)
	{
		return new FormatStep(
			Title: title,
			Kind: FormatStepKind.Diagnostics,

			Commands: BuildFormatCommands(
				targets,
				[pass, "--verify-no-changes", "--severity", "info", .. pass == "style" ? BuildStyleExclusion(reportOnly) : BuildExclusion(reportOnly)]
			),

			Watched: [],
			ChangeExitCodes: [DotnetFormatChangeExitCode],
			WorkingDirectory: RootDirectory
		);
	}

	/// <summary>
	/// The body-shape rules a run applies, which leave out the listed ones; a run with none left has no pass.
	/// </summary>
	private static ImmutableArray<ImmutableArray<string>> BuildBodyShapeCommands(ImmutableArray<FormatTarget> targets, FormatFacts facts)
	{
		ImmutableArray<string> rules = [.. BodyRules.Except(facts.ReportOnly, StringComparer.Ordinal)];
		return rules.IsEmpty ? [] : BuildFormatCommands(targets, ["analyzers", "--severity", "info", "--diagnostics", .. rules]);
	}

	/// <summary>The option that leaves the IDs out of a <c>dotnet format</c> pass, or nothing for no ID.</summary>
	private static ImmutableArray<string> BuildExclusion(IEnumerable<string> ids)
	{
		ImmutableArray<string> distinct = [.. ids.Distinct(StringComparer.Ordinal)];
		return distinct.IsEmpty ? [] : [ExcludeOption, .. distinct];
	}

	private static ImmutableArray<string> BuildStyleExclusion(ImmutableArray<string> reportOnly) => BuildExclusion([StyleExclusion, .. reportOnly]);

	/// <summary>
	/// The IDs <c>stanza-markup</c> can judge, which are the <c>ZA</c> ones, as one list for its option.
	/// </summary>
	private static ImmutableArray<string> GetMarkupRules(FormatFacts facts) =>
		[.. facts.ReportOnly.Where(static id => id.StartsWith(MarkupRulePrefix, StringComparison.Ordinal))];

	private static ImmutableArray<string> BuildMarkupExclusion(FormatFacts facts) =>
		GetMarkupRules(facts) is { IsEmpty: false } rules ? [ExcludeOption, string.Join(',', rules)] : [];

	/// <summary>
	/// Prints the findings of the markup rules a team keeps by hand, in the shape that names each rule.
	/// </summary>
	private static ImmutableArray<ImmutableArray<string>> BuildMarkupReportCommands(FormatFacts facts, bool whole)
	{
		ImmutableArray<string> rules = GetMarkupRules(facts);

		if (!facts.HasMarkup || rules.IsEmpty)
			return [];

		ImmutableArray<string> report = ["--format", "msbuild", "--diagnostics", string.Join(',', rules)];

		return whole ? ToCommands(["stanza-markup", "check", ".", .. report]) : BuildMarkupFileCommands(facts, ["stanza-markup", "check", .. report]);
	}

	/// <summary>
	/// The steps that print the findings of the listed rules, apart from the checks that fail:
	/// the rule passes of <c>dotnet format</c>, then the markup files.
	/// </summary>
	private static ImmutableArray<FormatStep> PlanReportOnly(
		FormatFacts facts,
		ImmutableArray<FormatTarget> targets,
		string directory,
		ImmutableArray<ImmutableArray<string>> markupCommands
	)
	{
		ImmutableArray<string> analyzerRules = [.. facts.ReportOnly.Where(static id => !IsStyleRule(id) && !MarkupToolRules.Contains(id))];
		ImmutableArray<string> styleRules = [.. facts.ReportOnly.Where(static id => IsStyleRule(id) && id != StyleExclusion)];

		ImmutableArray<ImmutableArray<string>> ruleCommands =
		[
			.. analyzerRules.IsEmpty
				? []
				: BuildFormatCommands(targets, ["analyzers", "--verify-no-changes", "--severity", "info", "--diagnostics", .. analyzerRules]),

			.. styleRules.IsEmpty
				? []
				: BuildFormatCommands(targets, ["style", "--verify-no-changes", "--severity", "info", "--diagnostics", .. styleRules]),
		];

		List<FormatStep> steps = [];

		if (!ruleCommands.IsEmpty)
		{
			steps.Add(
				ForReportOnly(
					title: ReportOnlyTitle,
					commands: ruleCommands,
					workingDirectory: RootDirectory,
					changeExitCodes: [DotnetFormatChangeExitCode]
				)
			);
		}

		if (!markupCommands.IsEmpty)
		{
			steps.Add(
				ForReportOnly(
					title: ReportOnlyMarkupTitle,
					commands: markupCommands,
					workingDirectory: directory,

					// Without --strict, stanza-markup exits with 2 only when it fails, never for a finding.
					changeExitCodes: [ToolHost.NeedsFormattingExitCode]
				)
			);
		}

		return [.. steps];
	}

	private static bool IsStyleRule(string id) => id.StartsWith(StyleRulePrefix, StringComparison.Ordinal);

	/// <summary>
	/// A listed finding passes the check, but a command that exits with an unexpected code ends the run.
	/// </summary>
	private static FormatStep ForReportOnly(
		string title,
		ImmutableArray<ImmutableArray<string>> commands,
		string workingDirectory,
		ImmutableArray<int> changeExitCodes
	)
	{
		return new(
			Title: title,
			Kind: FormatStepKind.ReportOnly,
			Commands: commands,
			Watched: [],
			ChangeExitCodes: changeExitCodes,
			WorkingDirectory: workingDirectory
		);
	}

	private static FormatStep ForCommands(string title, ImmutableArray<ImmutableArray<string>> commands) =>
		new(Title: title, Kind: FormatStepKind.Commands, Commands: commands, Watched: [], ChangeExitCodes: [], WorkingDirectory: RootDirectory);

	/// <summary>The layout check: CSharpier in the solution directory or the whitespace pass, or none.</summary>
	private static FormatStep? ForLayoutCheck(
		FormatLayout layout,
		string directory,
		ImmutableArray<ImmutableArray<string>> commands,
		ImmutableArray<string> scope
	)
	{
		return layout switch
		{
			FormatLayout.CSharpier => ForCommands(SourceLayoutTitle, commands) with
			{
				Kind = FormatStepKind.SourceLayout,
				ChangeExitCodes = [CSharpierChangeExitCode],
				WorkingDirectory = directory,
				Scope = scope,
			},

			FormatLayout.Whitespace => ForCommands("Whitespace", commands) with { ChangeExitCodes = [DotnetFormatChangeExitCode] },
			_ => null,
		};
	}

	private static FormatStep ForMarkupCheck(string directory, ImmutableArray<ImmutableArray<string>> commands)
	{
		return ForCommands("Markup files", commands) with
		{
			Kind = FormatStepKind.Markup,
			ChangeExitCodes = [ToolHost.NeedsFormattingExitCode, ToolHost.FailedExitCode],
			WorkingDirectory = directory,
		};
	}

	private static FormatStep ForCheck(string title, FormatStepKind kind) =>
		new(Title: title, Kind: kind, Commands: [], Watched: [], ChangeExitCodes: [], WorkingDirectory: RootDirectory);
}
