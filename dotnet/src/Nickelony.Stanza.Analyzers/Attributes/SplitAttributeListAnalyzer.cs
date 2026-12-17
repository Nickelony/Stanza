using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Attributes;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class SplitAttributeListAnalyzer() : AttributeListAnalyzer(StanzaRules.SplitAttributeList)
{
	protected override ImmutableArray<AttributeEdit> CreateEdits(AttributeListSyntax list, SyntaxNodeAnalysisContext context) =>
		AttributeEdits.CreateSplitEdit(list) is { } edit ? [edit] : [];
}
