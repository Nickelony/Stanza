using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Attributes;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Attributes;

[TestClass]
public sealed class JoinNeighboringAttributeListsTests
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

	private static IReadOnlyDictionary<string, ReportDiagnostic> JoinRuleOnly { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.JoinNeighboringAttributeLists);

	public static IEnumerable<object[]> Joined { get; } =
	[
		[
			"a type",

			"""
				[Mark]
				[Tag]
				internal sealed class Sample { }
				""",

			"""
				[Mark, Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a member",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark, Tag]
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
						[Mark]
						[Tag]
						get => 1;
					}
				}
				""",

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
		],

		[
			"a local function",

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
		],

		[
			"a lambda",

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
		],

		[
			"an enum member",

			"""
				internal enum Sample
				{
					[Mark]
					[Tag]
					First,
				}
				""",

			"""
				internal enum Sample
				{
					[Mark, Tag]
					First,
				}
				""",
		],

		[
			"two return lists",

			"""
				internal sealed class Sample
				{
					[return: Mark]
					[return: Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[return: Mark, Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"two assembly lists",

			"""
				[assembly: Mark]
				[assembly: Tag]
				""",

			"""
				[assembly: Mark, Tag]
				""",
		],

		[
			"two module lists",

			"""
				[module: Mark]
				[module: Tag]
				""",

			"""
				[module: Mark, Tag]
				""",
		],

		[
			"three lists",

			"""
				[Mark]
				[Tag]
				[Note]
				internal sealed class Sample { }
				""",

			"""
				[Mark, Tag, Note]
				internal sealed class Sample { }
				""",
		],

		[
			"lists on one line",

			"""
				internal sealed class Sample
				{
					[Mark] [Tag] internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark, Tag] internal int Bind() => 1;
				}
				""",
		],

		[
			"lists with a blank line between them",

			"""
				[Mark]

				[Tag]
				internal sealed class Sample { }
				""",

			"""
				[Mark, Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a list with arguments",

			"""
				[Mark]
				[System.Obsolete("Use Bind.")]
				internal sealed class Sample { }
				""",

			"""
				[Mark, System.Obsolete("Use Bind.")]
				internal sealed class Sample { }
				""",
		],

		[
			"lists of one target around a list of another",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag]
					[return: Mark]
					[return: Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark, Tag]
					[return: Mark, Tag]
					internal int Bind() => 1;
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(Joined),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task NeighboringListsOfOneTargetAreJoinedInTheOrderTheyStand(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly
			);

		Assert.IsNotEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result, name);
		RoslynTestHarness.AssertChangeRidesDiagnostic(result, name);
	}

	public static IEnumerable<object[]> KeptApart { get; } =
	[
		[
			"lists of different targets",

			"""
				internal sealed class Sample
				{
					[return: Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"a comment between the lists",

			"""
				[Mark]
				// The tag marks the sample.
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a comment after the first list",

			"""
				[Mark] // The mark comes first.
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a comment inside a list",

			"""
				[Mark /* first */]
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a list on more than one line",

			"""
				[
					Mark
				]
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"the lists of a parameter",

			"""
				internal sealed class Sample
				{
					internal int Bind([Mark] [Tag] int value) => value;
				}
				""",
		],

		[
			"the lists of a type parameter",

			"""
				internal sealed class Sample<[Mark] [Tag] T> { }
				""",
		],

		[
			"assembly lists with a blank line between them",

			"""
				[assembly: Mark]

				[assembly: Tag]
				""",
		],

		[
			"an assembly list and a module list",

			"""
				[assembly: Mark]
				[module: Tag]
				""",
		],

		[
			"a declaration that the join would leave on one line",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag] internal int Value { get; set; }
				}
				""",
		],

		[
			"a single list",

			"""
				[Mark, Tag]
				internal sealed class Sample { }
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(KeptApart),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ListsTheJoinCannotReachStayAsWritten(string name, string source)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly
			);

		Assert.IsEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(source + Postlude, result, name);
	}

	[TestMethod]
	public async Task ADirectiveBetweenTheListsKeepsThemApartInEveryView()
	{
		const string source = """
			[Mark]
			#if A
			[Tag]
			#endif
			[Note]
			internal sealed class Sample { }
			""";

		foreach (string symbols in new[] { string.Empty, "#define A\n" })
		{
			AnalyzerRunResult result =
				await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
					symbols + source + Postlude,
					JoinRuleOnly
				);

			Assert.IsEmpty(result.Diagnostics, $"The lists are judged with [{symbols.Trim()}].");
		}
	}

	[TestMethod]
	public async Task AJoinStopsWhereTheLineWouldPassTheLimit()
	{
		const string source = """
			internal sealed class Sample
			{
				[Mark]
				[Tag]
				[Note]
				internal int Bind() => 1;
			}
			""";

		// The tab takes four columns, so the line that joins every list takes 21.
		const string fixedSource = """
			internal sealed class Sample
			{
				[Mark, Tag]
				[Note]
				internal int Bind() => 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly,

				analyzerConfigOptions: new Dictionary<string, string>
				{
					["stanza_max_line_length"] = "20",
				}
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	[TestMethod]
	public async Task NoLimitJoinsListsOnLaterLinesAtAnyWidth()
	{
		const string declaration = """


			[System.AttributeUsage(System.AttributeTargets.All, AllowMultiple = true)]
			internal sealed class TextAttribute : System.Attribute
			{
				public TextAttribute(string text) => Text = text;

				public string Text { get; }
			}
			""";

		const string source = """
			internal sealed class Sample
			{
				[Text("The first text is long enough to fill most of a line on its own.")]
				[Text("The second text is just as long, so the joined line passes 120.")]
				internal int Bind() => 1;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[Text("The first text is long enough to fill most of a line on its own."), Text("The second text is just as long, so the joined line passes 120.")]
				internal int Bind() => 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + declaration,
				JoinRuleOnly,

				analyzerConfigOptions: new Dictionary<string, string>
				{
					["stanza_max_line_length"] = "0",
				}
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource + declaration, result);
	}

	[TestMethod]
	public async Task AJoinOnOneLineIsMadePastTheLimitBecauseItNeverWidensTheLine()
	{
		const string source = """
			internal sealed class Sample
			{
				[Mark] [Tag] internal int Bind() => 1;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[Mark, Tag] internal int Bind() => 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly,

				analyzerConfigOptions: new Dictionary<string, string>
				{
					["stanza_max_line_length"] = "20",
				}
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	[TestMethod]
	public async Task TheLimitMeasuresTheListsThatJoinOnTheLineBelow()
	{
		// Measured with the list after it as written, the joined line takes 22 columns, but that list joins too, so the line takes 21.
		const string source = """
			internal sealed class Sample
			{
				[Mark]
				[Tag] [Note]
				internal int Bind() => 1;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[Mark, Tag, Note]
				internal int Bind() => 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly,

				analyzerConfigOptions: new Dictionary<string, string>
				{
					["stanza_max_line_length"] = "21",
				}
			);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	[TestMethod]
	public async Task EachFixOfAJoinWritesTheTextOfAFixAll()
	{
		const string source = """
			internal sealed class Sample
			{
				[Mark]
				[Tag]
				[Note]
				internal int Bind() => 1;

				[Mark] [Tag]
				[Note]
				internal int Find() => 1;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[Mark, Tag]
				[Note]
				internal int Bind() => 1;

				[Mark, Tag]
				[Note]
				internal int Find() => 1;
			}
			""";

		var options = new RunOptions([new JoinNeighboringAttributeListsAnalyzer()])
		{
			DiagnosticOptions = JoinRuleOnly,

			AnalyzerConfigOptions = new Dictionary<string, string>
			{
				["stanza_max_line_length"] = "20",
			},
		};

		foreach (bool bottom in new[] { false, true })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source + Postlude,

				options with
				{
					FixesBottomFirst = bottom,
				}
			);

			RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
		}

		await RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
			fixedSource + Postlude,
			source + Postlude,
			options
		);
	}

	[TestMethod]
	public async Task AJoinFixWorksWithoutTheChangeOfTheDiagnostic()
	{
		const string source = """
			[Mark]
			[Tag]
			internal sealed class Sample { }
			""";

		const string fixedSource = """
			[Mark, Tag]
			internal sealed class Sample { }
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunFixWithoutAdditionalLocationsAsync<JoinNeighboringAttributeListsAnalyzer>(
				source + Postlude,
				JoinRuleOnly
			);

		RoslynTestHarness.AssertFixedText(fixedSource + Postlude, result);
	}

	[TestMethod]
	[DataRow("a member", "class Sample\n{\n\tprivate int _value;\n\n\t[Mark]\n\t[Tag]\n}\n")]
	[DataRow("a statement", "class Sample\n{\n\tvoid M()\n\t{\n\t\t[Mark]\n\t\t[Tag]\n\t}\n}\n")]
	public async Task ListsWithNoDeclarationYetAreLeftAlone(string name, string source)
	{
		ImmutableArray<Diagnostic> diagnostics = await RoslynTestHarness.RunWithoutCompilingAsync(
			source,
			JoinRuleOnly
		);

		Assert.IsEmpty(
			diagnostics.Where(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.JoinNeighboringAttributeLists.Id
			),

			name
		);
	}
}
