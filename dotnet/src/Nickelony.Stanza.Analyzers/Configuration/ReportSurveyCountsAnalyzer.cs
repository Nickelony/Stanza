using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Configuration;

/// <summary>Reports each file whose <c>stanza_survey</c> is true, and the counts a survey reads from it.</summary>
/// <remarks>
/// Roslyn never calls the action for a generated file, so a survey measures the files reported here and no others.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class ReportSurveyCountsAnalyzer() : StanzaAnalyzer(DiagnosticDescriptors.ReportSurveyCounts)
{
	/// <summary>The single rules that count their followed places, found by the ID of their descriptor.</summary>
	/// <remarks>
	/// A rule joins by its ID here, once its judging code reports the places it finds followed.
	/// </remarks>
	internal static ImmutableArray<string> CountedRuleIds { get; } =
	["ZA0001", "ZA0002", "ZA0004", "ZA0007", "ZA0009", "ZA0010", "ZA0013", "ZA0017", "ZA0019", "ZA0051", "ZA0203", "ZA0206", "ZA0951"];

	private static readonly Lazy<Counted> s_counted = new(BuildCounted);

	protected override void AddActions(AnalysisContext context) => context.RegisterSemanticModelAction(Analyze);

	/// <summary>
	/// Finds the analyzers of the counted rules among the analyzer types, so no family is named here.
	/// </summary>
	private static Counted BuildCounted()
	{
		List<StanzaNodeAnalyzer> nodes = [];
		List<StanzaTreeAnalyzer> trees = [];

		foreach (Type type in typeof(StanzaAnalyzer).Assembly.GetTypes())
		{
			if (type.IsAbstract || !typeof(StanzaAnalyzer).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) is not { } constructor)
				continue;

			var analyzer = (StanzaAnalyzer)constructor.Invoke([]);

			if (!CountedRuleIds.Contains(analyzer.SupportedDiagnostics[0].Id))
				continue;

			if (analyzer is StanzaNodeAnalyzer node)
				nodes.Add(node);
			else if (analyzer is StanzaTreeAnalyzer tree)
				trees.Add(tree);
		}

		ILookup<SyntaxKind, StanzaNodeAnalyzer> byKind = nodes
			.SelectMany(static node => node.Kinds.Distinct().Select(kind => (kind, node)))
			.ToLookup(static pair => pair.kind, static pair => pair.node);

		return new Counted(byKind, [.. trees]);
	}

	// The contexts are built by hand because a rule that is off is never scheduled, and the host builds none for it.
	// Roslyn marks the constructors obsolete for a host that wants the whole run; a survey needs one rule at a time.
#pragma warning disable CS0618
	private void Analyze(SemanticModelAnalysisContext context)
	{
		SemanticModel semanticModel = context.SemanticModel;
		SyntaxTree tree = semanticModel.SyntaxTree;

		// The first character comes before any #line directive, so the error log names the file itself and never a path a directive maps to.
		// It spans one character where the file has one, because an editor draws nothing for an empty span.
		var location = Location.Create(tree, new TextSpan(0, Math.Min(1, tree.Length)));

		// The key is read once for the tree, and a file that does not set it costs one more read, of the global config.
		// A file that turns off the key a global config turns on says so, because a survey would otherwise drop it without a word.
		if (!StanzaOptions.From(context.Options, tree).Surveys)
		{
			if (StanzaOptions.SurveysGlobally(context.Options))
				Report(context, location, "off");

			return;
		}

		SyntaxNode root = tree.GetRoot(context.CancellationToken);

		// The host hides the findings of generated code, which the contexts built here would not, so a file that names it reports nothing.
		if (HasGeneratedType(root))
			return;

		// The file reports itself first, so a file with no counted place is still one the survey measures.
		Report(context, location, "file");

		Counted counted = s_counted.Value;
		var survey = new SurveyOptions(context.Options);

		foreach (StanzaTreeAnalyzer analyzer in counted.Trees)
		{
			analyzer.Run(
				new SyntaxTreeAnalysisContext(
					tree,
					options: survey,
					reportDiagnostic: static _ => { },
					isSupportedDiagnostic: static _ => true,
					cancellationToken: context.CancellationToken
				)
			);
		}

		foreach (SyntaxNode node in root.DescendantNodesAndSelf())
		{
			context.CancellationToken.ThrowIfCancellationRequested();

			foreach (StanzaNodeAnalyzer analyzer in counted.ByKind[node.Kind()])
			{
				analyzer.Run(
					new SyntaxNodeAnalysisContext(
						node,
						semanticModel,
						options: survey,
						reportDiagnostic: static _ => { },
						isSupportedDiagnostic: static _ => true,
						cancellationToken: context.CancellationToken
					)
				);
			}
		}

		foreach (KeyValuePair<string, int> followed in survey.Followed.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
			Report(context, location, "followed " + followed.Key + " " + followed.Value.ToString(CultureInfo.InvariantCulture));

		foreach (KeyValuePair<string, int> calls in survey.Receivers.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
			Report(context, location, "receiver " + calls.Key + " " + calls.Value.ToString(CultureInfo.InvariantCulture));
	}
#pragma warning restore CS0618

	/// <summary>Whether any identifier of the file names a generated-code attribute.</summary>
	/// <remarks>
	/// Such a file does not report itself either, so the survey leaves it out with its findings.
	/// </remarks>
	private static bool HasGeneratedType(SyntaxNode root)
	{
		foreach (SyntaxToken token in root.DescendantTokens())
		{
			if (
				token.IsKind(SyntaxKind.IdentifierToken)
				&& token.Text is "GeneratedCode" or "GeneratedCodeAttribute" or "CompilerGenerated" or "CompilerGeneratedAttribute"
			)
			{
				return true;
			}
		}

		return false;
	}

	private void Report(SemanticModelAnalysisContext context, Location location, string text) =>
		context.ReportDiagnostic(Diagnostic.Create(Descriptor, location, text));

	private sealed record Counted(ILookup<SyntaxKind, StanzaNodeAnalyzer> ByKind, ImmutableArray<StanzaTreeAnalyzer> Trees);
}
