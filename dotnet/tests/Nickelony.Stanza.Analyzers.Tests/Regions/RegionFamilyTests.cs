using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Regions;

namespace Nickelony.Stanza.Analyzers.Tests.Regions;

[TestClass]
public sealed class RegionFamilyTests
{
	[TestMethod]
	[DataRow("", "@\"start", "end\"")]
	[DataRow("#define A\n", "@\"start", "end\"")]
	[DataRow("", "\"\"\"\nstart", "end\n\"\"\"")]
	[DataRow("#define A\n", "\"\"\"\nstart", "end\n\"\"\"")]
	public async Task RegionFixesLeaveStringDataAloneInEitherView(
		string view,
		string start,
		string end
	)
	{
		string fixedSource =
			view
			+ $$"""
				class C
				{
					string Read()
					{
				#if A
						return {{start}}
				#region Info
				#endregion
				{{end}};
				#else
						return "ok";
				#endif
					}
				}
				""";

		await AssertRegionsUnchangedAsync(fixedSource);
	}

	[TestMethod]
	[DataRow("", "#else")]
	[DataRow("#if A\n", "#else")]
	[DataRow("#if A || B\n", "#else")]
	[DataRow("", "#elif !A")]
	[DataRow("#if A || B\n", "#elif !A")]
	public async Task ABranchInsideAStringOrCommentCannotExposeItsRegionMarkers(
		string nested,
		string branch
	)
	{
		string close = nested.Length == 0 ? "" : "#endif\n";

		foreach (
			(string start, string end) in new[]
			{
				("string Read() => @\"start", "//\";"),
				("string Read() => \"\"\"\nstart", "/*\n\"\"\"; // */"),
				("/*", "// */"),
			}
		)
		{
			string source = $$"""
				class C
				{
				#if A
				{{nested}}{{start}}
				{{branch}}
				#region Info
				#endregion
				{{end}}
				{{close}}#endif
				}
				""";

			await AssertRegionsUnchangedAsync(source);
			await AssertRegionsUnchangedAsync("#define A\n" + source);
		}
	}

	private static async Task AssertRegionsUnchangedAsync(string fixedSource)
	{
		foreach (
			DiagnosticDescriptor descriptor in new[]
			{
				DiagnosticDescriptors.SeparateRegionMarker,
				DiagnosticDescriptors.NameClosingRegionDirective,
				DiagnosticDescriptors.RemoveEmptyRegions,
			}
		)
		{
			var options = new RunOptions([
				new SeparateRegionMarkerAnalyzer(),
				new NameClosingRegionDirectiveAnalyzer(),
				new RemoveEmptyRegionsAnalyzer(),
			])
			{
				DiagnosticOptions = TestRuleSets.Only(descriptor),
			};

			AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(fixedSource, options);
			Assert.IsEmpty(result.Diagnostics, descriptor.Id);
			RoslynTestHarness.AssertFixedText(fixedSource, result);
		}
	}
}
