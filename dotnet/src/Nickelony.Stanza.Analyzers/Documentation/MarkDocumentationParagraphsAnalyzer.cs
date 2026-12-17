using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Documentation;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class MarkDocumentationParagraphsAnalyzer() : StanzaCompilationTreeAnalyzer(DiagnosticDescriptors.MarkDocumentationParagraphs)
{
	protected override void Analyze(SyntaxTreeAnalysisContext context, CompilationOptions compilationOptions) =>
		DocCommentAnalysis.ReportCommentLayout(context, compilationOptions, descriptor: Descriptor, markParagraphs: true);
}
