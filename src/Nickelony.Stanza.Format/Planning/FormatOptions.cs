using System.Collections.Immutable;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>The options of a run; a <see langword="null"/> layout leaves the choice to the manifest.</summary>
/// <remarks>
/// A ref in <paramref name="Since"/> scopes the run, a check too, to the files changed from that ref.
/// </remarks>
internal sealed record FormatOptions(bool All, bool Check, string Path, FormatLayout? Layout, string? Since = null)
{
	/// <summary>The paths of <c>--include</c> as written, which keep the run to the files below them.</summary>
	public ImmutableArray<string> Includes { get; init; } = [];

	/// <summary>Whether the run reads the files git reports as changed, from HEAD or from the ref.</summary>
	public bool ReadsChanges => Since is not null || !(All || Check);

	/// <summary>
	/// Whether the run reads the whole solution and repository, as neither the changes nor an include scope it.
	/// </summary>
	public bool IsWhole => !ReadsChanges && Includes.IsEmpty;
}
