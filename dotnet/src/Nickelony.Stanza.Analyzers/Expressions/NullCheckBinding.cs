using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Expressions;

/// <summary>Checks whether a rewrite changes a lambda's inputs or a query method.</summary>
internal static class NullCheckBinding
{
	/// <summary>All calls of a chain share a trial in each direction.</summary>
	private static readonly WeakCache<SemanticModel, WeakCache<SyntaxNode, bool>>[] s_safe = [new(), new()];

	/// <summary>The number of trials on this thread, a test seam for repeated checks on a chain.</summary>
	[System.ThreadStatic]
	public static int Trials;

	public static bool CanChangeTarget(SemanticModel semanticModel, SyntaxNode check, CancellationToken cancellationToken)
	{
		if (FindTarget(check) is not { } target)
			return false;

		SyntaxNode? scope = FindScope(target);

		bool toPattern = check is BinaryExpressionSyntax;

		return scope is null
			|| !s_safe[toPattern ? 0 : 1]
				.GetOrCompute(semanticModel, static _ => new())
				.GetOrCompute(
					scope,
					(semanticModel, toPattern, cancellationToken),
					static (node, state) => KeepsTargets(state.semanticModel, node, state.toPattern, state.cancellationToken)
				);
	}

	/// <summary>Pragmas and overlapping edits can leave Fix All with only a subset of the checks.</summary>
	public static ImmutableArray<TextChange> CollectSafeEdits(
		SemanticModel semanticModel,
		SyntaxNode root,
		ImmutableArray<TextChange> changes,
		CancellationToken cancellationToken
	)
	{
		var selected = new HashSet<SyntaxNode>();

		foreach (TextChange change in changes.Where(static item => !item.Span.IsEmpty))
		{
			SyntaxNode node = root.FindToken(change.Span.Start).Parent!;
			selected.Add(node is LiteralExpressionSyntax ? node.Parent! : node);
		}

		bool safe = selected
			.Select(FindTarget)
			.Select(FindScope)
			.Distinct()
			.All(scope => scope is null || KeepsTargets(semanticModel, scope, toPattern: false, cancellationToken, selected));

		if (safe || selected.Count == 1)
			return safe ? changes : [];

		// Try one action per scope so a long predicate costs only one more trial.
		SyntaxNode? first = selected
			.OrderBy(static node => node.SpanStart)
			.GroupBy(static node => FindScope(FindTarget(node)))
			.FirstOrDefault(g =>
				g.Key is null || KeepsTargets(semanticModel, scope: g.Key, toPattern: false, cancellationToken, selected: [g.First()])
			)
			?.First();

		if (first is null)
			return [];

		return first is BinaryExpressionSyntax comparison
			? NullCheckEdits.CreatePattern(comparison)
			: NullCheckEdits.CreateEqualityCheck((IsPatternExpressionSyntax)first);
	}

	private static SyntaxNode? FindScope(SyntaxNode? target)
	{
		return target
			?.AncestorsAndSelf()
			.FirstOrDefault(static node =>
				node is StatementSyntax or ArrowExpressionClauseSyntax or ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax
				|| (node is EqualsValueClauseSyntax && node.FirstAncestorOrSelf<StatementSyntax>() is null)
			);
	}

	/// <summary>Arguments of one call can affect each other, but a call in its receiver binds independently.</summary>
	private static SyntaxNode? FindTarget(SyntaxNode check)
	{
		SyntaxNode? target = null;

		foreach (SyntaxNode node in check.Ancestors())
		{
			bool inferred =
				node is QueryExpressionSyntax or SimpleLambdaExpressionSyntax
				|| (
					node is ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: { Count: > 0 } parameters } && parameters[0].Type is null
				);

			bool owner =
				node is AnonymousFunctionExpressionSyntax
				|| node.IsKind(SyntaxKind.ComplexElementInitializerExpression)
				|| (node is BaseArgumentListSyntax && target?.Parent is not InvocationExpressionSyntax);

			if (inferred || (target is not null && owner))
				target = node;
		}

