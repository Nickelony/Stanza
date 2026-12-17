using System.Collections.Generic;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Markup.Collection;

/// <summary>A file to lay out, with the length the scan listed for it, if the listing carried one.</summary>
internal sealed record MarkupInput(
	string Path,
	string ListedPath,
	MarkupOptions Options,
	IReadOnlyDictionary<string, string> Values,
	DocLayoutOptions? ReprintLayout,
	long? Length
);
