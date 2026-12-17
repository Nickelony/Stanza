using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Guards that the editor settings, CSharpier and the preset agree.</summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class FormatterSettingsGuardTests
{
	[GeneratedRegex(@"""printWidth""\s*:\s*(?<width>\d+)", RegexOptions.CultureInvariant)]
	private static partial Regex CSharpierPrintWidth();

	[GeneratedRegex(@"\{[^{}]*""files""[^{}]*\}", RegexOptions.CultureInvariant)]
	private static partial Regex CSharpierOverride();

	[GeneratedRegex(
		@"^\s*stanza_max_line_length\s*=\s*(?<width>\d+)\s*$",
		RegexOptions.CultureInvariant | RegexOptions.Multiline
	)]
	private static partial Regex EditorConfigLineLength();

	[GeneratedRegex(@"""(?<key>useTabs|indentSize|endOfLine)""\s*:\s*(?<value>[^,\r\n}]+)")]
	private static partial Regex CSharpierSetting();

	[GeneratedRegex(
		@"^\s*(?<key>indent_style|indent_size|end_of_line)\s*=\s*(?<value>\S+)\s*$",
		RegexOptions.CultureInvariant | RegexOptions.Multiline
	)]
	private static partial Regex EditorConfigSetting();

	[TestMethod]
	public void TheRepositoryRunsOneHalfOfEachPairOfRules()
	{
		ImmutableDictionary<string, ReportDiagnostic> settings = ReadSettings("src");

		foreach (
			RulePair pair in StanzaRules.All.Select(rule => rule.Pair).OfType<RulePair>().Distinct()
		)
		{
			Assert.AreNotEqual(
				settings[pair.First.Id],
				settings[pair.Second.Id],
				$"The repository runs both or neither of {pair.First.Id} and {pair.Second.Id}."
			);
		}
	}

	[TestMethod]
	public void OnlyExceptionsOverrideThePreset()
	{
		ImmutableDictionary<string, ReportDiagnostic> settings = ReadSettings("src");
		PresetFiles.LevelTable table = PresetFiles.ReadTable();
		string[] enabled = table.ReadEnabled("stanza");

		ImmutableDictionary<string, ReportDiagnostic> local = ReadOptions(
			"src",
			RepositoryPaths.Below(".editorconfig")
		);

		foreach (PresetFiles.LevelRow row in table.Rows)
		{
			ReportDiagnostic level = enabled.Contains(row.Id)
				? ReportDiagnostic.Warn
				: ReportDiagnostic.Suppress;

			if (local.ContainsKey(row.Id))
				Assert.AreNotEqual(level, settings[row.Id], $"{row.Id} repeats the preset.");
			else
				Assert.AreEqual(level, settings[row.Id], row.Id);
		}

		foreach (string id in TestRuleSets.ConfigurationChecks)
			Assert.AreEqual(ReportDiagnostic.Warn, settings[id], id);
	}

	[TestMethod]
	public void TestFixturesKeepTheirMarkupAndTheGapsBetweenSteps()
	{
		ImmutableDictionary<string, ReportDiagnostic> source = ReadSettings("src");
		ImmutableDictionary<string, ReportDiagnostic> tests = ReadSettings("tests");

		foreach ((_, DiagnosticDescriptor descriptor) in TestRuleSets.Listed)
		{
			string id = descriptor.Id;

			bool fixture =
				TestRuleSets.MarkupRules.Contains(id)
				|| id == DiagnosticDescriptors.GatherRunOfLooseStatements.Id
				|| id == DiagnosticDescriptors.KeepRunOfStatementsTogether.Id;

			Assert.AreEqual(fixture ? ReportDiagnostic.Suppress : source[id], tests[id], id);
		}
	}

	// Global options supply the defaults. Roslyn returns the matching sections for a source path separately.
	private static ImmutableDictionary<string, ReportDiagnostic> ReadSettings(string directory)
	{
		ImmutableDictionary<string, ReportDiagnostic> rules = ReadOptions(
			directory,
			PresetFiles.ToPath("stanza.warning"),
			RepositoryPaths.Below(".editorconfig")
		);

		Assert.AreSequenceEqual(
			TestRuleSets.Listed.Select(rule => rule.Descriptor.Id).Order(StringComparer.Ordinal),

			rules
				.Keys.Where(id => id.StartsWith("ZA", StringComparison.OrdinalIgnoreCase))
				.Select(id => id.ToUpperInvariant())
				.Order(StringComparer.Ordinal)
		);

		foreach ((_, DiagnosticDescriptor descriptor) in TestRuleSets.Listed)
		{
			Assert.IsTrue(
				rules[descriptor.Id] is ReportDiagnostic.Warn or ReportDiagnostic.Suppress,
				descriptor.Id
			);
		}

		return rules;
	}

	private static ImmutableDictionary<string, ReportDiagnostic> ReadOptions(
		string directory,
		params string[] files
	)
	{
		var set = AnalyzerConfigSet.Create(
			files
				.Select(file => AnalyzerConfig.Parse(File.ReadAllText(file), file))
				.ToImmutableArray()
		);

		string path = RepositoryPaths.Below("dotnet", directory, "Project", "Source.cs");

		return set.GlobalConfigOptions.TreeOptions.SetItems(
			set.GetOptionsForSourcePath(path).TreeOptions
		);
	}

	[TestMethod]
	public void EachLineWidthIsOneNumberForBothTools()
	{
		// Neither tool reads the other's file, so every scope's width has to stay one number across the two,
		// and both files list their scopes in the same order.
		string csharpier = File.ReadAllText(RepositoryPaths.Below("dotnet", ".csharpierrc.json"));
		string editorConfig = File.ReadAllText(RepositoryPaths.Below(".editorconfig"));

		MatchCollection configured = CSharpierPrintWidth().Matches(csharpier);
		MatchCollection pinned = EditorConfigLineLength().Matches(editorConfig);

		Assert.IsGreaterThanOrEqualTo(
			1,
			configured.Count,
			".csharpierrc.json carries no printWidth."
		);

		Assert.HasCount(configured.Count, pinned, "The widths are not paired a scope at a time.");

		for (int index = 0; index < configured.Count; index++)
		{
			Assert.AreEqual(
				configured[index].Groups["width"].Value,
				pinned[index].Groups["width"].Value,
				$"The width pair at position {index} has drifted between CSharpier and the rules."
			);
		}
	}

	[TestMethod]
	public void TheCSharpierSettingsAgreeWithTheEditorConfig()
	{
		Dictionary<string, string> editorConfig = new(StringComparer.Ordinal);

		foreach (
			Match match in EditorConfigSetting()
				.Matches(File.ReadAllText(RepositoryPaths.Below(".editorconfig")))
		)
		{
			string key = match.Groups["key"].Value;
			string value = match.Groups["value"].Value;

			if (editorConfig.TryGetValue(key, out string? seen))
			{
				Assert.AreEqual(
					seen,
					value,
					$".editorconfig names {key} twice with two different values."
				);

				continue;
			}

			editorConfig[key] = value;
		}

		(string CSharpier, string EditorConfig)[] pairs =
		[
			("indentSize", "indent_size"),
			("useTabs", "indent_style"),
			("endOfLine", "end_of_line"),
		];

		// Every scope must carry indentSize, useTabs and endOfLine,
		// each equal to the value .editorconfig pins.
		foreach (
			string scope in CSharpierScopes(
				File.ReadAllText(RepositoryPaths.Below("dotnet", ".csharpierrc.json"))
			)
		)
		{
			var csharpier = CSharpierSetting()
				.Matches(scope)
				.ToDictionary(
					match => match.Groups["key"].Value,
					match => match.Groups["value"].Value.Trim().Trim('"'),
					StringComparer.Ordinal
				);

			foreach ((string csharpierKey, string editorConfigKey) in pairs)
			{
				Assert.IsTrue(
					csharpier.ContainsKey(csharpierKey),
					$"A scope of .csharpierrc.json carries no {csharpierKey}."
				);

				Assert.IsTrue(
					editorConfig.ContainsKey(editorConfigKey),
					$".editorconfig carries no {editorConfigKey}."
				);

				string expected = csharpier[csharpierKey];

				if (csharpierKey == "useTabs")
					expected = csharpier[csharpierKey] == "true" ? "tab" : "space";

				Assert.AreEqual(
					expected,
					editorConfig[editorConfigKey],
					$"CSharpier's {csharpierKey} and the {editorConfigKey} it shadows have drifted."
				);
			}
		}
	}

	// The .csharpierrc.json holds one setting set per scope: the top level, then one object per override.
	private static IEnumerable<string> CSharpierScopes(string config)
	{
		int overrides = config.IndexOf("\"overrides\"", StringComparison.Ordinal);

		if (overrides < 0)
		{
			yield return config;
			yield break;
		}

		yield return config[..overrides];

		foreach (Match match in CSharpierOverride().Matches(config, overrides))
			yield return match.Value;
	}
}
