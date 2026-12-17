using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Checks whether a branch can change the type supplied by a declaration or an import.</summary>
internal static class ConditionalTypes
{
	/// <summary>All operands in a compilation share one scan for a reason to follow conditional declarations.</summary>
	private static readonly WeakCache<Compilation, bool> s_directives = new();

	private static bool HasDirectives(Compilation compilation, CancellationToken cancellationToken) =>
		compilation.SyntaxTrees.Any(tree => tree.GetRoot(cancellationToken).ContainsDirectives);

	/// <summary>The conditional accesses this thread visited, a test seam for repeated receiver checks.</summary>
	[System.ThreadStatic]
	public static int AccessesRead;

	/// <summary>A directive can select the type of the value even when the check itself is shared.</summary>
	public static bool HasConditionalSource(
		SemanticModel semanticModel,
		ExpressionSyntax operand,
		CancellationToken cancellationToken,
		int remainingLocals = 2,
		int depth = 0
	)
	{
		if (!s_directives.GetOrCompute(semanticModel.Compilation, cancellationToken, HasDirectives))
			return false;

		// Decline a deeply nested expression before a generated chain can exhaust the analyzer's stack.
		if (depth >= 64)
			return true;

		operand = Unwrap(operand);

		if (operand is ConditionalAccessExpressionSyntax access)
		{
			// The member or element binding leads back to this receiver. A second walk doubles the work at every parenthesis.
			AccessesRead++;
			return Varies(access.WhenNotNull);
		}

		if (HasConditionalValue(semanticModel, operand, remainingLocals, cancellationToken))
			return true;

		BaseArgumentListSyntax? inputs = operand switch
		{
			InvocationExpressionSyntax invocation => invocation.ArgumentList,
			ElementAccessExpressionSyntax indexer => indexer.ArgumentList,
			ElementBindingExpressionSyntax binding => binding.ArgumentList,
			_ => null,
		};

		if (inputs is not null)
			return ConditionalCalls.HasConditionalInputs(semanticModel, list: inputs, cancellationToken, remainingLocals, depth: depth + 1);

		if (operand is TupleExpressionSyntax tuple)
		{
			foreach (ArgumentSyntax argument in tuple.Arguments)
			{
				if (Varies(argument.Expression))
					return true;
			}
		}
		else if (operand is ImplicitArrayCreationExpressionSyntax array)
		{
			foreach (ExpressionSyntax value in array.Initializer.Expressions)
			{
				if (Varies(value))
					return true;
			}
		}

		return operand switch
		{
			AwaitExpressionSyntax wait => Varies(wait.Expression)
				|| (
					semanticModel.GetAwaitExpressionInfo(wait).GetAwaiterMethod is { IsExtensionMethod: true } method
					&& ConditionalImports.CanChange(semanticModel, site: wait, cancellationToken, member: method)
				),

			CheckedExpressionSyntax check => Varies(check.Expression),
			MemberAccessExpressionSyntax member => Varies(member.Expression),
			MemberBindingExpressionSyntax binding => ConditionalCalls.FindReceiver(binding) is { } receiver && Varies(receiver),

			QueryExpressionSyntax query => Varies(query.FromClause.Expression)
				|| (query.ContainsDirectives && HasConditionalHeader(query.FromClause, query.Body.SpanStart, cancellationToken)),

			BinaryExpressionSyntax binary when !binary.IsKind(SyntaxKind.AsExpression) && !binary.IsKind(SyntaxKind.IsExpression) => Varies(
				binary.Left
			) || Varies(binary.Right),

			PrefixUnaryExpressionSyntax prefix => Varies(prefix.Operand),
			PostfixUnaryExpressionSyntax postfix => Varies(postfix.Operand),
			ConditionalExpressionSyntax choice => Varies(choice.WhenTrue) || Varies(choice.WhenFalse),
			_ => false,
		};

		bool Varies(ExpressionSyntax expression) =>
			HasConditionalSource(semanticModel, operand: expression, cancellationToken, remainingLocals, depth: depth + 1);
	}

	private static ExpressionSyntax Unwrap(ExpressionSyntax operand)
	{
		while (operand is ParenthesizedExpressionSyntax || operand.IsKind(SyntaxKind.SuppressNullableWarningExpression))
		{
			operand = operand is ParenthesizedExpressionSyntax parenthesized
				? parenthesized.Expression
				: ((PostfixUnaryExpressionSyntax)operand).Operand;
		}

		return operand;
	}

