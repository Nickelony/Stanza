using System.Collections.Immutable;

namespace Nickelony.Stanza.Format.Planning;

/// <summary>CSharpier checks the original files even if restore creates others, and can report an empty scan.</summary>
internal sealed record LayoutSelection(ImmutableArray<string> Files, bool ReportEmpty);
