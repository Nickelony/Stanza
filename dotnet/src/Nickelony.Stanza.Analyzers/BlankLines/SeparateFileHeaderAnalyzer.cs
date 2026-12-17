using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class SeparateFileHeaderAnalyzer() : StanzaRuleAnalyzer(StanzaRules.SeparateFileHeader)
{
	protected override void Analyze(SyntaxNodeAnalysisContext context) => BlankLineFileHeaders.ReportFileHeaderGap(context, Rule);
}
