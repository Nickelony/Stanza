using System.Collections.Immutable;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>What the repository holds; each path is relative to its root and written with forward slashes.</summary>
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
);