		return target;
	}

	private static bool KeepsTargets(
		SemanticModel semanticModel,
		SyntaxNode scope,
		bool toPattern,
		CancellationToken cancellationToken,
		HashSet<SyntaxNode>? selected = null
	)
	{
		var watched = new List<SyntaxNode>();
		var counts = new Dictionary<SyntaxNode, int>();
		var positions = new Dictionary<SyntaxNode, int>();
		var beside = new HashSet<SyntaxNode>();

		bool IsBody(SyntaxNode node) => node.Parent == scope && node is StatementSyntax or ElseClauseSyntax && scope is not BlockSyntax;

		foreach (SyntaxNode node in scope.DescendantNodesAndSelf(node => !IsBody(node)))
		{
			cancellationToken.ThrowIfCancellationRequested();

			// A loop or if body plays no part in binding the condition.
			if (IsBody(node))
			{
				beside.Add(node);
			}
			else if (
				node
				is AnonymousFunctionExpressionSyntax
					or InvocationExpressionSyntax
					or BaseObjectCreationExpressionSyntax
					or ElementAccessExpressionSyntax
					or ElementBindingExpressionSyntax
					or QueryExpressionSyntax
					or ConstructorInitializerSyntax
					or PrimaryConstructorBaseTypeSyntax
			)
			{
				watched.Add(node);
			}
			else if (selected is not null)
			{
				if (selected.Contains(node))
					positions.Add(node, 0);
			}
			else if (
				FindOperand(node, toPattern) is { } operand
				&& FindTarget(node) is { } target
				&& NullChecks.IsPlainNullCheck(semanticModel, operand, cancellationToken)
			)
			{
				counts.TryGetValue(target, out int count);
				positions.Add(node, count);
				counts[target] = count + 1;
			}
		}

		// The first trial includes every edit. Independent calls share a trial for each position.
		// Bound the number of trials. The fix checks the actual selection, even for a single edit.
		int largest = selected is null ? counts.Values.DefaultIfEmpty().Max() : 1;
		int trials = largest <= 4 ? (1 << largest) - 2 : 0;

		for (int trial = 0; trial <= trials; trial++)
		{
			bool Includes(int index) => trial == 0 || (trial & (1 << index)) != 0;

			SyntaxNode edited = scope.ReplaceNodes(
				[.. watched, .. beside, .. positions.Keys],

				(original, rewritten) =>
					original switch
					{
						ElseClauseSyntax => SyntaxFactory.ElseClause(SyntaxFactory.EmptyStatement()),
						BlockSyntax when beside.Contains(original) => SyntaxFactory.Block(),
						_ when beside.Contains(original) => SyntaxFactory.EmptyStatement(),
						_ when positions.TryGetValue(original, out int index) => Includes(index) ? BuildReplacement(rewritten) : rewritten,
						_ => rewritten.WithAdditionalAnnotations(new SyntaxAnnotation(nameof(NullCheckBinding))),
					}
			);

			cancellationToken.ThrowIfCancellationRequested();
			Trials++;

			if (SpeculativeBinding.BuildModel(semanticModel, scope.SpanStart, edited) is not { } model)
				return false;

			// The rewrite preserves the order of the calls and lambdas.
			using IEnumerator<SyntaxNode> after = edited.GetAnnotatedNodes(nameof(NullCheckBinding)).GetEnumerator();

			foreach (SyntaxNode original in watched)
			{
				if (!after.MoveNext() || !SpeculativeBinding.KeepsBinding(semanticModel: model, original, edited: after.Current, cancellationToken))
					return false;
			}
		}

		return true;
	}

	private static ExpressionSyntax? FindOperand(SyntaxNode node, bool toPattern)
	{
		return node switch
		{
			BinaryExpressionSyntax comparison when toPattern && comparison.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression =>
				NullCheckEdits.FindComparedOperand(comparison),

			IsPatternExpressionSyntax check when !toPattern && NullCheckEdits.FindNullTest(check.Pattern) is not null => check.Expression,
			_ => null,
		};
	}

	private static ExpressionSyntax BuildReplacement(SyntaxNode node)
	{
		ExpressionSyntax nothing = SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression);

		if (node is IsPatternExpressionSyntax check)
		{
			bool equal = (check.Pattern is UnaryPatternSyntax) == (NullCheckEdits.FindNullTest(check.Pattern) is RecursivePatternSyntax);
			return SyntaxFactory.BinaryExpression(equal ? SyntaxKind.EqualsExpression : SyntaxKind.NotEqualsExpression, check.Expression, nothing);
		}

		var comparison = (BinaryExpressionSyntax)node;
		PatternSyntax pattern = SyntaxFactory.ConstantPattern(nothing);

		if (comparison.IsKind(SyntaxKind.NotEqualsExpression))
			pattern = SyntaxFactory.UnaryPattern(pattern);

		return SyntaxFactory.IsPatternExpression(NullCheckEdits.FindComparedOperand(comparison)!, pattern);
	}
}
