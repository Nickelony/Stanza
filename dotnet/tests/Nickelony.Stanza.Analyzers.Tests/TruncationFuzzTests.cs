using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests;

/// <summary>Cuts the fixtures of these tests short, where a user's file stops mid-edit.</summary>
[TestClass]
public sealed class TruncationFuzzTests
{
	// Every Nth fixture is cut at this many evenly spaced offsets, so the default run stays brief.
	private const int FixtureStride = 6;
	private const int CutsPerFixture = 6;

	// The cuts grow with the fixtures and not with the seed count, and they take about 30 minutes, so the limit is fixed and stands well above that.
	private const int MaxSoakMilliseconds = 3_600_000;

	// A batch is one project, and the cuts of a fixture declare the same types, so its cost climbs steeply with the count.
	private const int BatchSources = 100;

	[TestMethod]
	public async Task NoAnalyzerOrFixThrowsOnASampleOfFixturesCutShort()
	{
		string[] fixtures = ReadFixtures();

		Assert.IsNotEmpty(fixtures, "No fixture was read, so nothing was cut.");

		List<string> cuts = [];

		for (int index = 0; index < fixtures.Length; index += FixtureStride)
		{
			string fixture = fixtures[index];

			for (int cut = 1; cut <= CutsPerFixture; cut++)
				cuts.Add(fixture[..(fixture.Length * cut / (CutsPerFixture + 1))]);
		}

		foreach (string[] batch in cuts.Chunk(BatchSources))
			await SurviveAsync(batch);
	}

	[TestMethod]
	[TestCategory("Soak")]
	[Timeout(MaxSoakMilliseconds)]
	public async Task NoAnalyzerOrFixThrowsOnAnyFixtureCutAtAnyOffset()
	{
		_ = SoakRun.ReadCountOrSkip($"Set {SoakRun.Variable} to run every cut of every fixture.");

		List<string> batch = [];

		foreach (string fixture in ReadFixtures())
		{
			for (int length = 1; length < fixture.Length; length++)
			{
				batch.Add(fixture[..length]);

				if (batch.Count < BatchSources)
					continue;

				await SurviveAsync(batch);

				batch.Clear();
			}
		}

		if (batch.Count > 0)
			await SurviveAsync(batch);
	}

	// Each batch gets the budget of a whole test, so the time of a run grows with the fixtures and not against the budget.
	private static async Task SurviveAsync(IReadOnlyList<string> batch)
	{
		HarnessBudget.Restart();
		await RoslynTestHarness.AssertSurvivesAsync(batch);
	}

	// A fixture is a raw string literal of these tests that reads as a type or a namespace.
	private static string[] ReadFixtures()
	{
		string directory = RepositoryPaths.Below(
			"dotnet",
			"tests",
			"Nickelony.Stanza.Analyzers.Tests"
		);

		return
		[
			.. RepositoryFiles
				.Under(directory, "*.cs")
				.SelectMany(file =>
					CSharpSyntaxTree
						.ParseText(File.ReadAllText(file))
						.GetRoot()
						.DescendantTokens()
						.Where(token =>
							token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)
							|| token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken)
						)
						.Select(token => token.ValueText)
				)
				.Where(text =>
					text.Contains("class ", StringComparison.Ordinal)
					|| text.Contains("struct ", StringComparison.Ordinal)
					|| text.Contains("record ", StringComparison.Ordinal)
					|| text.Contains("interface ", StringComparison.Ordinal)
					|| text.Contains("namespace ", StringComparison.Ordinal)
				)
				.Distinct(StringComparer.Ordinal)
				.Order(StringComparer.Ordinal),
		];
	}
}
