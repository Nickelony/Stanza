using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.MarkupLiterals;

namespace Nickelony.Stanza.Analyzers.Tests.MarkupLiterals;

[TestClass]
public sealed class SeparateSlashOfSelfClosingMarkupElementTests
{
	[TestMethod]
	public async Task TheSpacedRulePutsOneSpaceBeforeEverySlash()
	{
		const string source = """"
			class C
			{
				void M()
				{
					const string markup = """
						<ItemGroup>
						  <Compile Include="a.cs"/>
						  <Compile Include="b.cs"   />
						  <Compile Include="c.cs"	/>
						  <None/>
						  <Compile Include="d.cs" />
						</ItemGroup>
						""";
				}
			}
			"""";

		const string fixedSource = """"
			class C
			{
				void M()
				{
					const string markup = """
						<ItemGroup>
						  <Compile Include="a.cs" />
						  <Compile Include="b.cs" />
						  <Compile Include="c.cs" />
						  <None />
						  <Compile Include="d.cs" />
						</ItemGroup>
						""";
				}
			}
			"""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateSlashOfSelfClosingMarkupElementAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement)
			);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AWrappedTagAndASlashOnItsOwnLineStayAsWritten()
	{
		const string source = """"
			class C
			{
				void M()
				{
					const string markup = """
						<ItemGroup>
						  <Compile
						    Include="a.cs"
						    />
						  <Compile Include="b.cs"
						  />
						</ItemGroup>
						""";
				}
			}
			"""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateSlashOfSelfClosingMarkupElementAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement)
			);

		Assert.IsEmpty(result.Diagnostics);
		RoslynTestHarness.AssertFixedText(source, result);
	}

	[TestMethod]
	public async Task PreservedSpaceTextAndAttributesStayAsWritten()
	{
		const string source = """"
			class C
			{
				void M()
				{
					const string markup = """
						<root note="a/>b">
						  <pre xml:space="preserve"><b/></pre>
						  text <b/> and more
						  <a x="1"/>
						</root>
						""";
				}
			}
			"""";

		const string fixedSource = """"
			class C
			{
				void M()
				{
					const string markup = """
						<root note="a/>b">
						  <pre xml:space="preserve"><b/></pre>
						  text <b /> and more
						  <a x="1" />
						</root>
						""";
				}
			}
			"""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateSlashOfSelfClosingMarkupElementAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement)
			);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AUtf8LiteralIsSeparatedToo()
	{
		const string source = """"
			class C
			{
				void M()
				{
					var markup = """
						<root>
						  <a/>
						</root>
						"""u8;
				}
			}
			"""";

		const string fixedSource = """"
			class C
			{
				void M()
				{
					var markup = """
						<root>
						  <a />
						</root>
						"""u8;
				}
			}
			"""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateSlashOfSelfClosingMarkupElementAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AFileEnablingBothHalvesGetsTheSpacedShapeFromThisRule()
	{
		const string source = """"
			class C
			{
				void M()
				{
					const string markup = """
						<root>
						  <a/>
						</root>
						""";
				}
			}
			"""";

		const string fixedSource = """"
			class C
			{
				void M()
				{
					const string markup = """
						<root>
						  <a />
						</root>
						""";
				}
			}
			"""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.MarkupSlashRulesEnabled
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task APragmaThatSilencesTheTightRuleLeavesTheGapToTheSpacedOne()
	{
		string source = $$""""
			class C
			{
				void M()
				{
					#pragma warning disable {{DiagnosticDescriptors.KeepSlashOfSelfClosingMarkupElementTight.Id}}
					const string markup = """
						<root>
						  <a/>
						</root>
						""";
				}
			}
			"""";

		string fixedSource = $$""""
			class C
			{
				void M()
				{
					#pragma warning disable {{DiagnosticDescriptors.KeepSlashOfSelfClosingMarkupElementTight.Id}}
					const string markup = """
						<root>
						  <a />
						</root>
						""";
				}
			}
			"""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.MarkupSlashRulesEnabled
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Roslyn counts U+0085, U+2028 and U+2029 as line breaks inside a value line, and the compiler strips the indentation after each one,
	// so a slash after a break sits on a later file line and that many columns into it.
	[TestMethod]
	[DataRow("\u0085", "\n", "")]
	[DataRow("\u2028", "\n", "")]
	[DataRow("\u2029", "\n", "")]
	[DataRow("\u0085", "\n", "\t\t\t\t\t")]
	[DataRow("\u2028", "\n", "\t\t\t\t\t")]
	[DataRow("\u2029", "\n", "\t\t\t\t\t")]
	[DataRow("\u2028", "\r\n", "")]
	[DataRow("\u2028", "\r\n", "\t\t\t\t\t")]
	[DataRow("\u2028", "\n", "  ")]
	public async Task ASlashIsReportedWhereRoslynPutsIt(
		string separator,
		string eol,
		string indentation
	)
	{
		string cut = separator + indentation;

		string[] lines =
		[
			"class C",
			"{",
			"\tconst string markup = \"\"\"",
			indentation + "<root>",
			indentation + "  <a/>",
			indentation + "  <b>one" + cut + "two" + cut + "three</b><c/>",
			indentation + "  <d>x" + cut + "</d><e/>" + cut + "<f/>",
			indentation + "\t<g/>",
			indentation + "</root>",
			indentation + "\"\"\";",
			"}",
		];

		string source = string.Join(eol, lines) + eol;

		var expected = new List<(int Line, int Column)>();
		var text = SourceText.From(source);

		for (
			int at = source.IndexOf("/>", StringComparison.Ordinal);
			at >= 0;
			at = source.IndexOf("/>", at + 1, StringComparison.Ordinal)
		)
		{
			LinePosition position = text.Lines.GetLinePosition(at);
			expected.Add((position.Line, position.Character));
		}

		AnalyzerRunResult result = await RoslynTestHarness.ReportAsync(
			source,

			new RunOptions([new SeparateSlashOfSelfClosingMarkupElementAnalyzer()])
			{
				DiagnosticOptions = TestRuleSets.Only(
					DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement
				),
			}
		);

		Assert.HasCount(5, expected);

		var actual = result
			.Diagnostics.Select(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition)
			.Select(position => (position.Line, position.Character))
			.ToList();

		Assert.AreSequenceEqual(expected, actual, SequenceOrder.InAnyOrder);
	}

	[TestMethod]
	[DoNotParallelize]
	public void ManySlashesOnOneValueLineAreReportedInUnderFiveSeconds()
	{
		// Twenty thousand slashes on one line take about two seconds, and a position read from the line start for each takes about seven.
		string source =
			"class C\n{\n\tconst string markup = \"\"\"\n\t\t<root>\n\t\t"
			+ string.Concat(Enumerable.Repeat("<a/>", 20_000))
			+ "\n\t\t</root>\n\t\t\"\"\";\n}\n";

		LinearCost.AssertWalkEndsWithin(
			milliseconds: 5_000,
			source,

			_ =>
			{
				AnalyzerRunResult result = RoslynTestHarness
					.ReportAsync(
						source,

						new RunOptions([new SeparateSlashOfSelfClosingMarkupElementAnalyzer()])
						{
							DiagnosticOptions = TestRuleSets.Only(
								DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement
							),
						}
					)
					.GetAwaiter()
					.GetResult();

				Assert.HasCount(20_000, result.Diagnostics);
			}
		);
	}
}
