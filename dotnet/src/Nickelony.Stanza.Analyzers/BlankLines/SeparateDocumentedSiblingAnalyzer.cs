using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class SeparateDocumentedSiblingAnalyzer() : StanzaRuleAnalyzer(StanzaRules.SeparateDocumentedSibling)
{
	protected override void Analyze(SyntaxNodeAnalysisContext context) =>
		RequiredBlankLineAnalysis.ReportCommentedSiblingGaps(context, StanzaSyntax.ReadSiblings(context.Node), Rule);
}
