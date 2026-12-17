using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Arguments;

/// <summary>The changes in a Fix All that can influence the same overload resolution.</summary>
internal sealed class ArgumentBatch(SyntaxNode outermost)
{
	private readonly List<(int Index, ArgumentSyntax Argument, SyntaxNode Call)> _edits = [];
	private readonly HashSet<SyntaxNode> _calls = [];

	public static List<ArgumentBatch> FindSharedCalls(SyntaxNode root, ImmutableArray<TextChange> changes, CancellationToken cancellationToken)
	{
		var groups = new Dictionary<SyntaxNode, ArgumentBatch>();

		for (int index = 0; index < changes.Length; index++)
		{
			cancellationToken.ThrowIfCancellationRequested();

			// An insertion starts at the argument, and a removal at the name, colon or whitespace beside it.
			ArgumentSyntax argument = root.FindToken(changes[index].Span.Start).Parent!.FirstAncestorOrSelf<ArgumentSyntax>()!;
			SyntaxNode call = argument.Parent!.Parent!;
			List<SyntaxNode> outers = ArgumentSpeculation.FindLambdaOwners(call);
			SyntaxNode owner = outers.Count == 0 ? call : outers[outers.Count - 1];

			if (!groups.TryGetValue(owner, out ArgumentBatch? group))
				groups.Add(owner, group = new ArgumentBatch(owner));

			group._edits.Add((index, argument, call));
			group._calls.Add(call);

			group._calls.UnionWith(outers);
		}

		// One call may have several names or a name and colon removed separately. Its analyzer checked them together.
		return [.. groups.Values.Where(static group => group._edits.Exists(edit => edit.Call != group._edits[0].Call))];
	}

	public static ImmutableArray<TextChange> CollectSafeEdits(
		List<ArgumentBatch> groups,
		ImmutableArray<TextChange> changes,
		SemanticModel? semanticModel,
		CancellationToken cancellationToken
	)
	{
		HashSet<int> skipped = [];

		foreach (ArgumentBatch group in groups)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (semanticModel is not null && group.KeepsBindings(semanticModel, changes, cancellationToken))
				continue;

			// Keep one complete action in source order. The next pass must rebind before any sibling can change.
			foreach ((int index, _, SyntaxNode call) in group._edits)
			{
				if (call != group._edits[0].Call)
					skipped.Add(index);
			}
		}

		return skipped.Count == 0 ? changes : [.. changes.Where((_, index) => !skipped.Contains(index))];
	}

	private bool KeepsBindings(SemanticModel semanticModel, ImmutableArray<TextChange> changes, CancellationToken cancellationToken)
	{
		var names = new Dictionary<SyntaxNode, string>();
		bool namesThem = changes[_edits[0].Index].Span.IsEmpty;

		foreach ((int index, ArgumentSyntax argument, _) in _edits)
		{
			TextChange change = changes[index];

			if (change.Span.IsEmpty != namesThem)
				return false;

			names[argument] = namesThem ? SyntaxFactory.ParseToken(change.NewText!).ValueText : string.Empty;
		}

		return ArgumentSpeculation.KeepsCombinedBindings(semanticModel, outermost, calls: _calls, names, namesThem, cancellationToken);
	}
}
