using System.Collections.Immutable;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>A directory with exclusions, or a list of files when the scan cannot use the same exclusions.</summary>
internal sealed record MarkupSelection(bool IsDirectory, ImmutableArray<string> Paths, bool ReportEmpty = false);
