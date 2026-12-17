using System;
using Microsoft.CodeAnalysis;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Two rules that judge one gap or construct in opposite ways; the file picks the half that reports.</summary>
/// <param name="First">One half of the pair.</param>
/// <param name="Second">The other half.</param>
/// <param name="DefaultHalf">The owner when no line enables a half, or when both lines come from one source.</param>
internal sealed record RulePair(DiagnosticDescriptor First, DiagnosticDescriptor Second, DiagnosticDescriptor DefaultHalf)
{
	public DiagnosticDescriptor GetOtherHalf(string ruleId)
	{
		if (string.Equals(ruleId, First.Id, StringComparison.Ordinal))
			return Second;

		return string.Equals(ruleId, Second.Id, StringComparison.Ordinal)
			? First
			: throw new ArgumentException($"{ruleId} is not a half of this pair.", nameof(ruleId));
	}
}
