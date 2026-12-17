using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>
/// Guards the table of settings that pick a variant, which <c>dotnet/survey.ps1</c> carries because
/// the script runs from a user's own directory and cannot read the option pages.
/// </summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class SurveyVariantTableGuardTests
{
	// The here-strings of the script that hold one setting or one pair to a line.
	[GeneratedRegex(
		@"\$variantTable = @'\r?\n(?<table>.*?)\r?\n'@",
		RegexOptions.CultureInvariant | RegexOptions.Singleline
	)]
	private static partial Regex ScriptVariantTable();

	[GeneratedRegex(
		@"\$pairTable = @'\r?\n(?<table>.*?)\r?\n'@",
		RegexOptions.CultureInvariant | RegexOptions.Singleline
	)]
	private static partial Regex ScriptPairTable();

	[GeneratedRegex(
		@"^(?<key>stanza_[a-z_]+) (?<values>[a-z_-]+(?:,[a-z_-]+)+) (?<rules>ZA\d{4}(?:,ZA\d{4})*)(?: alone)?$",
		RegexOptions.CultureInvariant
	)]
	private static partial Regex ScriptVariantRow();

	[GeneratedRegex(@"ZA\d{4}", RegexOptions.CultureInvariant)]
	private static partial Regex RuleId();

	[GeneratedRegex(
		@"^Default: `(?<value>[a-z_-]+)`\.",
		RegexOptions.CultureInvariant | RegexOptions.Multiline
	)]
	private static partial Regex PageDefault();

	[GeneratedRegex(
		@"^\|\s*`(?<value>[a-z_-]+)`\s*\|",
		RegexOptions.CultureInvariant | RegexOptions.Multiline
	)]
	private static partial Regex PageValue();

	[GeneratedRegex(@"^(?<id>ZA\d{4})\s", RegexOptions.CultureInvariant)]
	private static partial Regex LevelRow();

	// The paragraph of an option page that names the rules reading the key, from its `Read by` line to the next blank line.
	[GeneratedRegex(
		@"^Read by .*?(?:\n\n|\z)",
		RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.Singleline
	)]
	private static partial Regex PageReaders();

	private sealed record VariantRow(string Key, string[] Values, string[] Rules);

	[TestMethod]
	public void TheSurveyScriptHoldsEachVariantKeyWithTheDefaultTheValuesAndTheRulesOfItsPage()
	{
		VariantRow[] rows = ReadVariantRows();

		foreach (VariantRow row in rows)
		{
			string page = File.ReadAllText(
					RepositoryPaths.Below("docs", "csharp", "options", $"{row.Key}.md")
				)
				.ReplaceLineEndings("\n");

			Match defaultMatch = PageDefault().Match(page);

			Assert.IsTrue(
				defaultMatch.Success,
				$"The page of {row.Key} has no `Default: ` line with one value."
			);

			Assert.AreEqual(
				defaultMatch.Groups["value"].Value,
				row.Values[0],
				$"{row.Key} starts with {row.Values[0]} in the variant table of survey.ps1, but its page says the default is {defaultMatch.Groups["value"].Value}."
			);

			string[] pageValues =
			[
				.. PageValue()
					.Matches(page)
					.Select(static match => match.Groups["value"].Value)
					.Order(StringComparer.Ordinal),
			];

			Assert.AreEqual(
				string.Join(',', pageValues),
				string.Join(',', row.Values.Order(StringComparer.Ordinal)),
				$"{row.Key} takes other values in the variant table of survey.ps1 than its page lists: add the value to both, with the default first."
			);

			Match readers = PageReaders().Match(page);

			Assert.IsTrue(readers.Success, $"The page of {row.Key} has no `Read by ` paragraph.");

			string[] pageRules =
			[
				.. RuleId()
					.Matches(readers.Value)
					.Select(static match => match.Value)
					.Distinct()
					.Order(StringComparer.Ordinal),
			];

			Assert.AreEqual(
				string.Join(',', pageRules),
				string.Join(',', row.Rules.Order(StringComparer.Ordinal)),
				$"{row.Key} changes other rules in the variant table of survey.ps1 than its page says read it: list the rule on the page and in the table."
			);
		}
	}

	[TestMethod]
	public void NoRuleOfTheVariantTableIsHalfOfAPairAndEachBelongsToALevel()
	{
		HashSet<string> levelRules =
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

		Match pairTable = ScriptPairTable()
			.Match(File.ReadAllText(RepositoryPaths.Below("dotnet", "survey.ps1")));

		Assert.IsTrue(pairTable.Success, "survey.ps1 has no `$pairTable` here-string.");

		HashSet<string> pairHalves =
		[
			.. RuleId()
				.Matches(pairTable.Groups["table"].Value)
				.Select(static match => match.Value),
		];

		foreach (VariantRow row in ReadVariantRows())
		{
			foreach (string rule in row.Rules)
			{
				Assert.Contains(
					rule,
					levelRules,
					$"{row.Key} names {rule} in the variant table of survey.ps1, which no level holds."
				);

				Assert.DoesNotContain(
					rule,
					pairHalves,
					$"{row.Key} names {rule} in the variant table of survey.ps1, but {rule} is half of a pair, which the builds of the values would count twice."
				);
			}
		}
	}

	private static VariantRow[] ReadVariantRows()
	{
		Match table = ScriptVariantTable()
			.Match(File.ReadAllText(RepositoryPaths.Below("dotnet", "survey.ps1")));

		Assert.IsTrue(table.Success, "survey.ps1 has no `$variantTable` here-string.");

		string[] carried =
		[
			.. table
				.Groups["table"]
				.Value.ReplaceLineEndings("\n")
				.Split('\n')
				.Select(static row => row.Trim())
				.Where(static row => row.Length > 0),
		];

		Assert.IsNotEmpty(carried, "The variant table of survey.ps1 holds no row.");

		Assert.IsTrue(
			carried.All(static row => ScriptVariantRow().IsMatch(row)),
			"A row of the variant table of survey.ps1 is not a key, its values and its rules."
		);

		VariantRow[] rows =
		[
			.. carried
				.Select(static row => ScriptVariantRow().Match(row))
				.Select(static match => new VariantRow(
					match.Groups["key"].Value,
					match.Groups["values"].Value.Split(','),
					match.Groups["rules"].Value.Split(',')
				)),
		];

		Assert.HasCount(
			rows.Select(static row => row.Key).Distinct().Count(),
			rows,
			"A key is in the variant table of survey.ps1 twice."
		);

		return rows;
	}
}
