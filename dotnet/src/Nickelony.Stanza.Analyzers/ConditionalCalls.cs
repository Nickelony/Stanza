using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers;

/// <summary>
/// A receiver, a type argument or a sibling argument can select the overload that supplies a lambda's target.
/// </summary>
internal static class ConditionalCalls
{
	/// <summary>
	/// A call shares its argument scan only with checks that follow the same number of inferred locals.
	/// </summary>
	private static readonly WeakCache<SemanticModel, WeakCache<BaseArgumentListSyntax, bool>>[] s_inputs = [new(), new(), new()];

	/// <summary>The arguments read on this thread, a test seam for the cost of repeated checks.</summary>
	[System.ThreadStatic]
	public static int ArgumentsRead;

	public static bool HasConditionalInputs(
		SemanticModel semanticModel,
		BaseArgumentListSyntax list,
		CancellationToken cancellationToken,
		int remainingLocals = 2,
		int depth = 0
	)
	{
		return s_inputs[remainingLocals]
			.GetOrCompute(semanticModel, static _ => new())
			.GetOrCompute(
				list,
				(semanticModel, cancellationToken, remainingLocals, depth),

				static (arguments, state) =>
					InputsMayVary(
						semanticModel: state.semanticModel,
						list: arguments,
						remainingLocals: state.remainingLocals,
						depth: state.depth,
						cancellationToken: state.cancellationToken
					)
			);
	}

	private static bool InputsMayVary(
		SemanticModel semanticModel,
		BaseArgumentListSyntax list,
		int remainingLocals,
		int depth,
		CancellationToken cancellationToken
	)
	{
		if (list.Parent is not { } call)
			return false;

		if (HasConditionalDirectiveInCall(list, cancellationToken))
			return true;

		if (
			remainingLocals < 2
			&& call is ImplicitObjectCreationExpressionSyntax creation
			&& ConditionalTypes.HasUncertainConstructorTarget(semanticModel, creation, cancellationToken)
		)
		{
			return true;
		}

		ExpressionSyntax? receiver = FindReceiver(call);

		if (
			call is InvocationExpressionSyntax invocation
			&& semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol target
		)
		{
			// A delegate expression supplies the target and already includes any receiver.
			if (target.MethodKind == MethodKind.DelegateInvoke)
			{
				receiver = invocation.Expression;
			}
			else if (
				(target.ReducedFrom is not null || (target.IsStatic && invocation.Expression is SimpleNameSyntax))
				&& ConditionalImports.CanChange(semanticModel, site: invocation, cancellationToken, member: target)
			)
			{
				return true;
			}
		}

		if (
			receiver is not null
			&& ConditionalTypes.HasConditionalSource(semanticModel, operand: receiver, cancellationToken, remainingLocals, depth)
		)
		{
			return true;
		}

		if (FindExplicitType(call) is { } type && ConditionalImports.CanChange(semanticModel, type, cancellationToken))
			return true;

		foreach (ArgumentSyntax argument in list.Arguments)
		{
			ArgumentsRead++;

			if (ConditionalTypes.HasConditionalSource(semanticModel, operand: argument.Expression, cancellationToken, remainingLocals, depth))
				return true;
		}

		return false;
	}

