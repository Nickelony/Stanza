using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Attributes;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class JoinNeighboringAttributeListsAnalyzer() : AttributeListAnalyzer(StanzaRules.JoinNeighboringAttributeLists)
{
	/// <summary>
	/// Reads the line limit only at the first list of a declaration, where the joins of its lists are decided.
	/// </summary>
	protected override ImmutableArray<AttributeEdit> CreateEdits(AttributeListSyntax list, SyntaxNodeAnalysisContext context) =>
		AttributeEdits.IsFirstOfItsOwner(list) ? AttributeEdits.CreateJoinEdits(list, StanzaOptions.From(context.Options, list.SyntaxTree)) : [];
}
