using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Configuration;

internal static class ConfigurationFixture
{
	internal const string OrdinaryPart = "[System.Serializable] partial class PartialSample { }\n";

	internal const string GeneratedPart =
		"[System.CodeDom.Compiler.GeneratedCode(\"x\", \"1\")] partial class PartialSample { }\n";

	// Parses the files as a build does, so a section that does not match the path never reaches the analyzer.
	internal static async Task<ImmutableArray<Diagnostic>> ReportAsync(
		DiagnosticAnalyzer analyzer,
		string globalConfig,
		string editorConfig,
		(string Path, string Source)[] paths
	)
	{
		var set = AnalyzerConfigSet.Create(
			ImmutableArray.Create(
				AnalyzerConfig.Parse(globalConfig, "/.globalconfig"),
				AnalyzerConfig.Parse(editorConfig, "/.editorconfig")
			)
		);

		var compilation = CSharpCompilation.Create(
			"Probe",
			paths.Select(file => CSharpSyntaxTree.ParseText(file.Source, path: file.Path)),
			[MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]
		);

		ConfigSetProvider provider = new(set);

		return await compilation
			.WithAnalyzers([analyzer], new AnalyzerOptions([], provider))
			.GetAnalyzerDiagnosticsAsync();
	}

	private sealed class ConfigSetProvider(AnalyzerConfigSet set) : AnalyzerConfigOptionsProvider
	{
		public override AnalyzerConfigOptions GlobalOptions { get; } =
			new FixedConfigOptions(set.GlobalConfigOptions.AnalyzerOptions);

		public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) =>
			new FixedConfigOptions(set.GetOptionsForSourcePath(tree.FilePath).AnalyzerOptions);

		public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) =>
			FixedConfigOptions.Empty;
	}
}
