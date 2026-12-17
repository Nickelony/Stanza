using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Checks each private field against every use in its type, including uses in nested types.</summary>
internal static class BlankLineBackingFields
{
	public static ImmutableHashSet<int> ReadGaps(ContainerContext container)
	{
		if (
			container.Node is not TypeDeclarationSyntax type
			|| type.ContainsDiagnostics
			|| type.Modifiers.Any(SyntaxKind.PartialKeyword)
			|| (type.ContainsDirectives && type.DescendantTrivia().Any(StanzaSyntax.IsConditionalDirective))
		)
		{
			return [];
		}

		SemanticModel semanticModel = container.Context.SemanticModel;
		var candidates = new Dictionary<string, (IFieldSymbol Field, PropertyDeclarationSyntax Property, int Boundary)>(StringComparer.Ordinal);

		for (int boundary = 1; boundary < container.Siblings.Length; boundary++)
		{
			container.CancellationToken.ThrowIfCancellationRequested();

			if (
				container.Siblings[boundary - 1] is not FieldDeclarationSyntax { Declaration.Variables.Count: 1 } field
				|| container.Siblings[boundary] is not PropertyDeclarationSyntax property
				|| property.Modifiers.Any(SyntaxKind.PartialKeyword)
				|| !BlankLineKeptPairs.IsWhitespaceGap(field, property, container.CancellationToken)
			)
			{
				continue;
			}

			if (
				semanticModel.GetDeclaredSymbol(field.Declaration.Variables[0], container.CancellationToken)
					is IFieldSymbol { DeclaredAccessibility: Accessibility.Private, IsConst: false, IsFixedSizeBuffer: false } symbol
				&& symbol.IsStatic == property.Modifiers.Any(SyntaxKind.StaticKeyword)
			)
			{
				candidates[symbol.Name] = (symbol, property, boundary);
			}
		}

		ImmutableHashSet<int>.Builder gaps = ImmutableHashSet.CreateBuilder<int>();

		foreach (IdentifierNameSyntax name in type.DescendantNodes().OfType<IdentifierNameSyntax>())
		{
			if (candidates.Count == 0)
				break;

			container.CancellationToken.ThrowIfCancellationRequested();
			string key = name.Identifier.ValueText;

			if (!candidates.TryGetValue(key, out (IFieldSymbol Field, PropertyDeclarationSyntax Property, int Boundary) candidate))
				continue;

			SymbolInfo info = semanticModel.GetSymbolInfo(name, container.CancellationToken);

			if (info.Symbol is not null && !SymbolEqualityComparer.Default.Equals(info.Symbol.OriginalDefinition, candidate.Field))
				continue;

			if (info.Symbol is not null && IsPropertyUse(container, candidate.Property, name))
			{
				gaps.Add(candidate.Boundary);
			}
			else
			{
				candidates.Remove(key);
				gaps.Remove(candidate.Boundary);
			}
		}

		return gaps.ToImmutable();
	}

	private static bool IsPropertyUse(ContainerContext container, PropertyDeclarationSyntax property, IdentifierNameSyntax name)
	{
		if (
			property.ExpressionBody?.Span.Contains(name.Span) != true
			&& property.AccessorList?.Accessors.Any(accessor =>
				accessor.ExpressionBody?.Span.Contains(name.Span) == true || accessor.Body?.Span.Contains(name.Span) == true
			) != true
		)
		{
			return false;
		}

		ExpressionSyntax access = name.Parent is MemberAccessExpressionSyntax member && member.Name == name ? member : name;

		return container.Context.SemanticModel.GetOperation(access, container.CancellationToken)
			is IFieldReferenceOperation
			{
				Instance: null or IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance },
				Parent: not INameOfOperation,
			};
	}
}
