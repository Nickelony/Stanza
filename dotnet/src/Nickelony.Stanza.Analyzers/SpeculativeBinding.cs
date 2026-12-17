using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Compares the calls, delegates and query methods in a trial edit with the ones the compiler chose.</summary>
internal static class SpeculativeBinding
{
	public static bool KeepsBinding(SemanticModel semanticModel, SyntaxNode original, SyntaxNode edited, CancellationToken cancellationToken)
	{
		SemanticModel before = semanticModel.ParentModel!;

		if (original is QueryExpressionSyntax query)
		{
			return ReadQueryMethods(before, query, cancellationToken)
				.SequenceEqual(ReadQueryMethods(semanticModel, (QueryExpressionSyntax)edited, cancellationToken), SymbolEqualityComparer.Default);
		}

		return SymbolEqualityComparer.Default.Equals(ReadBinding(before, original), ReadBinding(semanticModel, edited));

		ISymbol? ReadBinding(SemanticModel semanticModel, SyntaxNode node)
		{
			return node is AnonymousFunctionExpressionSyntax
				? semanticModel.GetTypeInfo(node, cancellationToken).ConvertedType
				: semanticModel.GetSymbolInfo(node, cancellationToken).Symbol;
		}
	}

	/// <summary>A final <c>select</c> can share the method of a <c>from</c> or <c>join</c>.</summary>
	public static IEnumerable<ISymbol?> ReadQueryMethods(
		SemanticModel semanticModel,
		QueryExpressionSyntax query,
		CancellationToken cancellationToken
	)
	{
		yield return semanticModel.GetQueryClauseInfo(query.FromClause, cancellationToken).CastInfo.Symbol;

		for (QueryBodySyntax? body = query.Body; body is not null; body = body.Continuation?.Body)
		{
			foreach (QueryClauseSyntax clause in body.Clauses)
			{
				QueryClauseInfo info = semanticModel.GetQueryClauseInfo(clause, cancellationToken);

				yield return info.CastInfo.Symbol;
				yield return info.OperationInfo.Symbol;

				if (clause is not OrderByClauseSyntax orderBy)
					continue;

				foreach (OrderingSyntax ordering in orderBy.Orderings)
					yield return semanticModel.GetSymbolInfo(ordering, cancellationToken).Symbol;
			}

			yield return semanticModel.GetSymbolInfo(body.SelectOrGroup, cancellationToken).Symbol;
		}
	}

	public static SemanticModel? BuildModel(SemanticModel semanticModel, int position, SyntaxNode edited)
	{
		SemanticModel? speculativeModel = null;

		bool found = edited switch
		{
			StatementSyntax statement => semanticModel.TryGetSpeculativeSemanticModel(position, statement, out speculativeModel),
			ArrowExpressionClauseSyntax arrow => semanticModel.TryGetSpeculativeSemanticModel(position, arrow, out speculativeModel),
			EqualsValueClauseSyntax value => semanticModel.TryGetSpeculativeSemanticModel(position, value, out speculativeModel),
			ConstructorInitializerSyntax initializer => semanticModel.TryGetSpeculativeSemanticModel(position, initializer, out speculativeModel),
			PrimaryConstructorBaseTypeSyntax primary => semanticModel.TryGetSpeculativeSemanticModel(position, primary, out speculativeModel),
			_ => false,
		};

		return found ? speculativeModel : null;
	}
}
