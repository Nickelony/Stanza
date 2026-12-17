using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Documentation;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class LayOutDocumentationCommentAnalyzer() : StanzaCompilationTreeAnalyzer(DiagnosticDescriptors.LayOutDocumentationComment)
{
	protected override void Analyze(SyntaxTreeAnalysisContext context, CompilationOptions compilationOptions) =>
		DocCommentAnalysis.ReportCommentLayout(context, compilationOptions, descriptor: Descriptor, markParagraphs: false);
}
