using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers;

/// <summary>The analyzer options of a survey run, which carry the counts of the places found followed.</summary>
/// <remarks>
/// Only the code that finds a place followed asks for this type, so a host run counts nothing.
/// </remarks>
internal sealed class SurveyOptions(AnalyzerOptions options) : AnalyzerOptions(options.AdditionalFiles, options.AnalyzerConfigOptionsProvider)
{
	private readonly Dictionary<string, int> _followed = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> _receivers = new(StringComparer.Ordinal);

	/// <summary>The places of each rule, by rule ID, that already follow it.</summary>
	public IReadOnlyDictionary<string, int> Followed => _followed;

	/// <summary>The calls of each receiver, by the name a chain starts from.</summary>
	public IReadOnlyDictionary<string, int> Receivers => _receivers;

	/// <summary>Counts one place that follows the rule.</summary>
	public void AddFollowed(string ruleId) => _followed[ruleId] = _followed.TryGetValue(ruleId, out int count) ? count + 1 : 1;

	/// <summary>Counts one call of the receiver.</summary>
	public void AddCall(string receiver) => _receivers[receiver] = _receivers.TryGetValue(receiver, out int count) ? count + 1 : 1;
}
