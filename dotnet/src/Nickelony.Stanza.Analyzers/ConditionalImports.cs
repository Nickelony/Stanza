using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Tracks names a conditional import can supply, including imports outside the declaration's file.</summary>
internal sealed class ConditionalImports
{
	/// <summary>All declarations in a compilation share one scan for conditional global imports.</summary>
	private static readonly WeakCache<Compilation, ConditionalImports> s_global = new();

	/// <summary>References to one scope share the scan of its local imports.</summary>
	private static readonly WeakCache<Compilation, WeakCache<SyntaxNode, ConditionalImports>> s_local = new();

	/// <summary>Extension calls share one scan of each imported namespace or static type in the compilation.</summary>
	private static readonly WeakCache<INamespaceOrTypeSymbol, HashSet<string>> s_extensions = new();

	/// <summary>The extension scopes read on this thread, a test seam for the cost of repeated calls.</summary>
	[ThreadStatic]
	public static int ExtensionScopesRead;

	/// <summary>The imports read on this thread, a test seam for repeated references to one scope.</summary>
	[ThreadStatic]
	public static int ImportsRead;

	private readonly Dictionary<string, ImmutableArray<INamespaceOrTypeSymbol>> _aliasTargets = new(StringComparer.Ordinal);
	private readonly HashSet<string> _aliases = new(StringComparer.Ordinal);
	private readonly HashSet<INamespaceOrTypeSymbol> _targets = new(SymbolEqualityComparer.Default);

	public bool IsEmpty => _aliases.Count == 0 && _targets.Count == 0;

	public static ConditionalImports GetGlobal(Compilation compilation, CancellationToken cancellationToken)
	{
		return s_global.GetOrCompute(
			compilation,
			cancellationToken,

			static (compilation, cancellationToken) =>
			{
				ConditionalImports imports = new();

				foreach (SyntaxTree syntaxTree in compilation.SyntaxTrees)
				{
					if (syntaxTree.GetRoot(cancellationToken) is not CompilationUnitSyntax unit)
						continue;

					imports.CollectAliasTargets(compilation, directives: unit.Usings, globalOnly: true, cancellationToken);

					if (unit.ContainsDirectives)
						imports.CollectImports(compilation, scope: unit, global: true, cancellationToken);
				}

				return imports;
			}
		);
	}

	/// <summary>Checks a type, static member or extension method in the scopes that can supply it.</summary>
	public static bool CanChange(SemanticModel semanticModel, SyntaxNode site, CancellationToken cancellationToken, ISymbol? member = null)
	{
		Compilation compilation = semanticModel.Compilation;

		if (GetGlobal(compilation, cancellationToken).CanSupply(semanticModel, site, member, cancellationToken))
			return true;

		if (!site.SyntaxTree.GetRoot(cancellationToken).ContainsDirectives)
			return false;

		WeakCache<SyntaxNode, ConditionalImports> local = s_local.GetOrCompute(compilation, static _ => new());

		foreach (SyntaxNode scope in site.Ancestors())
		{
			if (scope is not (BaseNamespaceDeclarationSyntax or CompilationUnitSyntax))
				continue;

			ConditionalImports imports = local.GetOrCompute(
				scope,
				(semanticModel, cancellationToken),

				static (scope, state) =>
				{
					ConditionalImports result = new();

					result.CollectImports(
						compilation: state.semanticModel.Compilation,
						scope,
						global: false,
						cancellationToken: state.cancellationToken,
						semanticModel: state.semanticModel
					);

					return result;
				}
			);

			if (imports.CanSupply(semanticModel, site, member, cancellationToken))
				return true;
		}

		return false;
	}

