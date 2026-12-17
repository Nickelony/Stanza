using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nickelony.Stanza.Analyzers.Arguments;

/// <summary>Checks for conditional declarations that can change overload resolution or argument names.</summary>
internal static class ArgumentDeclarations
{
	public static bool MayVary(SemanticModel semanticModel, SyntaxNode call, ISymbol member, CancellationToken cancellationToken)
	{
		if (MayVaryAtSite(semanticModel, call, member, cancellationToken))
			return true;

		// The declaration that supplies a delegate or constructor type can stand outside the call.
		foreach (SyntaxNode node in call.AncestorsAndSelf())
		{
			if (node is not (AnonymousFunctionExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
				continue;

			if (ConditionalTypes.HasConditionalTarget(semanticModel, expression: node, cancellationToken, out SyntaxNode? owner))
				return true;

			// Speculation checks a lambda's argument owners, but spells a target-typed creation with its active type.
			if (
				node is ImplicitObjectCreationExpressionSyntax
				&& owner is not null
				&& (
					!ArgumentBinding.CanCheckOwner(owner, cancellationToken)
					|| semanticModel.GetSymbolInfo(owner, cancellationToken).Symbol is not { } symbol
					|| MayVaryAtSite(semanticModel, call: owner, member: symbol, cancellationToken)
				)
			)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>Checks one owner without walking back up to the targets the caller already visits.</summary>
	private static bool MayVaryAtSite(SemanticModel semanticModel, SyntaxNode call, ISymbol member, CancellationToken cancellationToken)
	{
		if (IsUnderAConditional(member, cancellationToken))
			return true;

		if (ArgumentBinding.FindArgumentList(call) is { } list && ConditionalCalls.HasConditionalInputs(semanticModel, list, cancellationToken))
			return true;

		if (
			!call.SyntaxTree.GetRoot(cancellationToken).ContainsDirectives
			|| ConditionalBlockTree.GetBlocks(call.SyntaxTree, cancellationToken).IsEmpty
		)
		{
			return false;
		}

		// Even with fixed operands, another part of the declaring type can supply an operator.
		if (
			call is BinaryExpressionSyntax binary
			&& (
				ConditionalTypes.HasConditionalSource(semanticModel, binary.Left, cancellationToken)
				|| ConditionalTypes.HasConditionalSource(semanticModel, binary.Right, cancellationToken)
			)
		)
		{
			return true;
		}

		if (call is AssignmentExpressionSyntax assignment && ConditionalTypes.HasConditionalSource(semanticModel, assignment.Left, cancellationToken))
			return true;

		return HiddenDeclarations.HasCandidate(semanticModel, call, receiver: ConditionalCalls.FindReceiver(call), member, cancellationToken);
	}

	/// <summary>Whether another view may declare the member with other parameter names or order.</summary>
	/// <remarks>
	/// A disabled overload can win after a name goes, even when the selected declaration has no directives.
	/// </remarks>
	public static bool IsUnderAConditional(ISymbol member, CancellationToken cancellationToken)
	{
		ISymbol declared = member is IMethodSymbol { ReducedFrom: { } unreduced } ? unreduced : member;

		foreach (SyntaxReference reference in declared.OriginalDefinition.DeclaringSyntaxReferences)
		{
			var blocks = ConditionalBlockTree.GetBlocks(reference.SyntaxTree, cancellationToken);

			if (blocks.IsEmpty)
				continue;

			SyntaxNode declaration = reference.GetSyntax(cancellationToken);
			BaseParameterListSyntax? parameterList = declaration.ChildNodes().OfType<BaseParameterListSyntax>().FirstOrDefault();

			if (blocks.IsAround(declaration.Span, parameterList?.Span) || HiddenDeclarations.HasOverload(declaration, declared, cancellationToken))
				return true;
		}

		return false;
	}
}
