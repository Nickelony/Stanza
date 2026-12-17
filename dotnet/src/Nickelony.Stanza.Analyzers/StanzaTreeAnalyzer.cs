using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Base of an analyzer that judges a whole file from its syntax alone.</summary>
internal abstract class StanzaTreeAnalyzer(DiagnosticDescriptor descriptor) : StanzaAnalyzer(descriptor)
{
	/// <summary>
	/// Judges a tree the way the registered action does, for the survey that counts a rule's places off the
	/// host's schedule.
	/// </summary>
	public void Run(SyntaxTreeAnalysisContext context) => Analyze(context);

	protected sealed override void AddActions(AnalysisContext context) => context.RegisterSyntaxTreeAction(Analyze);
	protected abstract void Analyze(SyntaxTreeAnalysisContext context);
}
