using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Reads the values that connect a return to the statements above it.</summary>
internal sealed class BlankLineReturns
{
	private readonly ImmutableArray<SyntaxNode> _siblings;
	private readonly SemanticModel _semanticModel;
	private readonly ReturnGaps _gaps;

	/// <summary>Consecutive returns can share a line, so the set grows as each one reads that line.</summary>
	private readonly Dictionary<ISymbol, PathNode> _values = new(SymbolEqualityComparer.Default);

	private bool _hasThis;
	private bool _hasInstanceMember;

	private int _first = -1;
	private int _end;

	private BlankLineReturns(ContainerContext container)
	{
		_siblings = container.Siblings;
		_semanticModel = container.Context.SemanticModel;
		_gaps = container.Options.ReturnGaps;
	}

	public static BlankLineReturns? Find(ContainerContext container)
	{
		if (container.Options.ReturnGaps == ReturnGaps.MultiLine)
			return null;

		ImmutableArray<SyntaxNode> siblings = container.Siblings;

		if (
			BlankLineOwnership.IsGapOwnedByTwoUnitRule(container, StanzaRules.SeparateJumpStatement)
			&& BlankLineLooseRuns.IsPlainGap(container.Node.SyntaxTree.GetText(container.CancellationToken), siblings[0], siblings[1])
		)
		{
			return null;
		}

		return new BlankLineReturns(container);
	}

	public bool Asks(int first, int boundary, ExpressionSyntax value, bool multiLine)
	{
		if (multiLine)
			return _gaps != ReturnGaps.Unrelated || !HasOnlyCallsOnResult(first, boundary, value);

		if (_siblings[boundary - 1] is not StatementSyntax || value.ContainsDiagnostics)
			return false;

		if (_first != first || boundary < _end)
		{
			_values.Clear();

			_hasThis = false;
			_hasInstanceMember = false;

			_first = first;
			_end = first;
		}

		while (_end < boundary)
		{
			foreach (ValuePath path in ReadPaths(_siblings[_end++], includeWrites: true))
				Add(path);
		}

		// A declaration has no identifier expression. Its symbol points back to the binding, including an out variable.
		var above = TextSpan.FromBounds(_siblings[first].SpanStart, _siblings[boundary - 1].Span.End);

		return !ReadPaths(value, includeWrites: false)
			.Any(path =>
				Matches(path) || path.Root.Locations.Any(location => location.SourceTree == value.SyntaxTree && above.Contains(location.SourceSpan))
			);
	}

	private void Add(ValuePath path)
	{
		_hasThis |= path.Root is INamedTypeSymbol;
		_hasInstanceMember |= path.IsInstanceMember;

		if (!_values.TryGetValue(path.Root, out PathNode node))
			_values.Add(path.Root, node = new PathNode());

		foreach (string segment in path.Segments)
			node = node.GetChild(segment);

		node.IsEnd = true;
	}

	private bool Matches(ValuePath path)
	{
		if ((_hasThis && path.IsInstanceMember) || (_hasInstanceMember && path.Root is INamedTypeSymbol))
			return true;

		if (!_values.TryGetValue(path.Root, out PathNode node))
			return false;

		foreach (string segment in path.Segments)
		{
			if (node.IsEnd)
				return true;

			if (node.FindChild(segment) is not { } child)
				return false;

			node = child;
		}

		return true;
	}

	private IEnumerable<ValuePath> ReadPaths(SyntaxNode node, bool includeWrites)
	{
		foreach (SyntaxNode candidate in BlankLineKeptPairs.ReadValueNodes(node, _semanticModel))
		{
			if (FindRoot(candidate) is not { } root)
				continue;

			(ISymbol symbol, ExpressionSyntax target) = root;
			List<string> segments = [];

			while (FindNextMember(target) is { } name)
			{
				segments.Add(name.Identifier.ValueText);
				target = (ExpressionSyntax)name.Parent!;
			}

			if (!includeWrites && BlankLineKeptPairs.IsWriteOnlyTarget(target))
			{
				// Writing a member still reads its receiver.
				if (segments.Count > 0)
				{
					segments.RemoveAt(segments.Count - 1);
				}
				else if (
					candidate != target
					&& candidate is ThisExpressionSyntax or BaseExpressionSyntax
					&& _semanticModel.GetEnclosingSymbol(candidate.SpanStart)?.ContainingType is { } instance
				)
				{
					symbol = instance;
				}
				else
				{
					continue;
				}
			}

			yield return new ValuePath(symbol, segments);
		}
	}

