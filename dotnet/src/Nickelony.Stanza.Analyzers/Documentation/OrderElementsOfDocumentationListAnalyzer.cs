using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Documentation;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class OrderElementsOfDocumentationListAnalyzer() : StanzaTreeAnalyzer(DiagnosticDescriptors.OrderElementsOfDocumentationList)
{
	protected override void Analyze(SyntaxTreeAnalysisContext context) => DocCommentAnalysis.ReportListElementOrder(context, Descriptor);
}
