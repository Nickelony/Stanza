namespace Nickelony.Stanza.Analyzers.Braces;

/// <summary>Where the braces of one body go.</summary>
internal readonly struct BraceInsertion(string indentation, int openPosition, int bodyPosition, int closePosition, bool standsDeeper)
{
	/// <summary>The indentation of the header, which both braces take.</summary>
	public string Indentation { get; } = indentation;

	/// <summary>The end of the line the header ends on.</summary>
	public int OpenPosition { get; } = openPosition;

	/// <summary>The start of the first line of the body, or of the comment above it.</summary>
	public int BodyPosition { get; } = bodyPosition;

	/// <summary>The end of the body, with the comment that trails it.</summary>
	public int ClosePosition { get; } = closePosition;

	/// <summary>Whether the body is indented deeper than its header.</summary>
	public bool StandsDeeper { get; } = standsDeeper;
}