	public static TypeSyntax? FindExplicitType(SyntaxNode call)
	{
		return call switch
		{
			ObjectCreationExpressionSyntax creation => creation.Type,
			PrimaryConstructorBaseTypeSyntax primary => primary.Type,
			InvocationExpressionSyntax { Expression: GenericNameSyntax name } => name,
			InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: GenericNameSyntax name } } => name,
			InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax { Name: GenericNameSyntax name } } => name,
			_ => null,
		};
	}

	public static ExpressionSyntax? FindReceiver(SyntaxNode node)
	{
		return node switch
		{
			MemberAccessExpressionSyntax access => access.Expression,
			InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } => access.Expression,

			InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax }
			or MemberBindingExpressionSyntax
			or ElementBindingExpressionSyntax => FindConditionalReceiver(node),

			ElementAccessExpressionSyntax element => element.Expression,
			_ => null,
		};
	}

	/// <summary>In <c>v?.Me()?.Read()</c> the receiver of <c>Me()</c> is <c>v</c>, one access farther out.</summary>
	private static ExpressionSyntax? FindConditionalReceiver(SyntaxNode node)
	{
		for (SyntaxNode? parent = node.Parent; parent is ExpressionSyntax; node = parent, parent = parent.Parent)
		{
			if (parent is ConditionalAccessExpressionSyntax access && node == access.WhenNotNull)
				return access.Expression;
		}

		return null;
	}

	/// <summary>The directives this thread read, counted as a test seam for the cost of a lambda.</summary>
	[System.ThreadStatic]
	public static int DirectivesRead;

	/// <summary>A branch in the receiver or an argument can select an overload invisible in the active view.</summary>
	public static bool HasConditionalDirectiveInCall(SyntaxNode part, CancellationToken cancellationToken)
	{
		if (part is BaseArgumentListSyntax)
		{
			if (part.Parent is not { } call || (!call.ContainsDirectives && call.Parent is not ExpressionSyntax))
				return false;
		}
		else if (!part.ContainsDirectives)
		{
			return false;
		}

		return part.SyntaxTree.GetRoot(cancellationToken).ContainsDirectives
			&& s_conditionals.GetOrCompute(part, cancellationToken, ContainsConditionalDirective);
	}

	/// <summary>Calls in a lambda share one scan of the enclosing call's directives.</summary>
	private static readonly WeakCache<SyntaxNode, bool> s_conditionals = new();

	private static bool ContainsConditionalDirective(SyntaxNode part, CancellationToken cancellationToken)
	{
		SyntaxNode call = part is BaseArgumentListSyntax ? part.Parent! : part;
		SyntaxNode scope = call;

		// In a conditional access the receiver stands outside the invocation, even across a chain of accesses.
		for (SyntaxNode? node = call.Parent; node is ExpressionSyntax; node = node.Parent)
		{
			if (node is ConditionalAccessExpressionSyntax)
				scope = node;
		}

		if (!scope.ContainsDirectives)
			return false;

		// A disabled receiver such as "other." ends before the first visible token.
		if (HasDisabledPrefix(scope, cancellationToken))
			return true;

		// An object initializer follows the constructor and plays no part in choosing it.
		var span = TextSpan.FromBounds(scope.SpanStart, part.Span.End);

		foreach (SyntaxTrivia trivia in scope.DescendantTrivia(span, static node => node.ContainsDirectives))
		{
			if (!trivia.IsDirective)
				continue;

			cancellationToken.ThrowIfCancellationRequested();
			DirectivesRead++;

			if (StanzaSyntax.IsConditionalDirective(trivia))
				return true;
		}

		return false;
	}

	private static bool HasDisabledPrefix(SyntaxNode scope, CancellationToken cancellationToken)
	{
		int closed = 0;

		// Walk back from the call so an active #endif includes its disabled branches,
		// but an opening #else leaves the other branch out. Inactive nested directives do not change the depth.
		foreach (SyntaxTrivia trivia in scope.GetLeadingTrivia().Reverse())
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (trivia.IsDirective)
			{
				DirectivesRead++;

				SyntaxNode? directive = trivia.GetStructure();

				if (directive is EndIfDirectiveTriviaSyntax { IsActive: true })
					closed++;
				else if (closed > 0 && directive is IfDirectiveTriviaSyntax { IsActive: true })
					closed--;

				continue;
			}

			if (closed == 0 || !trivia.IsKind(SyntaxKind.DisabledTextTrivia))
				continue;

			// Two pieces can form a statement together even when no view contains both.
			// Each must stand alone as a block of statements, with room for a trailing line comment.
			if (SyntaxFactory.ParseStatement($"{{\n{trivia}\n}}", options: scope.SyntaxTree.Options).ContainsDiagnostics)
				return true;
		}

		return false;
	}
}
