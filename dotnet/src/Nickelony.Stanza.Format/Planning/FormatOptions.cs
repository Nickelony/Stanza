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
	public ImmutableArray<string> Excludes { get; init; } = [];

	/// <summary>Whether a write run first resets the blank lines of its sources.</summary>
	/// <seealso href="https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md#reset"/>
	public bool Reset { get; init; }

	/// <summary>Whether the run reads the files git reports as changed, from HEAD or from the ref.</summary>
	public bool ReadsChanges => Since is not null || !(All || Check);

	/// <summary>A link below the repository root makes a whole run select files explicitly.</summary>
	public bool FilterLinks { get; init; }

	/// <summary>Whether the run reads the whole solution and repository, without a change or path filter.</summary>
	public bool IsWhole => !ReadsChanges && Includes.IsEmpty && Excludes.IsEmpty && !FilterLinks;

	/// <summary>
	/// Whether exclusions narrow a solution run whose sources and markup can include files git ignores.
	/// </summary>
	public bool FiltersWhole => !ReadsChanges && Includes.IsEmpty && (!Excludes.IsEmpty || FilterLinks);
}
