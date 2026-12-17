using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using Nickelony.Stanza.Analyzers.Expressions;

namespace Nickelony.Stanza.Analyzers.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ExpressionCodeFixProvider))]
[Shared]
internal sealed class ExpressionCodeFixProvider : StanzaCodeFixProvider
{
	/// <summary>Each fix rewrites the syntax at the diagnostic, since the analyzer bound the operand already.</summary>
	private static readonly FixTable s_fixes = new([
		FixRow.For(
			DiagnosticDescriptors.UsePatternForNullCheck,
			"Use the pattern",
			FromSync(static (document, diagnostic) => NullCheckEdits.CreatePattern(document.Root, diagnostic.Location.SourceSpan))
		),

		FixRow.For(
			DiagnosticDescriptors.UseEqualityOperatorForNullCheck,
			"Use the equality operator",
			FromSync(static (document, diagnostic) => NullCheckEdits.CreateEqualityCheck(document.Root, diagnostic.Location.SourceSpan))
		),
	]);

	protected override FixTable Fixes => s_fixes;
	protected override bool ChecksSingleFix => true;

	protected override async Task<ImmutableArray<TextChange>> CheckCombinedFixAsync(
		FixDocument document,
		ImmutableArray<TextChange> changes,
		CancellationToken cancellationToken
	)
	{
		Compilation? compilation = await document.Document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
		SemanticModel? model = compilation?.GetSemanticModel(document.Root.SyntaxTree);

		return model is null ? [] : NullCheckBinding.CollectSafeEdits(semanticModel: model, root: document.Root, changes, cancellationToken);
	}
}
