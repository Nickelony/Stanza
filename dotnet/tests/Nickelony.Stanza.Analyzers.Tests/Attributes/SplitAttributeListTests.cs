using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Attributes;
using Nickelony.Stanza.Analyzers.Limits;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Attributes;

[TestClass]
public sealed class SplitAttributeListTests
{
	// Three attributes that fit every target, so a fixture compiles whatever it puts them on.
	// They follow the fixture, because an assembly attribute has to stand above every type of its file.
	private const string Postlude = """


		[System.AttributeUsage(System.AttributeTargets.All)]
		internal sealed class MarkAttribute : System.Attribute { }

		[System.AttributeUsage(System.AttributeTargets.All)]
		internal sealed class TagAttribute : System.Attribute { }

		[System.AttributeUsage(System.AttributeTargets.All)]
		internal sealed class NoteAttribute : System.Attribute { }

		""";

	private static IReadOnlyDictionary<string, ReportDiagnostic> SplitRuleOnly { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.SplitAttributeList);

	public static IEnumerable<object[]> Split { get; } =
	[
		[
			"a type",

			"""
				[Mark, Tag]
				internal sealed class Sample { }
				""",

			"""
				[Mark]
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a member",

			"""
				internal sealed class Sample
				{
					[Mark, Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"an accessor",

			"""
				internal sealed class Sample
				{
					internal int Value
					{
						[Mark, Tag]
						get => 1;
					}
				}
				""",

			"""
				internal sealed class Sample
				{
					internal int Value
					{
						[Mark]
						[Tag]
						get => 1;
					}
				}
				""",
		],

		[
			"a local function",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						return Local();

						[Mark, Tag]
						static int Local() => 1;
					}
				}
				""",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						return Local();

						[Mark]
						[Tag]
						static int Local() => 1;
					}
				}
				""",
		],

		[
			"a lambda",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						System.Func<int> bind = [Mark, Tag] () => 1;
						return bind();
					}
				}
				""",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						System.Func<int> bind = [Mark] [Tag] () => 1;
						return bind();
					}
				}
				""",
		],

		[
			"an enum member",

			"""
				internal enum Sample
				{
					[Mark, Tag]
					First,
				}
				""",

			"""
				internal enum Sample
				{
					[Mark]
					[Tag]
					First,
				}
				""",
		],

		[
			"a return list",

			"""
				internal sealed class Sample
				{
					[return: Mark, Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[return: Mark]
					[return: Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"an assembly list",

			"""
				[assembly: Mark, Tag]
				""",

			"""
				[assembly: Mark]
				[assembly: Tag]
				""",
		],

		[
			"a module list",

			"""
				[module: Mark, Tag]
				""",

			"""
				[module: Mark]
				[module: Tag]
				""",
		],

		[
			"three attributes",

			"""
				[Mark, Tag, System.Obsolete("Use Bind.")]
				internal sealed class Sample { }
				""",

			"""
				[Mark]
				[Tag]
				[System.Obsolete("Use Bind.")]
				internal sealed class Sample { }
				""",
		],

		[
			"a list on the line of its declaration",

			"""
				internal sealed class Sample
				{
					[Mark, Tag] internal int Value { get; set; }
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark] [Tag] internal int Value { get; set; }
				}
				""",
		],

		[
			"a list after another on its line",

			"""
				internal sealed class Sample
				{
					[Note] [Mark, Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Note] [Mark] [Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"a list with a comment after it",

			"""
				[Mark, Tag] // The sample is marked.
				internal sealed class Sample { }
				""",

			"""
				[Mark]
				[Tag] // The sample is marked.
				internal sealed class Sample { }
				""",
		],

		[
			"a list below a documentation comment",

			"""
				internal sealed class Sample
				{
					/// <summary>Binds.</summary>
					[Mark, Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					/// <summary>Binds.</summary>
					[Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(Split),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task EachAttributeGetsAListOfItsOwnInTheOrderItStands(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SplitAttributeListAnalyzer>(
			source + Postlude,
			SplitRuleOnly
		);

		Assert.HasCount(1, result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result, name);
		RoslynTestHarness.AssertChangeRidesDiagnostic(result, name);
	}

	public static IEnumerable<object[]> KeptWhole { get; } =
	[
		[
			"a list of one attribute",

			"""
				[Mark]
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"the list of a parameter",

			"""
				internal sealed class Sample
				{
					internal int Bind([Mark, Tag] int value) => value;
				}
				""",
		],

		[
			"the list of a type parameter",

			"""
				internal sealed class Sample<[Mark, Tag] T> { }
				""",
		],

		[
			"a comment inside a list",

			"""
				[Mark, /* The tag. */ Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a list on more than one line",

			"""
				[Mark,
					Tag]
				internal sealed class Sample { }
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(KeptWhole),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AListTheSplitCannotReachStaysAsWritten(string name, string source)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SplitAttributeListAnalyzer>(
			source + Postlude,
			SplitRuleOnly
		);

		Assert.IsEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(source + Postlude, result, name);
	}

	[TestMethod]
	public async Task ASplitKeepsTheSpacingInsideTheBrackets()
	{
		const string source = """
			internal sealed class Sample
			{
				[ return : Mark , Tag ]
				internal int Bind() => 1;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[ return : Mark ]
				[ return : Tag ]
				internal int Bind() => 1;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SplitAttributeListAnalyzer>(
			source + Postlude,
			SplitRuleOnly
		);

		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	[TestMethod]
	public async Task ASplitFixWorksWithoutTheChangeOfTheDiagnostic()
	{
		const string source = """
			[Mark, Tag]
			internal sealed class Sample { }
			""";

		const string fixedSource = """
			[Mark]
			[Tag]
			internal sealed class Sample { }
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunFixWithoutAdditionalLocationsAsync<SplitAttributeListAnalyzer>(
				source + Postlude,
				SplitRuleOnly
			);

		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	// Each new list adds a column, so an inline split can pass the limit and leave a line for ZA1001 to report.
	// The rule only reports, and CSharpier moves a member's lists to lines of their own, so nothing undoes the split.
	[TestMethod]
	public async Task AnInlineSplitCanPassTheLimitAndLeaveALongLine()
	{
		const string source = """
			internal sealed class Sample
			{
				[Mark, Tag] private int _value;
			}
			""";

		// The tab takes four columns, so the line takes 35 columns before the split and 36 after it.
		const string fixedSource = """
			internal sealed class Sample
			{
				[Mark] [Tag] private int _value;
			}
			""";

		Dictionary<string, string> limit = new() { ["stanza_max_line_length"] = "35" };

		AnalyzerRunResult split = await RoslynTestHarness.RunAsync<SplitAttributeListAnalyzer>(
			source + Postlude,
			SplitRuleOnly,
			analyzerConfigOptions: limit
		);

		Assert.AreEqual(
			DiagnosticDescriptors.SplitAttributeList.Id,
			Assert.ContainsSingle(split.Diagnostics).Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, split);

		// The attribute declarations below the class pass the limit too, so only the line of the lists is read.
		const int listLine = 2;

		AnalyzerRunResult before = await RoslynTestHarness.RunAsync<ShortenLongLineAnalyzer>(
			source + Postlude,
			TestRuleSets.Only(DiagnosticDescriptors.ShortenLongLine),
			analyzerConfigOptions: limit
		);

		AnalyzerRunResult after = await RoslynTestHarness.RunAsync<ShortenLongLineAnalyzer>(
			split.FixedText,
			TestRuleSets.Only(DiagnosticDescriptors.ShortenLongLine),
			analyzerConfigOptions: limit
		);

		Assert.DoesNotContain(listLine, before.DiagnosticLines);
		Assert.Contains(listLine, after.DiagnosticLines);
	}

	[TestMethod]
	public async Task AListWithASyntaxErrorIsLeftAlone()
	{
		const string source = "class Sample\n{\n\t[Mark, Tag\n\tvoid M() { }\n}\n";

		ImmutableArray<Diagnostic> diagnostics = await RoslynTestHarness.RunWithoutCompilingAsync(
			source,
			SplitRuleOnly
		);

		Assert.IsEmpty(
			diagnostics.Where(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.SplitAttributeList.Id
			)
		);
	}
}
