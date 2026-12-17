using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Guards that the pages, the readmes and the tracking rows agree with the code.</summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class RuleDocumentationGuardTests
{
	// Every guard that reads a link to the site waits on this one reading of its pages.
	private static readonly Lazy<Dictionary<string, string>> s_sitePages = new(ReadSitePages);

	// The markup rules `stanza-markup` applies unless a file disables them, though the analyzer ships them off.
	private static readonly string[] s_appliedByMarkupTool = ["ZA2001", "ZA2006", "ZA2007"];

	/// <summary>The keys that only the tools read, which the readme table omits.</summary>
	private static readonly string[] s_toolOnlyKeys =
	[
		OptionKeys.MarkupEnabled,
		OptionKeys.MarkupProfile,
		OptionKeys.MarkupDocReprint,
		OptionKeys.FormatReportOnly,
	];

	[TestMethod]
	public void ThePairTableNamesEachPairAndItsDefaultHalf()
	{
		string[] rows =
		[
			.. File.ReadLines(
					RepositoryPaths.Below("docs", "csharp", "Which-rule-owns-which-gap.md")
				)
				.SkipWhile(line => line != "## Pairs and their default halves")
				.Skip(1)
				.TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
				.Where(line => line.StartsWith("| ", StringComparison.Ordinal))
				.Skip(2),
		];

		RulePair[] pairs =
		[
			.. StanzaRules.All.Select(rule => rule.Pair).OfType<RulePair>().Distinct(),
		];

		Assert.HasCount(pairs.Length, rows, "The pair table does not hold one row for each pair.");

		foreach (RulePair pair in pairs)
		{
			string? row = rows.SingleOrDefault(line =>
				line.Contains($"[{pair.First.Id}]", StringComparison.Ordinal)
				&& line.Contains($"[{pair.Second.Id}]", StringComparison.Ordinal)
			);

			Assert.IsNotNull(
				row,
				$"The pair table has no row for {pair.First.Id} and {pair.Second.Id}."
			);

			string owners = row.Split('|')[3].Trim();

			Assert.StartsWith(
				$"`{pair.DefaultHalf.Id}`",
				owners,
				$"The pair table names another default half for {pair.First.Id}."
			);
		}
	}

	[TestMethod]
	public void EveryHelpLinkOpensItsRulePageOnGitHub()
	{
		string docs = $"{ReadRepositoryUrl()}/blob/main/docs";

		HashSet<string> pages = RepositoryPaths
			.RulePages("ZA*.md")
			.ToHashSet(StringComparer.Ordinal);

		foreach (DiagnosticAnalyzer analyzer in ListedAnalyzers())
		{
			DiagnosticDescriptor descriptor = analyzer.SupportedDiagnostics.Single();

			string fileName = $"{PageName(descriptor)}.md";
			string product = TestRuleSets.MarkupRules.Contains(descriptor.Id) ? "markup" : "csharp";
			string path = RepositoryPaths.Below("docs", product, "rules", fileName);

			Assert.Contains(
				path,
				pages,
				$"{descriptor.Id} has no page with the exact name {fileName}."
			);

			Assert.AreEqual(
				$"{docs}/{product}/rules/{Uri.EscapeDataString(fileName)}",
				descriptor.HelpLinkUri,
				$"{descriptor.Id} does not link to its rule page."
			);

			Assert.AreEqual(
				$"# {descriptor.Id} - {descriptor.Title}",
				File.ReadLines(path).First(),
				$"{descriptor.Id} does not open its page with the heading of its ID and title."
			);
		}
	}

	[TestMethod]
	public void TheBlankLineResetLinksToTheResetSwitch()
	{
		Assert.AreEqual(
			$"{ReadRepositoryUrl()}/blob/main/docs/csharp/Format-command-reference.md#reset",
			DiagnosticDescriptors.ResetBlankLines.HelpLinkUri
		);
	}

	private static IEnumerable<DiagnosticAnalyzer> ListedAnalyzers()
	{
		return RoslynTestHarness.AllAnalyzers.Where(analyzer =>
			TestRuleSets.IsListed(analyzer.SupportedDiagnostics.Single().Id)
		);
	}

	private static string PageName(DiagnosticDescriptor descriptor) =>
		$"{descriptor.Id}-{descriptor.Title.ToString(CultureInfo.InvariantCulture).Replace(' ', '-')}";

	[TestMethod]
	public void EveryRulePageStatesTheTierItsDescriptorShipsIn()
	{
		foreach (DiagnosticAnalyzer analyzer in ListedAnalyzers())
		{
			DiagnosticDescriptor descriptor = analyzer.SupportedDiagnostics.Single();
			string path = RepositoryPaths.RulePage($"{PageName(descriptor)}.md");

			Assert.IsTrue(File.Exists(path), $"{descriptor.Id} has no page at {path}.");

			string[] prose =
			[
				.. File.ReadLines(path)
					.SkipWhile(line => !line.StartsWith("# ", StringComparison.Ordinal))
					.Skip(1)
					.Where(line => line.Length != 0)
					.Take(1),
			];

			Assert.HasCount(1, prose, $"{descriptor.Id} has no prose under its heading.");

			Assert.AreEqual(
				TierLine(descriptor),
				prose[0],
				$"{descriptor.Id} does not open with the tier it ships in, alone on its line."
			);
		}
	}

	private static string TierLine(DiagnosticDescriptor descriptor)
	{
		string tier = NameTier(descriptor);

		if (descriptor.IsEnabledByDefault)
			return $"**{tier}, on by default.**";

		return s_appliedByMarkupTool.Contains(descriptor.Id, StringComparer.Ordinal)
			? $"**{tier}, off by default in the analyzer and on in `stanza-markup`.**"
			: $"**{tier}, off by default.**";
	}

	private static string NameTier(DiagnosticDescriptor descriptor) =>
		descriptor.DefaultSeverity == DiagnosticSeverity.Info ? "Suggestion" : "Warning";

	[TestMethod]
	public void EveryOptionKeyHasAPageOfItsOwn()
	{
		string[] keys = [.. OptionKeys.Known.OrderBy(key => key, StringComparer.Ordinal)];

		string[] pages =
		[
			.. Directory
				.GetFiles(RepositoryPaths.OptionPages, "*.md")
				.Select(file => Path.GetFileNameWithoutExtension(file))
				.OrderBy(page => page, StringComparer.Ordinal),
		];

		Assert.AreEqual(
			string.Join(",", keys),
			string.Join(",", pages),
			"The keys the products read and the pages under docs/csharp/options do not line up."
		);
	}

	[TestMethod]
	public void TheKnownKeysAreTheStanzaConstantsOfOptionKeys()
	{
		string[] declared =
		[
			.. typeof(OptionKeys)
				.GetFields(BindingFlags.Public | BindingFlags.Static)
				.Where(field => field.IsLiteral)
				.Select(field => field.GetRawConstantValue() as string)
				.Where(value => value is not null && KeyLiteral().IsMatch($"\"{value}\""))
				.Select(value => value!)
				.OrderBy(value => value, StringComparer.Ordinal),
		];

		Assert.AreEqual(
			string.Join(",", declared),
			string.Join(",", OptionKeys.Known.OrderBy(key => key, StringComparer.Ordinal)),
			"OptionKeys.Known must list each stanza_ key constant of OptionKeys, and nothing else."
		);
	}

	[TestMethod]
	public void NoSourceFileNamesAStanzaKeyOutsideOptionKeys()
	{
		string keysFile = Path.Combine(
			RepositoryPaths.Below("dotnet", "src", "Nickelony.Stanza.Markup.Core", "Options"),
			"OptionKeys.cs"
		);

		string[] offenders =
		[
			.. RepositoryFiles
				.Under(RepositoryPaths.Below("dotnet", "src"), "*.cs")
				.Where(file => !string.Equals(file, keysFile, StringComparison.OrdinalIgnoreCase))
				.SelectMany(file =>
					File.ReadLines(file)
						.Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
						.Where(line => KeyLiteral().IsMatch(line))
						.Select(line => $"{Path.GetFileName(file)}: {line.Trim()}")
				),
		];

		Assert.IsEmpty(
			offenders,

			"Name a stanza_ key through OptionKeys, so OptionKeys.Known lists it: "
				+ string.Join(" | ", offenders)
		);
	}

	[TestMethod]
	public void EveryOptionPageOpensWithItsKeyHeading()
	{
		foreach (string file in Directory.GetFiles(RepositoryPaths.OptionPages, "*.md"))
		{
			string key = Path.GetFileNameWithoutExtension(file);
			string heading = File.ReadLines(file).First();

			Assert.AreEqual(
				$"# {key}",
				heading,
				$"docs/csharp/options/{key}.md does not open with its key."
			);
		}
	}

	[TestMethod]
	public void TheOptionTableNamesEachKeyWithItsDefault()
	{
		HashSet<string> keys = new(OptionKeys.Known, StringComparer.Ordinal);

		Dictionary<string, string> defaults = ReadOptionDefaults(
			StanzaOptions.From(FixedConfigOptions.Empty)
		);

		HashSet<string> rowKeys = new(StringComparer.Ordinal);
		int sampleRows = 0;

		foreach (string line in File.ReadAllLines(ReadmePath()))
		{
			if (line.StartsWith("stanza_", StringComparison.Ordinal))
			{
				int separator = line.IndexOf('=');

				if (
					separator < 0
					|| !defaults.TryGetValue(line[..separator].Trim(), out string? sample)
				)
				{
					continue;
				}

				sampleRows++;

				Assert.AreEqual(
					Normalize(sample),
					Normalize(line[(separator + 1)..]),
					$"The configuration sample of the readme does not write the default {line[..separator].Trim()}. Change the sample line to the default the reader resolves."
				);

				continue;
			}

			string[] columns = [.. line.Split('|').Select(column => column.Trim())];

			if (
				columns.Length != 4
				|| !columns[1].StartsWith("[`stanza_", StringComparison.Ordinal)
			)
			{
				continue;
			}

			int open = columns[1].IndexOf('`', StringComparison.Ordinal);
			string key = columns[1][(open + 1)..columns[1].IndexOf('`', open + 1)];

			rowKeys.Add(key);

			Assert.Contains(
				key,
				keys,
				$"The readme lists {key}, which the options reader never reads. Remove its row, or rename the key to one the reader reads."
			);

			Assert.IsTrue(
				defaults.TryGetValue(key, out string? resolved),
				$"The readme lists {key}, which no default is mapped for. Remove its row, or add the key to ReadOptionDefaults."
			);

			Assert.EndsWith(
				Normalize(resolved),
				Normalize(columns[2]),
				$"The default cell of {key} in the readme does not end with the default the reader resolves. Change the cell to that default."
			);
		}

		foreach (string key in keys.Except(s_toolOnlyKeys))
		{
			Assert.IsTrue(
				defaults.ContainsKey(key),
				$"The options reader reads {key}, which ReadOptionDefaults has no entry for, so the readme table is never compared with it. Add its entry and its row, or list it in s_toolOnlyKeys."
			);
		}

		foreach (string key in s_toolOnlyKeys)
		{
			Assert.Contains(
				key,
				keys,
				$"s_toolOnlyKeys lists {key}, which the options reader never reads. Remove it."
			);

			Assert.DoesNotContain(
				key,
				defaults.Keys,
				$"s_toolOnlyKeys lists {key}, which ReadOptionDefaults maps. Remove it from one of them."
			);
		}

		foreach (string key in defaults.Keys)
		{
			Assert.Contains(
				key,
				rowKeys,
				$"The option table of the readme has no row for {key}, which the options reader resolves. Add its row."
			);
		}

		Assert.IsGreaterThan(
			0,
			sampleRows,
			"The configuration sample of the readme was not found."
		);
	}

	[TestMethod]
	public void TheConfigurationSampleNamesOnlyRulesThatShipInItsTier()
	{
		HashSet<string> expectedOn = new(StringComparer.Ordinal);
		HashSet<string> expectedOff = new(StringComparer.Ordinal);

		foreach (DiagnosticAnalyzer analyzer in RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticDescriptor descriptor = analyzer.SupportedDiagnostics.Single();

			_ = descriptor.IsEnabledByDefault
				? expectedOn.Add(descriptor.Id)
				: expectedOff.Add(descriptor.Id);
		}

		(List<string> on, List<string> off) = ReadConfigurationSample();

		Assert.IsGreaterThan(0, on.Count, "The configuration sample has no active line.");
		Assert.IsGreaterThan(0, off.Count, "The configuration sample has no commented line.");

		Assert.IsTrue(
			on.All(expectedOn.Contains),
			"An active line of the configuration sample names a rule that does not ship on."
		);

		Assert.IsTrue(
			off.All(expectedOff.Contains),
			"A commented line of the configuration sample names a rule that does not ship off."
		);

		AssertAscending(on, "On by default");
		AssertAscending(off, "Off by default");
	}

	private static (List<string> On, List<string> Off) ReadConfigurationSample()
	{
		List<string> on = [];
		List<string> off = [];

		HashSet<string> seen = new(StringComparer.Ordinal);

		bool inSection = false;
		bool inSample = false;

		foreach (string line in File.ReadAllLines(ReadmePath()))
		{
			if (line.StartsWith("## ", StringComparison.Ordinal))
			{
				if (inSection)
					break;

				inSection = line.TrimEnd() == "## Configuration keys";
				continue;
			}

			if (!inSection)
				continue;

			if (line.StartsWith("```", StringComparison.Ordinal))
			{
				if (inSample)
					break;

				inSample = true;
				continue;
			}

			if (!inSample)
				continue;

			string candidate = line.TrimStart();
			bool commented = candidate.StartsWith('#');

			if (commented)
				candidate = candidate[1..].TrimStart();

			string[] parts = candidate.Split('.');

			if (parts.Length < 3 || !parts[0].Equals("dotnet_diagnostic", StringComparison.Ordinal))
				continue;

			string id = parts[1];

			if (!IsRuleId(id))
				continue;

			Assert.IsTrue(
				seen.Add(id),
				$"{id} is listed more than once in the configuration sample of the readme."
			);

			if (commented)
				off.Add(id);
			else
				on.Add(id);
		}

		return (on, off);
	}

	private static void AssertAscending(List<string> ids, string block)
	{
		for (int index = 1; index < ids.Count; index++)
		{
			Assert.IsLessThan(
				ids[index],
				ids[index - 1],
				$"The {block} block of the readme is not in ascending order at {ids[index]}."
			);
		}
	}

	[TestMethod]
	public void EveryRuleIsListedInTheReadmeAsItShips()
	{
		Dictionary<string, string> readme = new(StringComparer.Ordinal);

		// The third column is the tier, and the Level column after it belongs to PresetGuardTests.
		foreach ((string id, _, string shipsAs, _) in ReadmeRuleRows())
			readme[id] = shipsAs;

		foreach (DiagnosticAnalyzer analyzer in ListedAnalyzers())
		{
			DiagnosticDescriptor descriptor = analyzer.SupportedDiagnostics.Single();

			Assert.IsTrue(
				readme.TryGetValue(descriptor.Id, out string? shipsAs),
				$"{descriptor.Id} is missing from the rule table of the readme."
			);

			Assert.AreEqual(
				ExpectedShipsAs(descriptor),
				shipsAs,
				$"{descriptor.Id} disagrees with its descriptor in the ships-as column of the readme."
			);
		}
	}

	[TestMethod]
	public void EachReadmeRowSitsUnderItsDescriptorsCategoryAndItsFamilyInIdOrder()
	{
		var listed = ListedAnalyzers()
			.Select(analyzer => analyzer.SupportedDiagnostics.Single())
			.ToDictionary(descriptor => descriptor.Id, StringComparer.Ordinal);

		Dictionary<string, List<string>> groups = new(StringComparer.Ordinal);

		foreach ((string id, string? category, string? family) in ReadmeRulesByGroup())
		{
			Assert.IsTrue(
				listed.Remove(id, out DiagnosticDescriptor? descriptor),
				$"{id} is unlisted or has more than one row in the readme."
			);

			Assert.AreEqual(
				descriptor.Category,
				$"Stanza.{category}",
				$"{id} sits under the wrong ### category in the readme."
			);

			Assert.IsNotNull(family, $"{id} has no #### family in the readme.");

			Assert.AreEqual(
				GetFamily(id),
				family,
				$"{id} sits under the wrong #### family in the readme."
			);

			if (!groups.TryGetValue(family, out List<string>? ids))
				groups[family] = ids = [];

			ids.Add(id);
		}

		Assert.IsEmpty(listed, $"The readme leaves out {string.Join(", ", listed.Keys)}.");

		foreach ((string family, List<string> ids) in groups)
			AssertAscending(ids, family);
	}

	private static string GetFamily(string id)
	{
		return int.Parse(id.AsSpan(2), CultureInfo.InvariantCulture) switch
		{
			(>= 2 and <= 11) or 17 or 18 => "Runs",
			>= 19 and <= 22 => "Imports and headers",
			>= 1 and <= 51 => "Blank lines",
			>= 52 and <= 98 => "Keepers",
			>= 101 and <= 195 => "List elements",
			>= 196 and <= 199 => "Trailing commas",
			>= 201 and <= 205 => "Clauses and blocks",
			>= 206 and <= 299 => "Braces",
			>= 301 and <= 399 => "Member bodies",
			>= 401 and <= 499 => "Directives",
			>= 501 and <= 599 => "Argument names",
			>= 601 and <= 650 => "Statement simplification",
			>= 651 and <= 699 => "Expression style",
			>= 701 and <= 799 => "Attributes and decorators",
			>= 901 and <= 950 => "Documentation comments and docstrings",
			>= 951 and <= 999 => "Plain comments",
			>= 1001 and <= 1099 => "Size and complexity",
			>= 1101 and <= 1199 => "Keys and survey",
			>= 2001 and <= 2899 => "Markup rules",
			_ => throw new AssertFailedException($"No readme family covers {id}."),
		};
	}

	private static IEnumerable<(string Id, string? Category, string? Family)> ReadmeRulesByGroup()
	{
		string? category = null;
		string? family = null;

		bool inRules = false;

		foreach (string line in File.ReadLines(ReadmePath()))
		{
			if (line.StartsWith("## ", StringComparison.Ordinal))
			{
				inRules = line.TrimEnd() == "## Rules";
				category = null;
				family = null;
			}
			else if (!inRules)
			{
				continue;
			}
			else if (line.StartsWith("### ", StringComparison.Ordinal))
			{
				category = line[4..].Trim();
				family = null;
			}
			else if (line.StartsWith("#### ", StringComparison.Ordinal))
			{
				family = line[5..].Trim();
			}
			else
			{
				foreach ((string id, _, _, _) in ParseRuleRows([line]))
					yield return (id, category, family);
			}
		}
	}

	[TestMethod]
	public void EveryRuleOfTheReadmeTableHasItsOwnGapText()
	{
		Dictionary<string, string> ownerOfGap = new(StringComparer.Ordinal);

		foreach ((string id, string gap, _, _) in ReadmeRuleRows())
		{
			string text = LinkText(gap);

			Assert.IsFalse(
				ownerOfGap.TryGetValue(text, out string? owner),
				$"{id} repeats the gap text of {owner} in the readme rule table. Name the seam or subject that {id} owns in its own gap text."
			);

			ownerOfGap[text] = id;
		}
	}

	[TestMethod]
	public void OnlyAReportOnlyRuleHasAGapTextThatOpensWithReportsAndAPageThatSaysSo()
	{
		foreach ((string id, string gap, _, _) in ReadmeRuleRows())
		{
			Assert.AreEqual(
				TestRuleSets.ReportOnly.Contains(id),
				LinkText(gap).StartsWith("Reports ", StringComparison.Ordinal),
				$"{id} has a gap text in the readme that disagrees with TestRuleSets.ReportOnly."
			);
		}

		foreach (string id in TestRuleSets.ReportOnly)
		{
			DiagnosticDescriptor descriptor = TestRuleSets
				.Declared.Single(rule => rule.Descriptor.Id == id)
				.Descriptor;

			string page = File.ReadAllText(RepositoryPaths.RulePage($"{PageName(descriptor)}.md"));

			Assert.Contains("[report-only rule]", page, $"The page of {id} does not say so.");
		}
	}

	// The link target carries the rule ID, so only the link text can repeat across rows.
	private static string LinkText(string cell)
	{
		int close = cell.IndexOf("](", StringComparison.Ordinal);

		Assert.IsTrue(
			cell.StartsWith('[') && close > 0,
			$"The gap column '{cell}' of the readme rule table is not a link."
		);

		return cell[1..close];
	}

	private static string ExpectedShipsAs(DiagnosticDescriptor descriptor)
	{
		string tier = NameTier(descriptor);
		return descriptor.IsEnabledByDefault ? tier : $"{tier}, off by default";
	}

	[TestMethod]
	public void TheLatestTrackingRowMatchesTheRuleCategoryTitleAndDefaultSeverity()
	{
		// The unshipped rows come first, then the releases that release.ps1 puts in newest-first order.
		Dictionary<string, (string Category, string Severity, string Notes)> tracked = new(
			StringComparer.Ordinal
		);

		foreach (
			(string id, string category, string severity, string last) in ReadRuleRows(
				TrackingFilePaths()
			)
		)
		{
			tracked.TryAdd(id, (category, severity, last));
		}

		foreach (DiagnosticAnalyzer analyzer in RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticDescriptor descriptor = analyzer.SupportedDiagnostics.Single();
			(string category, string severity, string notes) = tracked[descriptor.Id];

			Assert.AreEqual(
				descriptor.Category,
				category,
				$"{descriptor.Id} disagrees with its descriptor in the category column."
			);

			Assert.AreEqual(
				$"{descriptor.Title}.",
				notes,
				$"{descriptor.Id} disagrees with its descriptor in the notes column."
			);

			// RS2001 can miss a change between two enabled severities.
			Assert.AreEqual(
				descriptor.IsEnabledByDefault ? descriptor.DefaultSeverity.ToString() : "Disabled",
				severity,
				$"{descriptor.Id} disagrees with its descriptor in the severity column."
			);
		}
	}

	[TestMethod]
	public void TheProjectsTakeTheRepositoryUrlFromTheBuildProperties()
	{
		string properties = File.ReadAllText(
			RepositoryPaths.Below("dotnet", "Directory.Build.props")
		);

		string repository = new Uri(ReadRepositoryUrl()).AbsolutePath.Trim('/');

		foreach (
			string project in new[] { "Nickelony.Stanza.Analyzers", "Nickelony.Stanza.Markup" }
		)
		{
			string projectFile = File.ReadAllText(
				RepositoryPaths.Below("dotnet", "src", project, $"{project}.csproj")
			);

			Assert.DoesNotContain(
				repository,
				projectFile,
				$"{project} spells the repository URL out instead of taking it from the shared build property."
			);
		}

		// The shared property file declares the repository URL
		// and takes its package metadata from `$(StanzaRepositoryUrl)`,
		// so every package names the same repository.
		Assert.Contains(
			"$(StanzaRepositoryUrl)",
			properties,
			"The shared package metadata does not take its repository URL from the build property."
		);
	}

	private static string ReadRepositoryUrl()
	{
		string properties = File.ReadAllText(
			RepositoryPaths.Below("dotnet", "Directory.Build.props")
		);

		const string open = "<StanzaRepositoryUrl>";
		const string close = "</StanzaRepositoryUrl>";

		int start = properties.IndexOf(open, StringComparison.Ordinal);

		Assert.IsGreaterThan(
			0,
			start,
			"Directory.Build.props carries no StanzaRepositoryUrl property."
		);

		int end = properties.IndexOf(close, start, StringComparison.Ordinal);

		Assert.IsGreaterThan(start, end, "The StanzaRepositoryUrl property is not closed.");

		return properties[(start + open.Length)..end].Trim();
	}

	// The site declares the address the Pages workflow publishes it at.
	internal static string ReadSiteUrl()
	{
		string path = RepositoryPaths.Below("site", "src", "address", "links.ts");
		Match match = SiteUrlDeclaration().Match(File.ReadAllText(path));

		Assert.IsTrue(match.Success, "site/src/address/links.ts declares no siteUrl.");

		return match.Groups["url"].Value;
	}

	// The C# page of the site lists the C# rules, and the Markup page, at the path the site declares, lists the markup rules.
	internal static string SitePageOf(string id)
	{
		bool isMarkup = TestRuleSets.MarkupRules.Contains(id);
		return isMarkup ? SitePagePath("markup") : string.Empty;
	}

	// The site declares each page beside its ID, at a path that follows the site's address in a link to it.
	internal static string SitePagePath(string page)
	{
		string? path = s_sitePages.Value.GetValueOrDefault(page);

		Assert.IsNotNull(path, $"The site declares no page '{page}'.");

		return path;
	}

	private static Dictionary<string, string> ReadSitePages()
	{
		string file = RepositoryPaths.Below("site", "src", "languages", "pages.ts");
		Dictionary<string, string> pages = new(StringComparer.Ordinal);

		foreach (Match match in SitePageDeclaration().Matches(File.ReadAllText(file)))
			pages[match.Groups["id"].Value] = match.Groups["path"].Value;

		return pages;
	}

	private static string[] TrackingFilePaths()
	{
		return
		[
			RepositoryPaths.Below(
				"dotnet",
				"src",
				"Nickelony.Stanza.Analyzers",
				"AnalyzerReleases.Unshipped.md"
			),

			RepositoryPaths.Below(
				"dotnet",
				"src",
				"Nickelony.Stanza.Analyzers",
				"AnalyzerReleases.Shipped.md"
			),
		];
	}

	private static IEnumerable<(string Id, string Gap, string Severity, string Last)> ReadRuleRows(
		params string[] paths
	) => ParseRuleRows(paths.SelectMany(File.ReadAllLines));

	private static IEnumerable<(
		string Id,
		string Gap,
		string Severity,
		string Last
	)> ReadmeRuleRows()
	{
		List<string> lines = [];
		bool inRulesSection = false;

		foreach (string line in File.ReadAllLines(ReadmePath()))
		{
			if (line.StartsWith("## ", StringComparison.Ordinal))
			{
				if (inRulesSection)
					break;

				inRulesSection = line.StartsWith("## Rules", StringComparison.Ordinal);
				continue;
			}

			if (inRulesSection)
				lines.Add(line);
		}

		return ParseRuleRows(lines);
	}

	private static IEnumerable<(string Id, string Gap, string Severity, string Last)> ParseRuleRows(
		IEnumerable<string> lines
	)
	{
		foreach (string line in lines)
		{
			string[] columns = [.. line.Split('|').Select(column => column.Trim())];
			int first = columns[0].Length == 0 ? 1 : 0;

			if (columns.Length < first + 4)
				continue;

			string id = columns[first].Trim('`');

			if (!IsRuleId(id))
				continue;

			// The second column is the gap in the readme and the category in a release file.
			yield return (id, columns[first + 1], columns[first + 2], GetLastColumn(columns));
		}
	}

	private static string GetLastColumn(string[] columns)
	{
		int index = columns.Length - 1;

		while (index > 0 && columns[index].Length == 0)
			index--;

		return columns[index];
	}

	private static bool IsRuleId(string value)
	{
		return value.Length == 6
			&& value.StartsWith("ZA", StringComparison.Ordinal)
			&& value[2..].All(char.IsAsciiDigit);
	}

	private static string ReadmePath() =>
		RepositoryPaths.Below("dotnet", "src", "Nickelony.Stanza.Analyzers", "README.md");

	private static Dictionary<string, string> ReadOptionDefaults(StanzaOptions options)
	{
		DocLayoutOptions doc = options.DocLayout!.Value;

		return new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["stanza_assertion_roots"] = string.Join(
				",",
				options.AssertionRoots.OrderBy(root => root, StringComparer.Ordinal)
			),

			["stanza_guard_roots"] = options.GuardRoots.IsEmpty
				? "none"
				: string.Join(
					",",
					options.GuardRoots.OrderBy(root => root, StringComparer.Ordinal)
				),

			["stanza_max_line_length"] = $"{options.MaxLineLength}",
			["stanza_doc_max_line_length"] = $"{doc.ContentWidth}",
			["stanza_named_argument_min_arguments"] = $"{options.NamedArgumentMinArguments}",
			["stanza_max_loose_run_size"] = $"{options.MaxLooseRunSize}",
			["stanza_max_blank_lines"] = $"{options.MaxBlankLines}",
			["stanza_max_ternary_operators"] = $"{options.MaxTernaryOperators}",
			["stanza_max_logical_operators"] = $"{options.MaxLogicalOperators}",
			["stanza_max_nesting_depth"] = $"{options.MaxNestingDepth}",
			["stanza_max_member_statements"] = $"{options.MaxMemberStatements}",
			["stanza_max_parameters"] = $"{options.MaxParameters}",
			["stanza_max_else_if_branches"] = $"{options.MaxElseIfBranches}",
			["stanza_comment_banner_min_run"] = $"{options.MinBannerRun}",
			["stanza_min_lines_to_name_endif"] = $"{options.MinLinesToNameEndif}",
			["stanza_doc_langwords"] = options.Markup.Langwords?.ToString() ?? "null",
			["stanza_doc_lowercase_words"] = options.Markup.LowercaseWords?.ToString() ?? "none",
			["stanza_named_argument_match"] = ReadNamedArgumentMatch(options),
			["stanza_named_argument_case"] = ReadNamedArgumentCase(options),

			["stanza_named_argument_literals"] = options.NamesNullAndDefaultLiterals
				? "keywords"
				: "bool",

			["stanza_assignment_targets"] = options.SplitsAssignmentTargets ? "split" : "merge",
			["stanza_declaration_shapes"] = options.SplitsDeclarationShapes ? "split" : "merge",
			["stanza_declaration_typing"] = options.SplitsDeclarationTyping ? "split" : "merge",

			["stanza_local_function_modifiers"] = options.SplitsLocalFunctionModifiers
				? "split"
				: "merge",

			["stanza_receiver_comparison"] = options.ComparesReceiverPaths ? "path" : "root",
			["stanza_region_padding"] = options.PadsRegions ? "padded" : "tight",

			["stanza_conditional_block_padding"] = options.PadsConditionalBlocks
				? "padded"
				: "tight",

			["stanza_suppression_block_padding"] = options.PadsSuppressionBlocks
				? "padded"
				: "tight",

			["stanza_survey"] = options.Surveys ? "true" : "false",
			["stanza_return_gaps"] = options.ReturnGaps.ToString().ToLowerInvariant(),
			["stanza_base_call_gaps"] = options.BaseCallGaps.ToString().ToLowerInvariant(),

			["stanza_commented_sibling_scope"] = options.SeparatesCommentedListElements
				? "all"
				: "blocks",

			["stanza_receiver_roots"] = options.ReceiverRoots.IsEmpty
				? "none"
				: string.Join(
					",",
					options.ReceiverRoots.OrderBy(root => root, StringComparer.Ordinal)
				),

			["stanza_multi_line_member_part"] = ReadMultiLineMemberPart(options),
			["stanza_markup_scope"] = options.Markup.Policy.ContainersOnly ? "containers" : "all",
			["stanza_markup_max_blank_lines"] = $"{options.Markup.MaxBlankLines}",

			["stanza_markup_separated_elements"] =
				options.Markup.SeparatedElements?.ToString() ?? "none",

			["stanza_markup_literals"] = options.MarkupLiterals.ToString().ToLowerInvariant(),
			["stanza_doc_block_elements"] = DescribeDocBlockElements(doc),
			["stanza_doc_min_tail_words"] = $"{doc.MinTailWords}",
			["stanza_doc_min_line_words"] = $"{doc.MinLineWords}",
			["stanza_doc_weak_line_end_words"] = doc.WeakLineEndWords?.ToString() ?? "none",
			["stanza_doc_max_overflow_columns"] = $"{doc.MaxOverflowColumns}",
			["stanza_doc_indent_size"] = $"{doc.IndentSize}",
			["stanza_doc_text_indent"] = doc.IndentText ? "nested" : "aligned",
		};
	}

	private static string ReadNamedArgumentMatch(StanzaOptions options) =>
		options.AllowsNamedArgumentShorthand ? "allow" : "require";

	private static string ReadNamedArgumentCase(StanzaOptions options) =>
		options.NamedArgumentComparison == StringComparison.Ordinal ? "sensitive" : "insensitive";

	private static string ReadMultiLineMemberPart(StanzaOptions options) =>
		options.MultiLineMemberPart.ToString().ToLowerInvariant();

	private static string DescribeDocBlockElements(DocLayoutOptions doc) =>
		doc.BlockElements.ToString().ToLowerInvariant();

	private static string Normalize(string value) =>
		string.Concat(value.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();

	// The guards and the site find a page by its ID: a markup rule's under docs/markup/rules, and every other rule's under docs/csharp/rules.
	[TestMethod]
	public void EachRulePageIsUnderTheDocsOfItsProduct()
	{
		string[] markupPages =
		[
			.. Directory
				.GetFiles(RepositoryPaths.MarkupRulePages, "*.md")
				.Select(path => Path.GetFileName(path))
				.Order(StringComparer.Ordinal),
		];

		string[] csharpPages =
		[
			.. Directory
				.GetFiles(RepositoryPaths.CSharpRulePages, "*.md")
				.Select(path => Path.GetFileName(path)),
		];

		Assert.IsNotEmpty(csharpPages, "No page was read under docs/csharp/rules.");

		Assert.AreEqual(
			string.Join(",", TestRuleSets.MarkupRules.Order(StringComparer.Ordinal)),
			string.Join(",", markupPages.Select(name => name[..name.IndexOf('-')])),
			"The pages under docs/markup/rules are not the pages of the markup rules."
		);

		GuardAssert.None(
			[
				.. markupPages.Where(name => !RepositoryPaths.IsMarkupRulePage(name)),
				.. csharpPages.Where(RepositoryPaths.IsMarkupRulePage),
			],

			"Rule pages under the docs of another product"
		);
	}

	[TestMethod]
	public void EveryDescriptorKeepsTheIdItsPageIsNamedAfter()
	{
		string[] pages =
		[
			.. RepositoryPaths
				.RulePages("ZA*.md")
				.Select(path => Path.GetFileName(path)[..Path.GetFileName(path).IndexOf('-')])
				.OrderBy(id => id, StringComparer.Ordinal),
		];

		string[] declared =
		[
			.. TestRuleSets
				.Listed.Select(rule => rule.Descriptor.Id)
				.OrderBy(id => id, StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(
			pages,
			declared,

			"The diagnostic ids the analyzer declares are not the ids of the rule pages, so a rule was "
				+ "added or renumbered without its page moving with it."
		);
	}

	[GeneratedRegex(@"^export const siteUrl = '(?<url>https://[^']+/)';$", RegexOptions.Multiline)]
	private static partial Regex SiteUrlDeclaration();

	[GeneratedRegex(@"\{ id: '(?<id>[^']+)', name: '[^']*', path: '(?<path>[^']*)' \}")]
	private static partial Regex SitePageDeclaration();

	[GeneratedRegex("\"stanza_[a-z0-9_]*[a-z0-9]\"", RegexOptions.CultureInvariant)]
	private static partial Regex KeyLiteral();
}
