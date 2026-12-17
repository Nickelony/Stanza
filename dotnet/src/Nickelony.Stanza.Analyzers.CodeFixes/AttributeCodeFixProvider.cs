using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Nickelony.Stanza.Analyzers.Attributes;

namespace Nickelony.Stanza.Analyzers.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AttributeCodeFixProvider))]
[Shared]
internal sealed class AttributeCodeFixProvider : StanzaCodeFixProvider
{
	private static readonly FixTable s_fixes = new([
		FixRow.For(
			DiagnosticDescriptors.JoinNeighboringAttributeLists,
			"Join the attribute lists",

			FromCarriedChange(
				static (document, cancellationToken) => AttributeEdits.CreateJoinEdits(document.Root, ReadOptions(document), cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.SplitAttributeList,
			"Split the attribute list",
			FromCarriedChange(static (document, cancellationToken) => AttributeEdits.CreateSplitEdits(document.Root, cancellationToken))
		),
	]);

	protected override FixTable Fixes => s_fixes;

	private static StanzaOptions ReadOptions(FixDocument document) =>
		StanzaOptions.From(document.Document.Project.AnalyzerOptions, document.Root.SyntaxTree);
}
