using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Analyzers.Bodies;
using Nickelony.Stanza.Analyzers.Commas;
using Nickelony.Stanza.Analyzers.Documentation;
using Nickelony.Stanza.Analyzers.Expressions;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests;

/// <summary>
/// Checks which half of a pair owns the gap when the halves are enabled from different
/// config sources.
/// </summary>
[TestClass]
public sealed partial class RulePairTests
{
	// Each source holds the gap in both shapes, so whichever half owns it reports, and the other half's shape stays.
	private static readonly PairCase[] s_cases =
	[
		new(
			DefaultHalf: DiagnosticDescriptors.KeepMultiLineAccessorsTogether,
			OtherHalf: DiagnosticDescriptors.SeparateMultiLineAccessors,

			Analyzers:
			[
				typeof(KeepMultiLineAccessorsTogetherAnalyzer),
				typeof(SeparateMultiLineAccessorsAnalyzer),
			],

			Source: """
			class C
			{
				private int _value;

				public int Spaced
				{
					get
					{
						return _value;
					}

					set
					{
						_value = value;
					}
				}

				public int Tight
				{
					get
					{
						return _value;
					}
					set
					{
						_value = value;
					}
				}
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.SeparateMultiLineSwitchSections,
			OtherHalf: DiagnosticDescriptors.KeepMultiLineSwitchSectionsTogether,

			Analyzers:
			[
				typeof(SeparateMultiLineSwitchSectionsAnalyzer),
				typeof(KeepMultiLineSwitchSectionsTogetherAnalyzer),
			],

			Source: """
			class C
			{
				void Spaced(int state)
				{
					switch (state)
					{
						case 1:
							System.Console.WriteLine("one");
							break;

						case 2:
							System.Console.WriteLine("two");
							break;
					}
				}

				void Tight(int state)
				{
					switch (state)
					{
						case 1:
							System.Console.WriteLine("one");
							break;
						case 2:
							System.Console.WriteLine("two");
							break;
					}
				}
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms,
			OtherHalf: DiagnosticDescriptors.KeepMultiLineSwitchExpressionArmsTogether,

			Analyzers:
			[
				typeof(SeparateMultiLineSwitchExpressionArmsAnalyzer),
				typeof(KeepMultiLineSwitchExpressionArmsTogetherAnalyzer),
			],

			Source: """
			class C
			{
				string Spaced(int state) => state switch
				{
					1 => Describe(
						state),

					_ => "other",
				};

				string Tight(int state) => state switch
				{
					1 => Describe(
						state),
					_ => "other",
				};

				static string Describe(int state) => state.ToString();
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.AddTrailingComma,
			OtherHalf: DiagnosticDescriptors.RemoveTrailingComma,
			Analyzers: [typeof(AddTrailingCommaAnalyzer), typeof(RemoveTrailingCommaAnalyzer)],

			Source: """
			enum WithTheComma
			{
				Low,
				High,
			}

			enum WithoutTheComma
			{
				Low,
				High
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.KeepClauseKeywordsAdjacent,
			OtherHalf: DiagnosticDescriptors.SeparateClauseKeywords,

			Analyzers:
			[
				typeof(KeepClauseKeywordsAdjacentAnalyzer),
				typeof(SeparateClauseKeywordsAnalyzer),
			],

			Source: """
			class C
			{
				void Spaced(bool flag)
				{
					if (flag)
					{
						System.Console.WriteLine("yes");
					}

					else
					{
						System.Console.WriteLine("no");
					}
				}

				void Tight(bool flag)
				{
					if (flag)
					{
						System.Console.WriteLine("yes");
					}
					else
					{
						System.Console.WriteLine("no");
					}
				}
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.KeepArrowOnSignatureLine,
			OtherHalf: DiagnosticDescriptors.PutArrowOnLineAfterSignature,

			Analyzers:
			[
				typeof(KeepArrowOnSignatureLineAnalyzer),
				typeof(PutArrowOnLineAfterSignatureAnalyzer),
			],

			Source: """
			class C
			{
				int Trailing(int value) =>
					value + 1;

				int Leading(int value)
					=> value + 1;
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.UsePatternForNullCheck,
			OtherHalf: DiagnosticDescriptors.UseEqualityOperatorForNullCheck,

			Analyzers:
			[
				typeof(UsePatternForNullCheckAnalyzer),
				typeof(UseEqualityOperatorForNullCheckAnalyzer),
			],

			Source: """
			class C
			{
				static bool ByPattern(object value) => value is null;

				static bool ByOperator(object value) => value == null;
			}
			"""
		),

		new(
			DefaultHalf: DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight,
			OtherHalf: DiagnosticDescriptors.SeparateSlashOfSelfClosingTag,

			Analyzers:
			[
				typeof(KeepSlashOfSelfClosingTagTightAnalyzer),
				typeof(SeparateSlashOfSelfClosingTagAnalyzer),
			],

			Source: """
			internal sealed class Sample
			{
				/// <returns><see langword="null"/> when the section is missing.</returns>
				internal object Tight() => null;

				/// <returns><see langword="null" /> when the section is missing.</returns>
				internal object Spaced() => null;
			}
			"""
		),
	];

	[GeneratedRegex(
		@"^dotnet_diagnostic\.(?<id>[^.\s]+)\.severity\s*=\s*(?<severity>\S+)$",
		RegexOptions.CultureInvariant
	)]
	private static partial Regex RuleLine();

	/// <summary>
	/// Each pair at each severity, with the level file the package adds for the lowest level that
	/// holds the default half.
	/// </summary>
	public static IEnumerable<object[]> PresetCases { get; } =
	[
		.. from pair in s_cases
		from severity in PresetFiles.Severities
		select new object[] { $"{pair.DefaultHalf.Id} at {severity}", pair, severity },
	];

	public static IEnumerable<object[]> Cases { get; } =
	[.. s_cases.Select(pair => new object[] { pair.DefaultHalf.Id, pair })];

	[TestMethod]
	[DynamicData(
		nameof(PresetCases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AnEditorConfigLineForOneHalfBeatsALevelThatEnablesTheOther(
		string name,
		PairCase pair,
		string severity
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			treeOptions: Enable(pair.OtherHalf),
			globalOptions: ReadLevelFile(pair, severity)
		);

		AssertOwner(pair.OtherHalf, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AGlobalLineForOneHalfBeatsACompilationLineForTheOther(
		string name,
		PairCase pair
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			diagnosticOptions: Enable(pair.DefaultHalf),
			globalOptions: Enable(pair.OtherHalf)
		);

		AssertOwner(pair.OtherHalf, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ADefaultHalfFromAStrongerSourceKeepsTheGapFromTheOtherHalf(
		string name,
		PairCase pair
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			treeOptions: Enable(pair.DefaultHalf),
			globalOptions: Enable(pair.OtherHalf)
		);

		AssertOwner(pair.DefaultHalf, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ASectionOfAGlobalConfigRanksWithTheEditorConfig(string name, PairCase pair)
	{
		AnalyzerRunResult beatsTheTopSection = await ReportAsync(
			pair,
			globalOptions: Enable(pair.DefaultHalf),
			globalSectionOptions: Enable(pair.OtherHalf)
		);

		AssertOwner(pair.OtherHalf, beatsTheTopSection, name);

		AnalyzerRunResult tiesWithTheEditorConfig = await ReportAsync(
			pair,
			treeOptions: Enable(pair.OtherHalf),
			globalSectionOptions: Enable(pair.DefaultHalf)
		);

		AssertOwner(pair.DefaultHalf, tiesWithTheEditorConfig, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task BothHalvesInTheCompilationOptionsLeaveTheGapToTheDefaultHalf(
		string name,
		PairCase pair
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			diagnosticOptions: Enable(pair.DefaultHalf, pair.OtherHalf)
		);

		AssertOwner(pair.DefaultHalf, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task BothHalvesInTheEditorConfigLeaveTheGapToTheDefaultHalf(
		string name,
		PairCase pair
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			treeOptions: Enable(pair.DefaultHalf, pair.OtherHalf)
		);

		AssertOwner(pair.DefaultHalf, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(Cases),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task BothHalvesInAGlobalConfigLeaveTheGapToTheDefaultHalf(
		string name,
		PairCase pair
	)
	{
		AnalyzerRunResult result = await ReportAsync(
			pair,
			globalOptions: Enable(pair.DefaultHalf, pair.OtherHalf)
		);

		AssertOwner(pair.DefaultHalf, result, name);
	}

	// A pair whose default half is in a level and whose other half is not is the one a level file can split from the user's line.
	[TestMethod]
	public void TheCasesCoverEveryPairThatALevelCanSplit()
	{
		PresetFiles.LevelTable table = PresetFiles.ReadTable();
		HashSet<string> leveled = [.. table.ReadEnabled(PresetFiles.Levels[^1])];

		string[] expected =
		[
			.. StanzaRules
				.All.Select(rule => rule.Pair)
				.OfType<RulePair>()
				.Distinct()
				.Where(pair =>
					leveled.Contains(pair.DefaultHalf.Id)
					&& !leveled.Contains(pair.GetOtherHalf(pair.DefaultHalf.Id).Id)
				)
				.Select(pair => pair.DefaultHalf.Id)
				.Order(StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(
			expected,
			[.. s_cases.Select(pair => pair.DefaultHalf.Id).Order(StringComparer.Ordinal)]
		);
	}

	private static Task<AnalyzerRunResult> ReportAsync(
		PairCase pair,
		IReadOnlyDictionary<string, ReportDiagnostic>? diagnosticOptions = null,
		IReadOnlyDictionary<string, ReportDiagnostic>? treeOptions = null,
		IReadOnlyDictionary<string, ReportDiagnostic>? globalOptions = null,
		IReadOnlyDictionary<string, ReportDiagnostic>? globalSectionOptions = null
	)
	{
		RunOptions options = new([
			.. pair.Analyzers.Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type)!),
		])
		{
			DiagnosticOptions = diagnosticOptions,
			TreeOptions = treeOptions,
			GlobalOptions = globalOptions,
			GlobalSectionOptions = globalSectionOptions,
		};

		return RoslynTestHarness.ReportAsync(pair.Source, options);
	}

	private static void AssertOwner(
		DiagnosticDescriptor owner,
		AnalyzerRunResult result,
		string name
	)
	{
		Assert.IsNotEmpty(result.Diagnostics, $"{name}: no half reported the gap.");

		string[] others =
		[
			.. result
				.Diagnostics.Select(diagnostic => diagnostic.Id)
				.Where(id => id != owner.Id)
				.Distinct(),
		];

		Assert.IsEmpty(
			others,
			$"{name}: {string.Join(", ", others)} reported where {owner.Id} owns the gap."
		);
	}

	private static Dictionary<string, ReportDiagnostic> Enable(
		params DiagnosticDescriptor[] rules
	) => rules.ToDictionary(rule => rule.Id, _ => ReportDiagnostic.Warn, StringComparer.Ordinal);

	// The Recommended level at suggestion is what the analyzers ship, so the package adds no file for it.
	private static Dictionary<string, ReportDiagnostic>? ReadLevelFile(
		PairCase pair,
		string severity
	)
	{
		PresetFiles.LevelTable table = PresetFiles.ReadTable();

		string level = PresetFiles.Levels.First(level =>
			table.ReadEnabled(level).Contains(pair.DefaultHalf.Id)
		);

		if (level == "recommended" && severity == "suggestion")
			return null;

		Dictionary<string, ReportDiagnostic> severities = new(StringComparer.Ordinal);

		foreach (string line in File.ReadAllLines(PresetFiles.ToPath($"{level}.{severity}")))
		{
			if (RuleLine().Match(line.Trim()) is { Success: true } rule)
			{
				severities[rule.Groups["id"].Value] = ToReportDiagnostic(
					rule.Groups["severity"].Value
				);
			}
		}

		Assert.AreEqual(
			ToReportDiagnostic(severity),
			severities[pair.DefaultHalf.Id],
			$"{level}.{severity} leaves {pair.DefaultHalf.Id} off."
		);

		return severities;
	}

	private static ReportDiagnostic ToReportDiagnostic(string severity)
	{
		return severity switch
		{
			"suggestion" => ReportDiagnostic.Info,
			"warning" => ReportDiagnostic.Warn,
			"error" => ReportDiagnostic.Error,
			"none" => ReportDiagnostic.Suppress,

			_ => throw new InvalidDataException(
				$"'{severity}' is not a severity a level file writes."
			),
		};
	}

	/// <summary>
	/// A pair, its two analyzers, and a source that holds its gap in both shapes.
	/// </summary>
	public sealed record PairCase(
		DiagnosticDescriptor DefaultHalf,
		DiagnosticDescriptor OtherHalf,
		ImmutableArray<Type> Analyzers,
		string Source
	)
	{
		public override string ToString() => DefaultHalf.Id;
	}
}
