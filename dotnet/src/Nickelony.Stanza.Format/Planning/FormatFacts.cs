using System.Collections.Immutable;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>The paths a run selects, with forward slashes and relative to the repository root unless stated.</summary>
/// <remarks>
/// A whole run selects no file. A selected file is in scope in the solution's directory or when a project compiles it.
/// </remarks>
internal sealed record FormatFacts(
	string Solution,
	bool HasMarkup,
	ImmutableArray<string> SelectedFiles,
	ImmutableArray<string> InScopeFiles,
	ImmutableArray<string> SkippedSources,
	ImmutableArray<CompiledFile> CompiledFiles
)
{
	/// <summary>Compiled sources left after filtering a whole run, including those git ignores.</summary>
	public ImmutableArray<string> SolutionSources { get; init; }

	/// <summary>The layout files below the solution, which git can ignore even when CSharpier reads them.</summary>
	public LayoutSelection? LayoutScan { get; init; }

	/// <summary>The markup selection relative to the solution directory, where the child runs.</summary>
	public MarkupSelection? MarkupScan { get; init; }

	/// <summary>
	/// The IDs of the diagnostics whose fixes no pass applies, which a check reports apart and never fails on.
	/// </summary>
	public ImmutableArray<string> ReportOnly { get; init; } = [];
}