	private static TypeSyntax? ReadExplicitType(ExpressionSyntax operand)
	{
		return operand switch
		{
			ArrayCreationExpressionSyntax array => array.Type,
			CastExpressionSyntax cast => cast.Type,
			DefaultExpressionSyntax literal => literal.Type,
			DeclarationExpressionSyntax declaration => declaration.Type,
			BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AsExpression) => binary.Right as TypeSyntax,
			_ => ConditionalCalls.FindExplicitType(operand),
		};
	}

	private static bool HasConditionalValue(
		SemanticModel semanticModel,
		ExpressionSyntax operand,
		int remainingLocals,
		CancellationToken cancellationToken
	)
	{
		TypeSyntax? type = operand as SimpleNameSyntax ?? ReadExplicitType(operand);

		if (type is not null && ConditionalImports.CanChange(semanticModel, type, cancellationToken))
			return true;

		if (semanticModel.GetSymbolInfo(operand, cancellationToken).Symbol is not { } symbol)
			return false;

		if (
			operand is SimpleNameSyntax
			&& symbol.IsStatic
			&& symbol is IFieldSymbol or IPropertySymbol
			&& ConditionalImports.CanChange(semanticModel, site: operand, cancellationToken, member: symbol)
		)
		{
			return true;
		}

		if (symbol is IMethodSymbol { MethodKind: MethodKind.DelegateInvoke } invoke && operand is InvocationExpressionSyntax invocation)
		{
			// A named delegate supplies its own return type. A Func gets it from the variable's type arguments.
			return HasConditionalDeclaration(semanticModel, invoke.ContainingType, cancellationToken)
				|| (
					semanticModel.GetSymbolInfo(invocation.Expression, cancellationToken).Symbol is { } target
					&& HasConditionalDeclaration(semanticModel, target, cancellationToken)
				);
		}

		return HasConditionalDeclaration(semanticModel, symbol, cancellationToken)
			|| (
				remainingLocals > 0
				&& operand is not DeclarationExpressionSyntax
				&& symbol is ILocalSymbol local
				&& HasConditionalInference(semanticModel, local, remainingLocals: remainingLocals - 1, cancellationToken)
			);
	}

	private static bool HasConditionalInference(
		SemanticModel semanticModel,
		ILocalSymbol local,
		int remainingLocals,
		CancellationToken cancellationToken
	)
	{
		foreach (SyntaxReference reference in local.DeclaringSyntaxReferences)
		{
			if (reference.SyntaxTree != semanticModel.SyntaxTree)
				continue;

			SyntaxNode declaration = reference.GetSyntax(cancellationToken);

			ExpressionSyntax? source = declaration switch
			{
				VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true }, Initializer: { } initializer } =>
					initializer.Value,

				ForEachStatementSyntax { Type.IsVar: true } loop => loop.Expression,
				SingleVariableDesignationSyntax variable => FindDeconstructionSource(variable),
				_ => null,
			};

			if (
				declaration is SingleVariableDesignationSyntax
				{
					Parent: DeclarationExpressionSyntax { Type.IsVar: true, Parent: ArgumentSyntax { Parent: BaseArgumentListSyntax list } argument },
				}
			)
			{
				if (
					semanticModel.GetOperation(argument, cancellationToken) is IArgumentOperation { Parameter: { } parameter }
					&& HasConditionalDeclaration(semanticModel, parameter, cancellationToken)
				)
				{
					return true;
				}

				if (ConditionalCalls.HasConditionalInputs(semanticModel, list, cancellationToken, remainingLocals))
					return true;
			}

			if (source is null)
				continue;

			if (HasConditionalSource(semanticModel, operand: source, cancellationToken, remainingLocals))
				return true;

			if (declaration is SingleVariableDesignationSyntax && HasConditionalDeconstruction(semanticModel, source, cancellationToken))
				return true;
		}

		return false;
	}

	/// <summary>Both <c>var (x, y)</c> and <c>(var x, var y)</c> infer their types from the right side.</summary>
	private static ExpressionSyntax? FindDeconstructionSource(SingleVariableDesignationSyntax variable)
	{
		SyntaxNode? parent = variable.Parent;

		while (parent is ParenthesizedVariableDesignationSyntax)
			parent = parent.Parent;

		if (parent is not DeclarationExpressionSyntax { Type.IsVar: true } declaration)
			return null;

		SyntaxNode left = declaration;

		while (left.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax tuple })
			left = tuple;

		return left.Parent switch
		{
			AssignmentExpressionSyntax assignment when assignment.Left == left => assignment.Right,
			ForEachVariableStatementSyntax loop when loop.Variable == left => loop.Expression,
			_ => null,
		};
	}

	private static bool HasConditionalDeconstruction(SemanticModel semanticModel, ExpressionSyntax source, CancellationToken cancellationToken)
	{
		if (source.Parent is AssignmentExpressionSyntax assignment)
		{
			return HasConditionalHeader(assignment, assignment.Span.End, cancellationToken)
				|| HasConditionalOutput(semanticModel, source, info: semanticModel.GetDeconstructionInfo(assignment), cancellationToken);
		}

		return source.Parent is ForEachVariableStatementSyntax loop
			&& (
				HasConditionalHeader(loop, loop.CloseParenToken.Span.End, cancellationToken)
				|| HasConditionalOutput(semanticModel, source, info: semanticModel.GetDeconstructionInfo(loop), cancellationToken)
			);
	}

	/// <summary>
	/// A custom deconstruction supplies its types through output parameters, including the ones a record generates.
	/// </summary>
	private static bool HasConditionalOutput(
		SemanticModel semanticModel,
		ExpressionSyntax source,
		DeconstructionInfo info,
		CancellationToken cancellationToken,
		int depth = 0
	)
	{
		if (depth >= 64)
			return true;

		if (info.Method is { } method)
		{
			if (method.IsExtensionMethod && ConditionalImports.CanChange(semanticModel, site: source, cancellationToken, member: method))
				return true;

			if (HasConditionalParameter(semanticModel, method, cancellationToken))
				return true;
		}

		if (!info.Nested.IsDefaultOrEmpty)
		{
			foreach (DeconstructionInfo part in info.Nested)
			{
				if (HasConditionalOutput(semanticModel, source, info: part, cancellationToken, depth: depth + 1))
					return true;
			}
		}

		return false;
	}

	private static bool HasConditionalParameter(SemanticModel semanticModel, IMethodSymbol method, CancellationToken cancellationToken)
	{
		foreach (IParameterSymbol parameter in method.Parameters)
		{
			if (HasConditionalDeclaration(semanticModel, parameter, cancellationToken))
				return true;

			// A synthesized output has no syntax of its own. Its record property refers to the positional parameter.
			if (!method.IsImplicitlyDeclared || !method.ContainingType.IsRecord)
				continue;

			foreach (ISymbol member in method.ContainingType.GetMembers(parameter.Name))
			{
				if (member is IPropertySymbol && HasConditionalDeclaration(semanticModel, member, cancellationToken))
					return true;
			}
		}

		return false;
	}

	private static bool HasConditionalDeclaration(SemanticModel semanticModel, ISymbol symbol, CancellationToken cancellationToken)
	{
		foreach (SyntaxReference reference in symbol.OriginalDefinition.DeclaringSyntaxReferences)
		{
			if (
				reference.SyntaxTree != semanticModel.SyntaxTree
				&& !reference.SyntaxTree.GetRoot(cancellationToken).ContainsDirectives
				&& ConditionalImports.GetGlobal(semanticModel.Compilation, cancellationToken).IsEmpty
			)
			{
				continue;
			}

			SyntaxNode declaration = reference.GetSyntax(cancellationToken);

			if (declaration is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax variables })
				declaration = variables.Parent is BaseFieldDeclarationSyntax or LocalDeclarationStatementSyntax ? variables.Parent : variables;
			else if (declaration is SingleVariableDesignationSyntax { Parent: DeclarationExpressionSyntax or DeclarationPatternSyntax })
				declaration = declaration.Parent;

			TypeSyntax? declaredType = ReadType(declaration);

			if (declaredType is null && declaration is not (ParameterSyntax or SingleVariableDesignationSyntax))
				continue;

			int end = declaration switch
			{
				ForEachStatementSyntax loop => loop.CloseParenToken.Span.End,

				BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or BasePropertyDeclarationSyntax or DelegateDeclarationSyntax =>
					declaredType!.Span.End,

				_ => declaration.Span.End,
			};

			if (HasConditionalHeader(declaration, end, cancellationToken))
				return true;

			if (declaredType is not null && ConditionalImports.CanChange(semanticModel, declaredType, cancellationToken))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Checks the written target of a constructor that supplies an <c>out var</c> without binding enclosing
	/// calls again.
	/// </summary>
	public static bool HasUncertainConstructorTarget(
		SemanticModel semanticModel,
		ImplicitObjectCreationExpressionSyntax creation,
		CancellationToken cancellationToken
	)
	{
		SyntaxNode? parent = creation.Parent;

		while (parent is ParenthesizedExpressionSyntax)
			parent = parent.Parent;

		SyntaxNode? declaration = parent switch
		{
			EqualsValueClauseSyntax initializer => initializer.Parent,
			CastExpressionSyntax cast => cast,

			AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } assignment
				when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
					&& !HasConditionalHeader(name, name.Span.End, cancellationToken)
					&& semanticModel.GetSymbolInfo(name, cancellationToken).Symbol is { DeclaringSyntaxReferences.Length: 1 } target => target
				.DeclaringSyntaxReferences[0]
				.GetSyntax(cancellationToken),

			_ => null,
		};

		if (declaration is VariableDeclaratorSyntax variable)
			declaration = variable.Parent;

		return declaration is null
			|| ReadType(declaration) is not { IsVar: false } type
			|| HasConditionalHeader(type, type.Span.End, cancellationToken)
			|| ConditionalImports.CanChange(semanticModel, type, cancellationToken);
	}

	public static bool HasConditionalTarget(
		SemanticModel semanticModel,
		SyntaxNode expression,
		CancellationToken cancellationToken,
		out SyntaxNode? owner
	)
	{
		owner = null;

		foreach (SyntaxNode node in expression.Ancestors())
		{
			if (node is AssignmentExpressionSyntax assignment)
			{
				return HasConditionalHeader(assignment.Left, assignment.Left.Span.End, cancellationToken)
					|| HasConditionalSource(semanticModel, assignment.Left, cancellationToken);
			}

			if (node is ArgumentSyntax argument)
			{
				owner ??= argument.Parent?.Parent;

				if (argument.Parent is BaseArgumentListSyntax list && ConditionalCalls.HasConditionalInputs(semanticModel, list, cancellationToken))
					return true;

				if (
					semanticModel.GetOperation(argument, cancellationToken) is IArgumentOperation { Parameter: { } parameter }
					&& HasConditionalDeclaration(semanticModel, parameter, cancellationToken)
				)
				{
					return true;
				}

				// A target-typed constructor takes its parameter types from the type supplied by its surroundings.
				if (expression is AnonymousFunctionExpressionSyntax && argument.Parent?.Parent is ImplicitObjectCreationExpressionSyntax)
					continue;

				return false;
			}

			if (node is not ForEachStatementSyntax && ReadType(node) is { } type)
			{
				return HasConditionalHeader(type, type.Span.End, cancellationToken)
					|| ConditionalImports.CanChange(semanticModel, type, cancellationToken);
			}

			if (node is AnonymousFunctionExpressionSyntax)
				break;
		}

		return false;
	}

	private static TypeSyntax? ReadType(SyntaxNode declaration)
	{
		return declaration switch
		{
			ParameterSyntax parameter => parameter.Type,
			ForEachStatementSyntax loop => loop.Type,
			DeclarationExpressionSyntax expression => expression.Type,
			DeclarationPatternSyntax pattern => pattern.Type,
			DelegateDeclarationSyntax declarationSyntax => declarationSyntax.ReturnType,
			VariableDeclarationSyntax variable => variable.Type,
			BaseFieldDeclarationSyntax field => field.Declaration.Type,
			LocalDeclarationStatementSyntax statement => statement.Declaration.Type,
			MethodDeclarationSyntax method => method.ReturnType,
			LocalFunctionStatementSyntax local => local.ReturnType,
			BasePropertyDeclarationSyntax property => property.Type,
			CastExpressionSyntax cast => cast.Type,
			_ => null,
		};
	}

	/// <summary>A branch can start before a sibling, leaving no directive on the declaration itself.</summary>
	public static bool HasConditionalHeader(SyntaxNode declaration, int end, CancellationToken cancellationToken)
	{
		if (!declaration.SyntaxTree.GetRoot(cancellationToken).ContainsDirectives)
			return false;

		var span = TextSpan.FromBounds(declaration.SpanStart, end);
		return ConditionalBlockTree.GetBlocks(declaration.SyntaxTree, cancellationToken).IsAround(span, span);
	}
}
