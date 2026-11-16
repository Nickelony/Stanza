namespace Nickelony.Stanza.Markup.Core.Options;

/// <summary>
/// A profile's policies: what counts as multi-line, what is skipped, and whether HTML end tags are kept.
/// </summary>
internal readonly record struct MarkupPolicy(bool ContainersOnly, bool SkipsPropertyElements = false, bool KeepsHtmlEndTags = false);
