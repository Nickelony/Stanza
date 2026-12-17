using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using Nickelony.Stanza.Analyzers.Arguments;

namespace Nickelony.Stanza.Analyzers.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ArgumentCodeFixProvider))]
[Shared]
internal sealed class ArgumentCodeFixProvider : StanzaCodeFixProvider
{
	private static readonly FixTable s_fixes = new([
		FixRow.For(
			DiagnosticDescriptors.NameArgumentsOfCall,
			"Add the argument names",

			FromSync(
				static (document, diagnostic, cancellationToken) =>
					ArgumentEdits.CreateNameInsertions(root: document.Root, diagnostic, cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.NameLiteralArgumentsOfCall,
			"Add the literal argument names",

			FromSync(
				static (document, diagnostic, cancellationToken) =>
					ArgumentEdits.CreateNameInsertions(root: document.Root, diagnostic, cancellationToken)
			)
		),

		FixRow.For(
			DiagnosticDescriptors.RemoveRedundantArgumentName,
			"Remove the redundant argument names",

			FromSync(
				static (document, diagnostic, cancellationToken) =>
					ArgumentEdits.CreateNameRemovals(root: document.Root, sourceText: document.Text, diagnostic, cancellationToken)
			)
		),
	]);

	protected override FixTable Fixes => s_fixes;

	protected override async Task<ImmutableArray<TextChange>> CheckCombinedFixAsync(
		FixDocument document,
		ImmutableArray<TextChange> changes,
		CancellationToken cancellationToken
	)
	{
		List<ArgumentBatch> groups = ArgumentBatch.FindSharedCalls(document.Root, changes, cancellationToken);

		if (groups.Count == 0)
			return changes;

		SemanticModel? semanticModel = await document.Document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
		return ArgumentBatch.CollectSafeEdits(groups, changes, semanticModel, cancellationToken);
	}
}
