using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Configuration;

/// <summary>Collects each setting once, at the first source file by path where the report is visible.</summary>
internal sealed class ConfigurationReports(DiagnosticDescriptor descriptor)
{
	private readonly record struct Reach(SyntaxTree Tree, bool IsHidden);

	public void AddActions(
		CompilationStartAnalysisContext start,
		Func<AnalyzerConfigOptions, IEnumerable<(string Key, string Value)>> find,
		Func<string, string, Location, Diagnostic> build,
		bool includeGlobalKeys
	)
	{
		AnalyzerConfigOptionsProvider provider = start.Options.AnalyzerConfigOptionsProvider;
		ConcurrentDictionary<(string Key, string Value), Reach> reaches = new();

		start.RegisterSemanticModelAction(context =>
		{
			SyntaxTree syntaxTree = context.SemanticModel.SyntaxTree;
			AnalyzerConfigOptions options = provider.GetOptions(syntaxTree);
			Reach? reach = null;

			foreach ((string Key, string Value) setting in find(options))
			{
				context.CancellationToken.ThrowIfCancellationRequested();
				RuleScope scope = new(start.Compilation.Options, syntaxTree, context.CancellationToken);

				reach ??= new Reach(
					syntaxTree,
					StanzaRuleState.IsCheckDisabled(scope, options, descriptor) || HidesReport(context.SemanticModel, context.CancellationToken)
				);

				Reach candidate = reach.Value;
				_ = reaches.AddOrUpdate(setting, candidate, (_, held) => IsBefore(candidate, held) ? candidate : held);
			}
		});

		start.RegisterCompilationEndAction(end =>
		{
			// An unknown global key still has no reader. A global value can be overridden in every source file.
			if (includeGlobalKeys)
			{
				foreach ((string Key, string Value) setting in find(provider.GlobalOptions).Where(setting => !reaches.ContainsKey(setting)))
					end.ReportDiagnostic(build(setting.Key, setting.Value, Location.None));
			}

			foreach (
				KeyValuePair<(string Key, string Value), Reach> pair in reaches
					.OrderBy(pair => pair.Key.Key, StringComparer.Ordinal)
					.ThenBy(pair => pair.Key.Value, StringComparer.Ordinal)
			)
			{
				SyntaxTree syntaxTree = pair.Value.Tree;
				var location = Location.Create(syntaxTree, syntaxTree.GetRoot(end.CancellationToken).GetFirstToken().Span);

				end.ReportDiagnostic(build(pair.Key.Key, pair.Key.Value, location));
			}
		});
	}

	private static bool IsBefore(Reach reach, Reach other) =>
		reach.IsHidden != other.IsHidden ? !reach.IsHidden : string.CompareOrdinal(reach.Tree.FilePath, other.Tree.FilePath) < 0;

	/// <summary>Roslyn also suppresses a report in a hidden line or on a generated declaration.</summary>
	private bool HidesReport(SemanticModel semanticModel, CancellationToken cancellationToken)
	{
		SyntaxTree syntaxTree = semanticModel.SyntaxTree;
		SyntaxToken first = syntaxTree.GetRoot(cancellationToken).GetFirstToken();

		if (syntaxTree.GetLineVisibility(first.SpanStart, cancellationToken) == LineVisibility.Hidden)
			return true;

		if (
			first.Parent is AttributeListSyntax { Parent: MemberDeclarationSyntax declaration }
			&& semanticModel.GetDeclaredSymbol(declaration, cancellationToken) is { } symbol
			&& symbol
				.GetAttributes()
				.Any(attribute =>
					// The symbol merges attributes from every part, even two in the same file.
					attribute.ApplicationSyntaxReference
						is { } source
					&& source.SyntaxTree == syntaxTree
					&& declaration.Span.Contains(source.Span)
					&& attribute.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute"
				)
		)
		{
			return true;
		}

		bool isHidden = false;

		foreach (SyntaxTrivia trivia in first.LeadingTrivia)
		{
			if (trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax { IsActive: true } pragma && NamesRule(pragma))
				isHidden = pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword);
		}

		return isHidden;
	}

	private bool NamesRule(PragmaWarningDirectiveTriviaSyntax pragma) =>
		pragma.ErrorCodes.Count == 0 || pragma.ErrorCodes.Any(code => StanzaPragmas.ReadCode(code) == descriptor.Id);
}