	private (ISymbol, ExpressionSyntax)? FindRoot(SyntaxNode candidate)
	{
		if (candidate is ThisExpressionSyntax or BaseExpressionSyntax)
		{
			var instance = (ExpressionSyntax)candidate;

			if (FindNextMember(instance) is { } memberName)
			{
				if (_semanticModel.GetSymbolInfo(memberName).Symbol is not { } memberSymbol)
					return null;

				// The method name contributes one segment regardless of its type arguments.
				if (memberSymbol is IMethodSymbol method)
					memberSymbol = method.ConstructedFrom;

				return (memberSymbol, (ExpressionSyntax)memberName.Parent!);
			}

			return _semanticModel.GetTypeInfo(instance).Type is { } type ? (type, instance) : null;
		}

		if (candidate is not IdentifierNameSyntax name)
			return null;

		// Only a static value can start a new path after a dot.
		if (name.Parent is MemberAccessExpressionSyntax member && member.Name == name)
			return FindValue(name) is { IsStatic: true } value ? (value, member) : null;

		if (!BlankLineKeptPairs.IsValueName(name))
			return null;

		// An initializer writes a member of the new instance, even if this instance has the same field.
		if (name.Parent is AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } assignment && assignment.Left == name)
			return null;

		return FindValue(name) is { } symbol ? (symbol, name) : null;
	}

	private static SimpleNameSyntax? FindNextMember(ExpressionSyntax target)
	{
		while (true)
		{
			switch (target.Parent)
			{
				case ParenthesizedExpressionSyntax parentheses:
					target = parentheses;
					continue;

				case PostfixUnaryExpressionSyntax suppression when suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression):
					target = suppression;
					continue;

				case ConditionalAccessExpressionSyntax conditional when conditional.WhenNotNull == target:
					target = conditional;
					continue;

				case ConditionalAccessExpressionSyntax conditional:
					return (BlankLineExpressions.GetChainStart(conditional.WhenNotNull) as MemberBindingExpressionSyntax)?.Name;

				case MemberAccessExpressionSyntax member when member.Expression == target:
					return member.Name;

				default:
					return null;
			}
		}
	}

	private readonly record struct ValuePath(ISymbol Root, List<string> Segments)
	{
		public bool IsInstanceMember => !Root.IsStatic && Root is IFieldSymbol or IPropertySymbol or IEventSymbol or IMethodSymbol;
	}

	/// <summary>A prefix tree avoids comparing every path on the line with every path in the return.</summary>
	private sealed class PathNode
	{
		private Dictionary<string, PathNode>? _children;

		public bool IsEnd { get; set; }

		public PathNode GetChild(string segment)
		{
			_children ??= [];

			if (!_children.TryGetValue(segment, out PathNode child))
				_children.Add(segment, child = new PathNode());

			return child;
		}

		public PathNode? FindChild(string segment) => _children is not null && _children.TryGetValue(segment, out PathNode child) ? child : null;
	}

	private ISymbol? FindValue(IdentifierNameSyntax name)
	{
		ISymbol? symbol = _semanticModel.GetSymbolInfo(name).Symbol;
		return symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol or IEventSymbol or IRangeVariableSymbol ? symbol : null;
	}

	private bool HasOnlyCallsOnResult(int first, int boundary, ExpressionSyntax value)
	{
		if (BlankLineExpressions.UnwrapParenthesesAndSuppression(value) is not IdentifierNameSyntax name || FindValue(name) is not { } result)
			return false;

		for (int index = boundary - 1; index >= first; index--)
		{
			if (
				_siblings[index] is not ExpressionStatementSyntax call
				|| StanzaSyntax.IsMultiLine(call)
				|| BlankLineReceiverCalls.FindReceiver(call.Expression) is not IdentifierNameSyntax receiver
				|| !SymbolEqualityComparer.Default.Equals(result, FindValue(receiver))
			)
			{
				return false;
			}
		}

		return true;
	}
}
