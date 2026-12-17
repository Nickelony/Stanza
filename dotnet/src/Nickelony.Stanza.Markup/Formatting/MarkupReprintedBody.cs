using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Markup.Formatting;

internal sealed record MarkupReprintedBody(MarkupSpan Span, string Text, int LineIndex);