	private void CollectImports(
		Compilation compilation,
		SyntaxNode scope,
		bool global,
		CancellationToken cancellationToken,
		SemanticModel? semanticModel = null
	)
	{
		SyntaxList<UsingDirectiveSyntax> directives = scope is CompilationUnitSyntax unit
			? unit.Usings
			: ((BaseNamespaceDeclarationSyntax)scope).Usings;

		TextSpan header = ReadHeader(scope);

		if (HasIdenticalBranches(scope, header, cancellationToken))
			return;

		if (scope is BaseNamespaceDeclarationSyntax)
		{
			foreach (SyntaxNode parent in scope.Ancestors().Reverse())
			{
				if (parent is CompilationUnitSyntax file)
					CollectAliasTargets(compilation, directives: file.Usings, globalOnly: false, cancellationToken, semanticModel);
				else if (parent is BaseNamespaceDeclarationSyntax enclosing)
					CollectAliasTargets(compilation, directives: enclosing.Usings, globalOnly: false, cancellationToken, semanticModel);
			}
		}

		CollectDisabledImports(compilation, scope, header, global, cancellationToken);

		foreach (UsingDirectiveSyntax directive in directives)
		{
			if (directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) != global)
				continue;

			ImportsRead++;

			if (!ConditionalTypes.HasConditionalHeader(directive, directive.Span.End, cancellationToken))
				continue;

			if (
				semanticModel?.SyntaxTree == scope.SyntaxTree
				&& directive.Alias is null
				&& directive.Name is { } name
				&& semanticModel.GetSymbolInfo(name, cancellationToken).Symbol is INamespaceOrTypeSymbol target
			)
			{
				_targets.Add(target);
			}
			else
			{
				CollectImport(compilation, scope, directive, cancellationToken);
			}
		}
	}

	private static TextSpan ReadHeader(SyntaxNode scope)
	{
		int start = scope switch
		{
			NamespaceDeclarationSyntax block => block.OpenBraceToken.Span.End,
			FileScopedNamespaceDeclarationSyntax file => file.SemicolonToken.Span.End,
			_ => scope.FullSpan.Start,
		};

		int end = scope.ChildNodes().OfType<MemberDeclarationSyntax>().FirstOrDefault()?.SpanStart ?? scope.Span.End;
		return TextSpan.FromBounds(start, end);
	}

	/// <summary>One pair of identical import lists cannot change an extension lookup.</summary>
	private static bool HasIdenticalBranches(SyntaxNode scope, TextSpan header, CancellationToken cancellationToken)
	{
		SyntaxTrivia[] markers =
		[
			.. scope.DescendantTrivia(header, static child => child.ContainsDirectives).Where(StanzaSyntax.IsConditionalDirective).Take(4),
		];

		if (
			markers.Length != 3
			|| !markers[0].IsKind(SyntaxKind.IfDirectiveTrivia)
			|| !markers[1].IsKind(SyntaxKind.ElseDirectiveTrivia)
			|| !markers[2].IsKind(SyntaxKind.EndIfDirectiveTrivia)
		)
		{
			return false;
		}

		SourceText sourceText = scope.SyntaxTree.GetText(cancellationToken);

		return sourceText.ToString(TextSpan.FromBounds(markers[0].FullSpan.End, markers[1].FullSpan.Start)).Trim()
			== sourceText.ToString(TextSpan.FromBounds(markers[1].FullSpan.End, markers[2].FullSpan.Start)).Trim();
	}

	/// <summary>An import in a disabled inner scope can hide a name supplied by an outer scope.</summary>
	private void CollectDisabledImports(Compilation compilation, SyntaxNode scope, TextSpan header, bool global, CancellationToken cancellationToken)
	{
		foreach (SyntaxTrivia trivia in scope.DescendantTrivia(header, static child => child.ContainsDirectives))
		{
			if (!trivia.IsKind(SyntaxKind.DisabledTextTrivia))
				continue;

			cancellationToken.ThrowIfCancellationRequested();
			string text = trivia.ToString();

			if (!text.Contains("using") || (global && !text.Contains("global")))
				continue;

			var options = (CSharpParseOptions)scope.SyntaxTree.Options;

			foreach (UsingDirectiveSyntax directive in SyntaxFactory.ParseCompilationUnit(text, options: options).Usings)
			{
				if (directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) == global && !directive.ContainsDiagnostics)
					CollectImport(compilation, scope, directive, cancellationToken);
			}
		}
	}

	private void CollectImport(Compilation compilation, SyntaxNode scope, UsingDirectiveSyntax directive, CancellationToken cancellationToken)
	{
		if (directive.Alias is { } alias)
		{
			_aliases.Add(alias.Name.Identifier.ValueText);
			return;
		}

		if (directive.Name is not { } name)
			return;

		// A closer namespace can hide the alias in a dotted name, so keep both candidates.
		if (FindRelativeTarget(compilation, scope, name) is { } target)
			_targets.Add(target);

		if (scope is BaseNamespaceDeclarationSyntax)
			_targets.UnionWith(FindAliasedTargets(compilation, name, cancellationToken));
	}

	private static INamespaceOrTypeSymbol? FindRelativeTarget(Compilation compilation, SyntaxNode scope, NameSyntax name)
	{
		INamespaceSymbol? owner = compilation.GlobalNamespace;
		SyntaxToken first = name.GetFirstToken();

		if (!first.IsKind(SyntaxKind.GlobalKeyword))
		{
			if (first.Parent?.Parent is AliasQualifiedNameSyntax)
				return null;

			foreach (BaseNamespaceDeclarationSyntax enclosing in scope.AncestorsAndSelf().OfType<BaseNamespaceDeclarationSyntax>().Reverse())
			{
				if (FindTarget(owner, enclosing.Name) is INamespaceSymbol current)
					owner = current;
			}
		}

		// A disabled directive has no semantic model. Resolve its name against the namespaces visible in this compilation.
		for (; owner is not null; owner = owner.ContainingNamespace)
		{
			if (FindTarget(owner, name) is { } target)
				return target;
		}

		return null;
	}

	/// <summary>An import can add a suffix to an alias whose own target depends on an outer alias.</summary>
	private void CollectAliasTargets(
		Compilation compilation,
		SyntaxList<UsingDirectiveSyntax> directives,
		bool globalOnly,
		CancellationToken cancellationToken,
		SemanticModel? semanticModel = null
	)
	{
		List<(string Name, ImmutableArray<INamespaceOrTypeSymbol> Targets)>? aliases = null;

		foreach (UsingDirectiveSyntax directive in directives)
		{
			if (globalOnly && !directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword))
				break;

			if (directive.Alias is not { } alias || directive.Name is not { } name)
				continue;

			INamespaceOrTypeSymbol? bound =
				semanticModel?.SyntaxTree == directive.SyntaxTree ? semanticModel.GetDeclaredSymbol(directive, cancellationToken)?.Target : null;

			// Without a binding, either a nearer namespace or a nearer alias can win a dotted lookup.
			ImmutableArray<INamespaceOrTypeSymbol> targets =
				bound is null && directive.Parent is BaseNamespaceDeclarationSyntax ? FindAliasedTargets(compilation, name, cancellationToken) : [];

			INamespaceOrTypeSymbol? target = bound ?? FindRelativeTarget(compilation, scope: directive, name);

			if (target is not null && !targets.Contains(target, SymbolEqualityComparer.Default))
				targets = targets.Add(target);

			(aliases ??= []).Add((alias.Name.Identifier.ValueText, targets));
		}

		if (aliases is null)
			return;

		// A using directive cannot use an alias declared beside it.
		foreach ((string name, ImmutableArray<INamespaceOrTypeSymbol> targets) in aliases)
			_aliasTargets[name] = targets;
	}

	private ImmutableArray<INamespaceOrTypeSymbol> FindAliasedTargets(Compilation compilation, NameSyntax name, CancellationToken cancellationToken)
	{
		if (name.GetFirstToken().Parent is not IdentifierNameSyntax first || first.Identifier.IsKind(SyntaxKind.GlobalKeyword))
			return [];

		string key = first.Identifier.ValueText;

		if (
			!_aliasTargets.TryGetValue(key, out ImmutableArray<INamespaceOrTypeSymbol> targets)
			&& !GetGlobal(compilation, cancellationToken)._aliasTargets.TryGetValue(key, out targets)
		)
		{
			return [];
		}

		return first == name ? targets : [.. targets.Select(owner => FindTarget(owner, name, boundAlias: first)).OfType<INamespaceOrTypeSymbol>()];
	}

	private static INamespaceOrTypeSymbol? FindTarget(INamespaceOrTypeSymbol owner, NameSyntax name, IdentifierNameSyntax? boundAlias = null)
	{
		foreach (
			SimpleNameSyntax part in name.DescendantNodesAndSelf(static node => node is QualifiedNameSyntax or AliasQualifiedNameSyntax)
				.OfType<SimpleNameSyntax>()
		)
		{
			if (part == boundAlias || (part.Parent is AliasQualifiedNameSyntax alias && alias.Alias == part))
				continue;

			INamespaceOrTypeSymbol? next = null;

			foreach (ISymbol symbol in owner.GetMembers(part.Identifier.ValueText))
			{
				if (symbol is INamespaceSymbol || (symbol is INamedTypeSymbol type && type.Arity == part.Arity))
				{
					next = (INamespaceOrTypeSymbol)symbol;
					break;
				}
			}

			if (next is null)
				return null;

			owner = next;
		}

		return owner;
	}

	private static HashSet<string> ReadExtensions(INamespaceOrTypeSymbol target, CancellationToken cancellationToken)
	{
		ExtensionScopesRead++;

		HashSet<string> names = new(StringComparer.Ordinal);
		ImmutableArray<INamedTypeSymbol> types = target is INamedTypeSymbol imported ? [imported] : target.GetTypeMembers();

		foreach (INamedTypeSymbol type in types)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (!type.IsStatic || !type.MightContainExtensionMethods)
				continue;

			foreach (ISymbol member in type.GetMembers())
			{
				if (member is IMethodSymbol { IsExtensionMethod: true })
					names.Add(member.Name);
			}
		}

		return names;
	}

	private bool CanSupply(SemanticModel semanticModel, SyntaxNode site, ISymbol? member, CancellationToken cancellationToken)
	{
		if (IsEmpty)
			return false;

		if (member is not null)
			return HasMember(member, cancellationToken);

		foreach (SimpleNameSyntax name in site.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
		{
			if (
				(name.Parent is QualifiedNameSyntax qualified && qualified.Right == name)
				|| (name.Parent is AliasQualifiedNameSyntax alias && alias.Name == name)
			)
			{
				continue;
			}

			if (!HasCandidate(name.Identifier.ValueText, name.Arity))
				continue;

			if (site.SyntaxTree != semanticModel.SyntaxTree || semanticModel.GetSymbolInfo(name, cancellationToken).Symbol is INamespaceOrTypeSymbol)
				return true;
		}

		return false;
	}

	private bool HasMember(ISymbol member, CancellationToken cancellationToken)
	{
		foreach (INamespaceOrTypeSymbol target in _targets)
		{
			if (member is IMethodSymbol { IsExtensionMethod: true })
			{
				if (s_extensions.GetOrCompute(target, cancellationToken, ReadExtensions).Contains(member.Name))
					return true;
			}
			else if (target is INamedTypeSymbol type && type.GetMembers(member.Name).Any(static candidate => candidate.IsStatic))
			{
				return true;
			}
		}

		return false;
	}

	private bool HasCandidate(string name, int arity)
	{
		if (_aliases.Contains(name))
			return true;

		foreach (INamespaceOrTypeSymbol target in _targets)
		{
			if (!target.GetTypeMembers(name, arity).IsEmpty)
				return true;
		}

		return false;
	}
}
