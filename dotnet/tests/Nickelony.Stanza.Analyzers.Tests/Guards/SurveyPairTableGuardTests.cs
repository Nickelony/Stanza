using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>
/// Guards the copy of the pair table that <c>dotnet/survey.ps1</c> carries, because the script runs
/// from a user's own directory and cannot read the page.
/// </summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class SurveyPairTableGuardTests
{
	private const string PairSection = "## Pairs and their default halves";

	// The here-string of the script that holds one pair to a line, first half then second half.
	[GeneratedRegex(
		@"\$pairTable = @'\r?\n(?<table>.*?)\r?\n'@",
		RegexOptions.CultureInvariant | RegexOptions.Singleline
	)]
	private static partial Regex ScriptTable();

	[GeneratedRegex(@"^(?<first>ZA\d{4}) (?<second>ZA\d{4})$", RegexOptions.CultureInvariant)]
	private static partial Regex ScriptRow();

	[GeneratedRegex(@"\[(?<id>ZA\d{4})\]", RegexOptions.CultureInvariant)]
	private static partial Regex LinkedRule();

	[GeneratedRegex(@"^(?<id>ZA\d{4})\s", RegexOptions.CultureInvariant)]
	private static partial Regex LevelRow();

	[TestMethod]
	public void TheSurveyScriptHoldsTheAnalyzerPairsOfThePageInTheOrderOfThePage()
	{
		string[] levelRules =
		[
			.. File.ReadLines(
					RepositoryPaths.Below(
						"dotnet",
						"src",
						"Nickelony.Stanza.Analyzers.Package",
						"levels.txt"
					)
				)
				.Select(static line => LevelRow().Match(line))
				.Where(static match => match.Success)
				.Select(static match => match.Groups["id"].Value),
		];

		string page = File.ReadAllText(
				RepositoryPaths.Below("docs", "csharp", "Which-rule-owns-which-gap.md")
			)
			.ReplaceLineEndings("\n");

		int start = page.IndexOf($"\n{PairSection}\n", StringComparison.Ordinal);

		Assert.IsGreaterThanOrEqualTo(0, start, $"The page has no section '{PairSection}'.");

		int end = page.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
		string section = end < 0 ? page[start..] : page[start..end];

		// The levels hold no markup rule, so the pairs of stanza-markup are not surveyed, and a pair needs both halves in a level.
		string[] expected =
		[
			.. section
				.Split('\n')
				.Where(static line => line.StartsWith("| ", StringComparison.Ordinal))
				.Select(static line => LinkedRule().Matches(line.Split('|')[2]))
				.Where(static matches => matches.Count == 2)
				.Select(static matches =>
					(First: matches[0].Groups["id"].Value, Second: matches[1].Groups["id"].Value)
				)
				.Where(pair => levelRules.Contains(pair.First) && levelRules.Contains(pair.Second))
				.Select(static pair => $"{pair.First} {pair.Second}"),
		];

		Assert.IsNotEmpty(
			expected,
			"The page holds no pair of the analyzer, so the comparison below reads nothing."
		);

		string script = File.ReadAllText(RepositoryPaths.Below("dotnet", "survey.ps1"));
		Match table = ScriptTable().Match(script);

		Assert.IsTrue(table.Success, "survey.ps1 has no `$pairTable` here-string.");

		string[] carried =
		[
			.. table
				.Groups["table"]
				.Value.ReplaceLineEndings("\n")
				.Split('\n')
				.Select(static row => row.Trim())
				.Where(static row => row.Length > 0),
		];

		Assert.IsTrue(
			carried.All(static row => ScriptRow().IsMatch(row)),
			"A row of the pair table of survey.ps1 is not two rule IDs."
		);

		Assert.AreEqual(
			string.Join('\n', expected),
			string.Join('\n', carried),

			"The pair table of survey.ps1 differs from the pairs of docs/csharp/Which-rule-owns-which-gap.md "
				+ "that the analyzer levels hold: add the pair to both, with the first half of the page first."
		);
	}
}
