using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests;

[TestClass]
public sealed class RuleStateTests
{
	[TestMethod]
	public void TheSampleCoversEveryTripleAndTheSoakRestoresEveryCombination()
	{
		DiagnosticDescriptor[] rules = TestRuleSets.RunRules;

		int[] sample = [.. RuleStates.BuildMasks(rules, exhaustive: false)];
		int[] soak = [.. RuleStates.BuildMasks(rules, exhaustive: true)];

		Assert.AreSequenceEqual(Enumerable.Range(0, 1 << rules.Length), soak);
		Assert.IsLessThan(soak.Length, sample.Length);
		Assert.AreSequenceEqual(sample.Distinct().Order(), sample);
		Assert.Contains(0, sample);
		Assert.Contains(soak[^1], sample);

		for (int first = 0; first < rules.Length; first++)
		{
			for (int second = 0; second < first; second++)
			{
				for (int third = 0; third < second; third++)
				{
					int triple = (1 << first) | (1 << second) | (1 << third);

					Assert.AreSequenceEqual(
						soak.Select(mask => mask & triple).Distinct().Order(),
						sample.Select(mask => mask & triple).Distinct().Order(),
						$"{rules[first].Id}, {rules[second].Id}, {rules[third].Id}"
					);
				}
			}
		}
	}

	[TestMethod]
	public void TheSampleIsolatesDeferralsReadsAndPairsAndKeepsAReadersNeighborsTogether()
	{
		DiagnosticDescriptor[] rules =
		[
			DiagnosticDescriptors.SeparateDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateAwaitRuns,
			DiagnosticDescriptors.SeparateMultiLineSwitchSections,
			DiagnosticDescriptors.KeepMultiLineSwitchSectionsTogether,
			DiagnosticDescriptors.ShortenLongMember,
		];

		int[] sample = [.. RuleStates.BuildMasks(rules, exhaustive: false)];

		Assert.Contains(0b000011, sample, "Declaration runs defer to multi-line constructs.");
		Assert.Contains(0b000101, sample, "Declaration runs read await runs.");
		Assert.Contains(0b000111, sample, "The reader needs both neighbors together.");
		Assert.Contains(0b011000, sample, "The switch section rules form a pair.");

		Assert.DoesNotContain(
			0b100001,
			sample,
			"The length rule shares no gap with declaration runs."
		);
	}

	[TestMethod]
	public void EachRowNamesTheRulesItEnablesAndTheLineEndingsStayBalanced()
	{
		DiagnosticDescriptor[] rules = TestRuleSets.RunRules;
		(string Enabled, bool CrLf)[] rows = [.. RuleStates.BuildRows(rules)];

		Assert.AreSequenceEqual(rows, RuleStates.BuildRows(rules));
		Assert.IsLessThanOrEqualTo(1, Math.Abs(rows.Sum(row => row.CrLf ? 1 : -1)));

		foreach ((string enabled, _) in rows)
		{
			DiagnosticDescriptor[] selected = RuleStates.ReadEnabled(rules, enabled);
			Assert.AreEqual(enabled, string.Join(",", selected.Select(rule => rule.Id)));
		}
	}
}
