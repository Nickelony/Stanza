using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.CodeFixes;

/// <summary>The document a fix reads, with its syntax root and text fetched once.</summary>
internal readonly record struct FixDocument(Document Document, SyntaxNode Root, SourceText Text, bool FixAll = false)
{
	private readonly Dictionary<(string Id, SyntaxNode Container), (ImmutableArray<SyntaxNode> Siblings, Diagnostic First)>? _runs = FixAll
		? []
		: null;

	/// <summary>Reads the siblings once per container in a Fix All, leaving each single fix independent.</summary>
	public (ImmutableArray<SyntaxNode> Siblings, Diagnostic? First) GetRun(SyntaxNode container, Diagnostic diagnostic)
	{
		if (_runs is null)
			return (StanzaSyntax.ReadSiblings(container), null);

		if (_runs.TryGetValue((diagnostic.Id, container), out (ImmutableArray<SyntaxNode> Siblings, Diagnostic First) run))
			return run;

		ImmutableArray<SyntaxNode> siblings = StanzaSyntax.ReadSiblings(container);
		_runs.Add((diagnostic.Id, container), (siblings, diagnostic));

		return (siblings, null);
	}
}
