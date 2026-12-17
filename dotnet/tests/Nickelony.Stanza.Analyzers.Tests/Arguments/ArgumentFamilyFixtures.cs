using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.Arguments;

internal static class ArgumentFamilyFixtures
{
	internal static void AssertBindingsKept(string source, string fixedSource)
	{
		foreach (string[] symbols in new[] { System.Array.Empty<string>(), ["A"] })
		{
			Assert.AreSequenceEqual(
				ReadBindings(source, symbols),
				ReadBindings(fixedSource, symbols)
			);
		}
	}

	private static string[] ReadBindings(string source, string[] symbols)
	{
		// The analyzer fixture selects its active view with a leading definition.
		// Recompile the same body with only the parse options choosing the view.
		if (source.StartsWith("#define A", System.StringComparison.Ordinal))
			source = source[(source.IndexOf('\n') + 1)..];

		SyntaxTree tree = CSharpSyntaxTree.ParseText(
			source,
			new CSharpParseOptions(preprocessorSymbols: symbols)
		);

		var compilation = CSharpCompilation.Create(
			assemblyName: "Calls",
			syntaxTrees: [tree],
			references: RoslynTestHarness.MetadataReferences,
			options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
		);

		foreach (Diagnostic diagnostic in compilation.GetDiagnostics())
		{
			Assert.AreNotEqual(
				DiagnosticSeverity.Error,
				diagnostic.Severity,
				diagnostic.ToString()
			);
		}

		SemanticModel model = compilation.GetSemanticModel(tree);

		return
		[
			.. tree.GetRoot()
				.DescendantNodes()
				.Where(static node =>
					node
						is InvocationExpressionSyntax
							or BaseObjectCreationExpressionSyntax
							or BinaryExpressionSyntax
							or ElementAccessExpressionSyntax
							or ElementBindingExpressionSyntax
					|| node.IsKind(SyntaxKind.AddAssignmentExpression)
				)
				.Select(node => model.GetSymbolInfo(node).Symbol!.ToDisplayString()),
		];
	}

	internal static IReadOnlyDictionary<string, ReportDiagnostic> BothRules { get; } =
		TestRuleSets.Only(
			DiagnosticDescriptors.NameArgumentsOfCall,
			DiagnosticDescriptors.RemoveRedundantArgumentName
		);

	internal static Dictionary<string, string> Config(
		int? minArguments = null,
		string? matchingName = null,
		string? nameCase = null,
		string? literals = null
	)
	{
		var config = new Dictionary<string, string>();

		if (minArguments is not null)
		{
			config["stanza_named_argument_min_arguments"] = minArguments.Value.ToString(
				CultureInfo.InvariantCulture
			);
		}

		if (matchingName is not null)
			config["stanza_named_argument_match"] = matchingName;

		if (nameCase is not null)
			config["stanza_named_argument_case"] = nameCase;

		if (literals is not null)
			config["stanza_named_argument_literals"] = literals;

		return config;
	}
}
