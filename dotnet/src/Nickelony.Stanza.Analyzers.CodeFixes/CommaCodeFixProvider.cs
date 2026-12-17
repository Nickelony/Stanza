using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Nickelony.Stanza.Analyzers.Commas;

namespace Nickelony.Stanza.Analyzers.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CommaCodeFixProvider))]
[Shared]
internal sealed class CommaCodeFixProvider : StanzaCodeFixProvider
{
	private static readonly FixTable s_fixes = new([
		FixRow.For(
			DiagnosticDescriptors.AddTrailingPatternComma,
			"Add the trailing pattern comma",

			FromCarriedChange(
				static (document, cancellationToken) =>
					CommaEdits.CreateAddEdits(document.Root, StanzaRules.AddTrailingPatternComma, cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.RemoveTrailingPatternComma,
			"Remove the trailing pattern comma",

			FromCarriedChange(
				static (document, cancellationToken) =>
					CommaEdits.CreateRemoveEdits(document.Root, StanzaRules.RemoveTrailingPatternComma, cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.AddTrailingComma,
			"Add the trailing comma",

			FromCarriedChange(
				static (document, cancellationToken) => CommaEdits.CreateAddEdits(document.Root, StanzaRules.AddTrailingComma, cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.RemoveTrailingComma,
			"Remove the trailing comma",

			FromCarriedChange(
				static (document, cancellationToken) =>
					CommaEdits.CreateRemoveEdits(document.Root, StanzaRules.RemoveTrailingComma, cancellationToken)
			)
		),
	]);

	protected override FixTable Fixes => s_fixes;
}
