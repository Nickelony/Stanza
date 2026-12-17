using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nickelony.Stanza.Analyzers.Arguments;

/// <summary>Indexes complete declarations in disabled text by the type or block that would contain them.</summary>
internal static class HiddenDeclarations
{
	/// <summary>The disabled pieces this thread parses, a test seam for counting work.</summary>
	[ThreadStatic]
	public static int PiecesRead;

	public static bool HasOverload(SyntaxNode declaration, ISymbol member, CancellationToken cancellationToken)
	{
		if (declaration.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } type)
			return false;

		return GetNames(type.SyntaxTree, cancellationToken).TryGetValue(GetName(member), out Scopes? scopes)
			&& (scopes.Starts.Contains(type.SpanStart) || scopes.Parts.Contains((type.Identifier.ValueText, type.Arity)));
	}

	public static bool HasCandidate(
		SemanticModel semanticModel,
		SyntaxNode call,
		ExpressionSyntax? receiver,
		ISymbol member,
		CancellationToken cancellationToken
	)
	{
		if (!GetNames(call.SyntaxTree, cancellationToken).TryGetValue(GetName(member), out Scopes? scopes))
			return false;

		INamedTypeSymbol? type;

		if (call is InvocationExpressionSyntax { Expression: SimpleNameSyntax })
		{
			foreach (SyntaxNode node in call.Ancestors())
			{
				if (node is BlockSyntax && scopes.Starts.Contains(node.SpanStart))
					return true;
			}

			if (scopes.Starts.Contains(-1))
				return true;

			type = semanticModel.GetEnclosingSymbol(call.SpanStart, cancellationToken)?.ContainingType;
		}
		else
		{
			type = receiver is null ? member.ContainingType : semanticModel.GetTypeInfo(receiver, cancellationToken).Type as INamedTypeSymbol;
		}

		// An inherited member can lose to a declaration in any intervening type, including another partial declaration.
		for (; type is not null; type = type.BaseType)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (scopes.Parts.Contains((type.Name, type.Arity)))
				return true;

			foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
			{
				if (reference.SyntaxTree == call.SyntaxTree && scopes.Starts.Contains(reference.Span.Start))
					return true;
			}

			if (SymbolEqualityComparer.Default.Equals(type, member.ContainingType))
				break;
		}

		return false;
	}

	private static string GetName(ISymbol member)
	{
		return member switch
		{
			IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator } => "operator",
			IPropertySymbol { IsIndexer: true } => "this[]",
			_ => member.Name,
		};
	}

	/// <summary>Calls in the same tree reuse the index of disabled declarations.</summary>
	private static readonly WeakCache<SyntaxTree, Dictionary<string, Scopes>> s_names = new();

	private static Dictionary<string, Scopes> GetNames(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		s_names.GetOrCompute(syntaxTree, cancellationToken, ReadNames);

	private static Dictionary<string, Scopes> ReadNames(SyntaxTree syntaxTree, CancellationToken cancellationToken)
	{
		Dictionary<string, Scopes> names = new(StringComparer.Ordinal);
		SyntaxNode root = syntaxTree.GetRoot(cancellationToken);

		foreach (SyntaxTrivia trivia in root.DescendantTrivia(static node => node.ContainsDirectives))
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (!trivia.IsKind(SyntaxKind.DisabledTextTrivia))
				continue;

			PiecesRead++;

			// The next token can start a new scope. Only a scope already open at the trivia can own the declaration.
			SyntaxNode? scope = trivia.Token.Parent;

			while (scope is not null && (scope is not (BlockSyntax or TypeDeclarationSyntax) || scope.SpanStart > trivia.SpanStart))
				scope = scope.Parent;

			if (scope is not BlockSyntax && trivia.ToString().Contains("partial"))
				CollectParts(names, trivia);

			if (scope is TypeDeclarationSyntax type)
				CollectMembers(names, type, trivia);
			else
				CollectLocals(names, scope?.SpanStart ?? -1, trivia);
		}

		return names;
	}

	private static void CollectMembers(Dictionary<string, Scopes> names, TypeDeclarationSyntax type, SyntaxTrivia trivia)
	{
		CompilationUnitSyntax unit = SyntaxFactory.ParseCompilationUnit(
			$"class Holder {{\n{trivia}\n}}",
			options: (CSharpParseOptions)type.SyntaxTree.Options
		);

		foreach (MemberDeclarationSyntax member in ((ClassDeclarationSyntax)unit.Members[0]).Members)
		{
			if (FindName(member) is { } name)
				GetScopes(names, name).Starts.Add(type.SpanStart);
		}
	}

	/// <summary>
	/// A fully disabled part has no syntax reference on the active type, so its name and arity stand in for its scope.
	/// </summary>
	private static void CollectParts(Dictionary<string, Scopes> names, SyntaxTrivia trivia)
	{
		CompilationUnitSyntax unit = SyntaxFactory.ParseCompilationUnit(trivia.ToString(), options: (CSharpParseOptions)trivia.SyntaxTree!.Options);

		foreach (SyntaxNode node in unit.DescendantNodes())
		{
			if (node is not TypeDeclarationSyntax type || !type.Modifiers.Any(SyntaxKind.PartialKeyword))
				continue;

			foreach (MemberDeclarationSyntax member in type.Members)
			{
				if (FindName(member) is { } name)
					GetScopes(names, name).Parts.Add((type.Identifier.ValueText, type.Arity));
			}
		}
	}

	private static string? FindName(MemberDeclarationSyntax member)
	{
		return member switch
		{
			MethodDeclarationSyntax method => method.Identifier.ValueText,
			ConstructorDeclarationSyntax => ".ctor",
			OperatorDeclarationSyntax => "operator",
			IndexerDeclarationSyntax => "this[]",
			_ => null,
		};
	}

	private static void CollectLocals(Dictionary<string, Scopes> names, int start, SyntaxTrivia trivia)
	{
		var block = (BlockSyntax)SyntaxFactory.ParseStatement($"{{\n{trivia}\n}}", options: trivia.SyntaxTree!.Options);

		foreach (StatementSyntax statement in block.Statements)
		{
			if (statement is LocalFunctionStatementSyntax local)
				GetScopes(names, local.Identifier.ValueText).Starts.Add(start);
		}
	}

	private static Scopes GetScopes(Dictionary<string, Scopes> names, string name)
	{
		if (!names.TryGetValue(name, out Scopes? scopes))
			names.Add(name, scopes = new Scopes());

		return scopes;
	}

	private sealed class Scopes
	{
		public HashSet<int> Starts { get; } = [];
		public HashSet<(string Type, int Arity)> Parts { get; } = [];
	}
}
