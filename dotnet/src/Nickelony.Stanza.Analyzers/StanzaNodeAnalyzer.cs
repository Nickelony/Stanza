using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Base of an analyzer that reports one rule on the node kinds it names.</summary>
internal abstract class StanzaNodeAnalyzer(DiagnosticDescriptor descriptor, ImmutableArray<SyntaxKind> kinds) : StanzaAnalyzer(descriptor)
{
	/// <summary>The node kinds the analyzer judges.</summary>
	public ImmutableArray<SyntaxKind> Kinds { get; } = kinds;

	/// <summary>
	/// Judges a node the way the registered action does, for the survey that counts a rule's places off the
	/// host's schedule.
	/// </summary>
	public void Run(SyntaxNodeAnalysisContext context) => Analyze(context);

	protected sealed override void AddActions(AnalysisContext context) => context.RegisterSyntaxNodeAction(Analyze, Kinds);
	protected abstract void Analyze(SyntaxNodeAnalysisContext context);
}
