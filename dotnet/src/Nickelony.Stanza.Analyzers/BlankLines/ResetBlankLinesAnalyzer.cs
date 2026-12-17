using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>
/// Removes the blank lines of a <c>stanza-format --reset</c> run before the other rules add theirs back.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class ResetBlankLinesAnalyzer() : StanzaTreeAnalyzer(DiagnosticDescriptors.ResetBlankLines)
{
	protected override void Analyze(SyntaxTreeAnalysisContext context)
	{
		SyntaxNode root = context.Tree.GetRoot(context.CancellationToken);
		SourceText sourceText = context.Tree.GetText(context.CancellationToken);

		// The reported span holds exactly the lines to remove, so the fix needs nothing more than the diagnostic.
		foreach (TextSpan span in BlankLineSurplus.CollectResetSpans(root, sourceText, context.CancellationToken))
			context.ReportDiagnostic(Diagnostic.Create(Descriptor, Location.Create(context.Tree, span)));
	}
}
