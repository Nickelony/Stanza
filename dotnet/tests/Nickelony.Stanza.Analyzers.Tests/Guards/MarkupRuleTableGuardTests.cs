using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Guards the markup rule table against the descriptors and pairs.</summary>
[TestClass]
public sealed class MarkupRuleTableGuardTests
{
	[TestMethod]
	public void TheTableHoldsEachMarkupRuleOnce()
	{
		Assert.AreSequenceEqual(
			TestRuleSets.MarkupRules,
			MarkupRuleTable.Entries.Select(static entry => entry.Id),
			SequenceOrder.InAnyOrder
		);
	}

	[TestMethod]
	public void EveryMarkupDescriptorShipsOff()
	{
		// The tool defaults are the table's alone: a descriptor that shipped on would put a rule in the None level.
		DiagnosticDescriptor[] on =
		[
			.. RoslynTestHarness
				.AllAnalyzers.Select(static analyzer => analyzer.SupportedDiagnostics.Single())
				.Where(static descriptor =>
					MarkupRuleTable.Find(descriptor.Id) is not null && descriptor.IsEnabledByDefault
				),
		];

		Assert.IsEmpty(on, string.Join(", ", on.Select(static descriptor => descriptor.Id)));
	}

	[TestMethod]
	public void TheAnalyzerPairsAreTheTablePairs()
	{
		List<string> problems = [];

		foreach (MarkupRuleEntry entry in MarkupRuleTable.Entries)
		{
			RulePair? pair = StanzaRules.Find(entry.Id)?.Pair;
			string? partner = pair?.GetOtherHalf(entry.Id).Id;

			if (partner != entry.Partner)
			{
				problems.Add(
					$"{entry.Id} pairs with {partner ?? "no rule"} in the analyzer and {entry.Partner ?? "no rule"} in the table."
				);
			}

			if (pair is not null && pair.DefaultHalf.Id == entry.Id ^ entry.IsDefaultHalf)
			{
				problems.Add(
					$"{entry.Id} is the default half in one of the analyzer and the table only."
				);
			}
		}

		Assert.IsEmpty(problems, string.Join("\n", problems));
	}

	[TestMethod]
	public void APairHasOneDefaultHalfAndOneToolDefaultAtMost()
	{
		foreach (
			MarkupRuleEntry entry in MarkupRuleTable.Entries.Where(static entry =>
				entry.Partner is not null
			)
		)
		{
			MarkupRuleEntry partner = MarkupRuleTable.Find(entry.Partner!)!.Value;

			Assert.AreEqual(
				entry.Id,
				partner.Partner,
				$"{entry.Id} and {partner.Id} do not name each other."
			);

			Assert.AreNotEqual(
				entry.IsDefaultHalf,
				partner.IsDefaultHalf,
				$"{entry.Id} and {partner.Id} need one default half."
			);

			Assert.IsFalse(
				entry.IsToolDefault && partner.IsToolDefault,
				$"{entry.Id} and {partner.Id} are both tool defaults."
			);
		}
	}
}
