using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Harness;

internal static class RuleStates
{
	internal const string Category = "RuleStates";

	internal static IEnumerable<(string Enabled, bool CrLf)> BuildRows(
		DiagnosticDescriptor[] candidates
	)
	{
		bool exhaustive =
			int.TryParse(
				s: Environment.GetEnvironmentVariable(SoakRun.Variable),
				style: NumberStyles.None,
				provider: CultureInfo.InvariantCulture,
				result: out int count
			)
			&& count > 0;

		return BuildMasks(candidates, exhaustive)
			.Select(
				(mask, index) =>
					(
						string.Join(
							",",

							candidates
								.Where((_, bit) => (mask & (1 << bit)) != 0)
								.Select(rule => rule.Id)
						),

						index % 2 != 0
					)
			);
	}

	// Every triple sees every combination through the extremes, each rule alone and each rule alone off.
	// Isolate each edge too, and exercise the rules a reader consults together without unrelated rules.
	internal static IEnumerable<int> BuildMasks(DiagnosticDescriptor[] candidates, bool exhaustive)
	{
		ArgumentOutOfRangeException.ThrowIfGreaterThan(candidates.Length, 30);

		int count = 1 << candidates.Length;

		if (exhaustive)
			return Enumerable.Range(0, count);

		int all = count - 1;
		SortedSet<int> masks = [0, all];

		for (int bit = 0; bit < candidates.Length; bit++)
		{
			int alone = 1 << bit;

			_ = masks.Add(alone);
			_ = masks.Add(all ^ alone);

			StanzaRule? reader = StanzaRules.All.FirstOrDefault(rule =>
				rule.Descriptor == candidates[bit]
			);

			if (reader is null)
				continue;

			int together = alone;

			for (int other = 0; other < candidates.Length; other++)
			{
				DiagnosticDescriptor target = candidates[other];

				if (
					!reader.ReadsStateOf(target)
					&& reader.Pair?.First != target
					&& reader.Pair?.Second != target
				)
				{
					continue;
				}

				_ = masks.Add(alone | (1 << other));
				together |= 1 << other;
			}

			_ = masks.Add(together);
			_ = masks.Add(all ^ together);
		}

		return masks;
	}

	internal static DiagnosticDescriptor[] ReadEnabled(
		DiagnosticDescriptor[] candidates,
		string enabled
	)
	{
		string[] ids = enabled.Split(',');
		return [.. candidates.Where(rule => ids.Contains(rule.Id))];
	}
}
