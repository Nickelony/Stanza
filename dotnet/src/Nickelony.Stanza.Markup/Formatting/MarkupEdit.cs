using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Markup.Formatting;

internal sealed record MarkupEdit(MarkupChange Change, int Line, string Message, string Id, int Column = MarkupFailure.FirstColumn);
