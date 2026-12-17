using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class KeepAttributeWithDeclarationAnalyzer() : StanzaRuleAnalyzer(StanzaRules.KeepAttributeWithDeclaration)
{
	protected override void Analyze(SyntaxNodeAnalysisContext context)
	{
		var list = (AttributeListSyntax)context.Node;

		// An `[assembly:]` or `[module:]` list belongs to the file and not to a declaration.
		if (list.Parent is CompilationUnitSyntax)
			return;

		SyntaxToken close = list.CloseBracketToken;
		SyntaxToken next = close.GetNextToken();

		// A list still being typed has no declaration below it, so the token after it closes the block, the list or the brackets around it,
		// or the parser fills in the missing tokens of a statement it makes up around the list.
		if (list.Parent is not { } owner || !owner.Span.Contains(next.SpanStart) || close.GetNextToken(includeZeroWidth: true).IsMissing)
			return;

		// No attribute applies to an empty statement or to an expression statement, which is how the parser reads a list above `default:`.
		if (owner is EmptyStatementSyntax or ExpressionStatementSyntax)
			return;

		// A comment or a directive in the gap stays as written, so only whitespace may lie between the list and what it belongs to.
		if (close.IsMissing || next.IsKind(SyntaxKind.None) || next.LeadingTrivia.Any(static trivia => !StanzaTrivia.IsLayout(trivia)))
			return;

		RemovableBlankLineAnalysis.ReportRemovableBlankLine(context, anchor: close, neighbor: next, rule: Rule);
	}
}
