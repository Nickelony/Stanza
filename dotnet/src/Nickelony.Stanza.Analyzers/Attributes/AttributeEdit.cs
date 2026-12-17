using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Attributes;

/// <summary>One change that joins or splits attribute lists, with the span it reports at.</summary>
internal readonly record struct AttributeEdit(TextChange Change, TextSpan Anchor) : IAnchoredEdit;
