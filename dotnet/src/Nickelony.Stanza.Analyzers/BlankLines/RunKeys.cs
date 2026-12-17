using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nickelony.Stanza.Analyzers.BlankLines;

internal enum RunKind
{
	None,
	Constant,
	Variable,
	ExplicitDeclaration,
	UsingDeclaration,
	Type,
	ConstantType,
	Constructor,
	Destructor,
	Event,
	Indexer,
	Method,
	Operator,
	Property,
	EnumMember,
	Delegate,
	TypeDeclaration,
	Namespace,
	Call,
	ReceiverCall,
	Assertion,
	Await,
	Yield,
	Subscription,
	Assignment,
	LocalFunction,
}

/// <summary>What puts a sibling in a run: its kind, a name that splits the kind, and an assignment root.</summary>
internal readonly record struct RunKey(RunKind Kind, string? Name = null, ISymbol? Root = null);

/// <summary>Classifies siblings and compares their keys without reading the gaps between them.</summary>
internal static class RunKeys
{
	/// <summary>The key name of a deconstruction of several kinds, which no run continues through.</summary>
	private const string SeveralTargets = nameof(BlankLineGrouping.AssignmentKind.Several);

	/// <summary>The key name of a deconstruction declaration, which the shapes option splits off.</summary>
	private const string DeconstructionDeclaration = "deconstruction";

	/// <summary>The key name of a <c>static</c> local function, which the modifiers option splits off.</summary>
	private const string StaticLocalFunction = "static";

	/// <summary>Whether a run of any kind could cross the gap, before assignments split by target.</summary>
	public static bool CanShareRun(SyntaxNode previous, SyntaxNode next, StanzaOptions options, GapOwners gapOwners)
	{
		return ContinuesRun(GetDeclarationRunKey(previous, options, gapOwners), GetDeclarationRunKey(next, options, gapOwners))
			|| ContinuesRun(GetTypeKey(previous, options), GetTypeKey(next, options))
			|| ContinuesRun(GetMemberGroupKey(previous), GetMemberGroupKey(next))
			|| ContinuesRun(GetModifierGroupKey(previous), GetModifierGroupKey(next));
	}

	/// <summary>Whether a sibling of this key can join the run of the sibling above it.</summary>
	/// <remarks>
	/// A mixed deconstruction stands alone. Otherwise a target of no kind joins either neighbor.
	/// </remarks>
	public static bool ContinuesRun(RunKey previousKey, RunKey key)
	{
		if (previousKey.Kind == RunKind.None || key.Kind != previousKey.Kind)
			return false;

		if (key.Kind != RunKind.Assignment)
			return key.Name == previousKey.Name;

		if (previousKey.Name == SeveralTargets || key.Name == SeveralTargets)
			return false;

		if (previousKey.Name is null || key.Name is null || key.Name == previousKey.Name)
			return true;

		// Two assignments through one root join whatever their kinds, as `_a = Read();` and `_a.B = 1;` do.
		return key.Root is not null && SymbolEqualityComparer.Default.Equals(key.Root, previousKey.Root);
	}

	/// <summary>Builds the reader of the keys that form the runs of statements.</summary>
	public static Func<SyntaxNode, RunKey> BuildStatementKeyReader(
		StanzaOptions options,
		GapOwners gapOwners,
		Func<SyntaxNode, BlankLineGrouping.AssignmentTarget>? readTarget
	)
	{
		return node => GetSplitRunKey(node, options, gapOwners, readTarget);
	}

	/// <summary>Builds the reader of the keys that form the runs of subscriptions.</summary>
	public static Func<SyntaxNode, RunKey> BuildSubscriptionKeyReader(
		StanzaOptions options,
		GapOwners gapOwners,
		Func<SyntaxNode, bool> isSubscription
	)
	{
		return node => isSubscription(node) ? new RunKey(RunKind.Subscription) : GetDeclarationRunKey(node, options, gapOwners);
	}

	/// <summary>Reads the run kind of a statement, where a target reader names what an assignment writes.</summary>
	/// <remarks>
	/// Without a reader every assignment is one kind, as the setting <c>merge</c> asks.
	/// </remarks>
	private static RunKey GetSplitRunKey(
		SyntaxNode node,
		StanzaOptions options,
		GapOwners gapOwners,
		Func<SyntaxNode, BlankLineGrouping.AssignmentTarget>? readTarget
	)
	{
		RunKey key = GetDeclarationRunKey(node, options, gapOwners);

		if (key.Kind != RunKind.Assignment || readTarget is null)
			return key;

		BlankLineGrouping.AssignmentTarget target = readTarget(node);
		return new RunKey(RunKind.Assignment, Name: ReadTargetName(target.Kind), Root: target.Root);
	}

	private static string? ReadTargetName(BlankLineGrouping.AssignmentKind kind)
	{
		return kind switch
		{
			BlankLineGrouping.AssignmentKind.Field => nameof(BlankLineGrouping.AssignmentKind.Field),
			BlankLineGrouping.AssignmentKind.Property => nameof(BlankLineGrouping.AssignmentKind.Property),
			BlankLineGrouping.AssignmentKind.Local => nameof(BlankLineGrouping.AssignmentKind.Local),
			BlankLineGrouping.AssignmentKind.Element => nameof(BlankLineGrouping.AssignmentKind.Element),
			BlankLineGrouping.AssignmentKind.Several => SeveralTargets,
			_ => null,
		};
	}

	/// <summary>Reads the run kind of a statement, including the await, yield and local function kinds.</summary>
	private static RunKey GetDeclarationRunKey(SyntaxNode node, StanzaOptions options, GapOwners gapOwners)
	{
		RunKey variableKey = GetVariableLikeKey(node);

		if (variableKey.Kind != RunKind.None)
		{
			// Where typing is merged, a declaration with a type written joins a run of `var` ones.
			if (!options.SplitsDeclarationTyping && variableKey.Kind == RunKind.ExplicitDeclaration)
				variableKey = new RunKey(RunKind.Variable);

			return options.SplitsDeclarationShapes && node is ExpressionStatementSyntax
				? variableKey with
				{
					Name = DeconstructionDeclaration,
				}
				: variableKey;
		}

		if (gapOwners.YieldRuleOn && node.IsKind(SyntaxKind.YieldReturnStatement))
			return new RunKey(RunKind.Yield);

		if (gapOwners.LocalFunctionRuleOn && node is LocalFunctionStatementSyntax localFunction)
			return ReadLocalFunctionKey(localFunction, options);

		if (node is not ExpressionStatementSyntax expressionStatement)
			return default;

		RunKey expressionKey = GetExpressionRunKey(expressionStatement, options, gapOwners);

		// An awaited assertion stays an assertion, since checking a result is the more specific intent.
		return
			gapOwners.AwaitRuleOn
			&& expressionKey.Kind is not (RunKind.Assertion or RunKind.ReceiverCall)
			&& BlankLineExpressions.IsAwaitStatement(expressionStatement.Expression)
			? new RunKey(RunKind.Await)
			: expressionKey;
	}

	/// <summary>Reads the key of a local function, which only a single-line one has.</summary>
	/// <remarks>
	/// A multi-line local function has no kind, since ZA0001 owns the gaps around it.
	/// </remarks>
	private static RunKey ReadLocalFunctionKey(LocalFunctionStatementSyntax localFunction, StanzaOptions options)
	{
		if (StanzaSyntax.IsMultiLine(localFunction))
			return default;

		bool splitsStatic = options.SplitsLocalFunctionModifiers && localFunction.Modifiers.Any(SyntaxKind.StaticKeyword);
		return new RunKey(RunKind.LocalFunction, Name: splitsStatic ? StaticLocalFunction : null);
	}

	private static RunKey GetExpressionRunKey(ExpressionStatementSyntax statement, StanzaOptions options, GapOwners gapOwners)
	{
		ExpressionSyntax expression = statement.Expression;

		if (BlankLineExpressions.FindInvocation(expression) is not { } invocation)
			return BlankLineExpressions.FindAssignment(expression) is not null ? new RunKey(RunKind.Assignment) : default;

		// A chain is named by the call it starts from, so what it goes on to do with the result, such as `.ConfigureAwait(false)`, names no run.
		InvocationExpressionSyntax rootInvocation = BlankLineExpressions.GetRootInvocation(invocation);

		string? rootName = BlankLineExpressions.FindName(rootInvocation.Expression);

		if (rootName is null)
			return default;

		string? receiverName = BlankLineExpressions.FindRoot(rootInvocation.Expression, options.AssertionRoots);

		if (receiverName is not null)
			return new RunKey(RunKind.Assertion, Name: receiverName);

		return gapOwners.FindReceiverCall?.Invoke(statement) is { } receiver
			? new RunKey(RunKind.ReceiverCall, Name: receiver)
			: new RunKey(RunKind.Call, Name: rootName);
	}

	/// <summary>Finds the family that owns a run of this kind, or none for a kind of member or type.</summary>
	public static RunFamily? FindFamily(RunKind kind)
	{
		return kind switch
		{
			RunKind.Constant or RunKind.Variable or RunKind.ExplicitDeclaration or RunKind.UsingDeclaration => RunFamily.Declaration,
			RunKind.Call or RunKind.ReceiverCall => RunFamily.Invocation,
			RunKind.Assertion => RunFamily.Assertion,
			RunKind.Await => RunFamily.Await,
			RunKind.Yield => RunFamily.Yield,
			RunKind.Subscription => RunFamily.Subscription,
			RunKind.Assignment => RunFamily.Assignment,
			RunKind.LocalFunction => RunFamily.LocalFunction,
			_ => null,
		};
	}

	public static RunKey GetMemberGroupKey(SyntaxNode node)
	{
		if (IsVariableLikeDeclaration(node))
			return GetVariableLikeKey(node);

		RunKind memberKind = GetMemberKind(node);
		return memberKind == RunKind.None ? default : new RunKey(memberKind);
	}

	/// <summary>Splits a member group by its access, static and readonly modifiers.</summary>
	public static RunKey GetModifierGroupKey(SyntaxNode node)
	{
		// A top-level statement shares a member's container but is no member, so it joins no run.
		if (node is not MemberDeclarationSyntax member)
			return default;

		RunKey memberKey = GetMemberGroupKey(node);

		if (memberKey.Kind == RunKind.None)
			return memberKey;

		bool isStatic = member.Modifiers.Any(SyntaxKind.StaticKeyword);
		bool isReadOnly = member.Modifiers.Any(SyntaxKind.ReadOnlyKeyword);

		string? modifiers = (isStatic, isReadOnly) switch
		{
			(true, true) => "static readonly",
			(true, false) => "static",
			(false, true) => "readonly",
			_ => null,
		};

		string? access = FindAccessLevel(member);

		return new RunKey(
			memberKey.Kind,

			Name: access is null ? modifiers
				: modifiers is null ? access
				: $"{access} {modifiers}"
		);
	}

	/// <summary>Finds the access of a member, or the default its container gives; an enum member has none.</summary>
	private static string? FindAccessLevel(MemberDeclarationSyntax member)
	{
		if (member is EnumMemberDeclarationSyntax)
			return null;

		return ReadWrittenAccess(member)
			?? FindAccessOfOtherPart(member)
			?? member.Parent switch
			{
				InterfaceDeclarationSyntax => "public",
				TypeDeclarationSyntax => "private",
				_ => "internal",
			};
	}

	private static string? ReadWrittenAccess(MemberDeclarationSyntax member)
	{
		bool isPublic = member.Modifiers.Any(SyntaxKind.PublicKeyword);
		bool isPrivate = member.Modifiers.Any(SyntaxKind.PrivateKeyword);
		bool isProtected = member.Modifiers.Any(SyntaxKind.ProtectedKeyword);
		bool isInternal = member.Modifiers.Any(SyntaxKind.InternalKeyword);

		return (isPublic, isPrivate, isProtected, isInternal) switch
		{
			(true, _, _, _) => "public",
			(_, true, true, _) => "private protected",
			(_, true, _, _) => "private",
			(_, _, true, true) => "protected internal",
			(_, _, true, _) => "protected",
			(_, _, _, true) => "internal",
			_ => null,
		};
	}

	/// <summary>Finds the access another part of a partial type writes, as all parts share one access.</summary>
	/// <remarks>
	/// Only a part beside it is read, as a part elsewhere may write one the tree does not show.
	/// </remarks>
	private static string? FindAccessOfOtherPart(MemberDeclarationSyntax member)
	{
		if (member is not TypeDeclarationSyntax part || !part.Modifiers.Any(SyntaxKind.PartialKeyword))
			return null;

		if (part.Parent is not { } container)
			return null;

		// One pass over the container reads the access of every partial type in it, so a part does not scan its siblings.
		Dictionary<(SyntaxKind Kind, string Name, int Arity), string> accesses = s_partAccesses.GetOrCompute(container, ReadPartAccesses);

		return accesses.TryGetValue(ReadPartKey(part), out string? access) ? access : null;
	}

	/// <summary>Reads the first access written for each partial type of a container.</summary>
	private static Dictionary<(SyntaxKind Kind, string Name, int Arity), string> ReadPartAccesses(SyntaxNode container)
	{
		Dictionary<(SyntaxKind Kind, string Name, int Arity), string> accesses = [];

		foreach (SyntaxNode child in container.ChildNodes())
		{
			if (child is not TypeDeclarationSyntax other || !other.Modifiers.Any(SyntaxKind.PartialKeyword))
				continue;

			if (ReadWrittenAccess(other) is { } access && !accesses.ContainsKey(ReadPartKey(other)))
				accesses.Add(ReadPartKey(other), access);
		}

		return accesses;
	}

	private static (SyntaxKind Kind, string Name, int Arity) ReadPartKey(TypeDeclarationSyntax type) =>
		(type.Kind(), type.Identifier.ValueText, type.TypeParameterList?.Parameters.Count ?? 0);

	private static RunKind GetMemberKind(SyntaxNode node)
	{
		return node switch
		{
			ConstructorDeclarationSyntax => RunKind.Constructor,
			DestructorDeclarationSyntax => RunKind.Destructor,
			EventDeclarationSyntax => RunKind.Event,
			IndexerDeclarationSyntax => RunKind.Indexer,
			MethodDeclarationSyntax => RunKind.Method,
			OperatorDeclarationSyntax => RunKind.Operator,
			ConversionOperatorDeclarationSyntax => RunKind.Operator,
			PropertyDeclarationSyntax => RunKind.Property,
			EnumMemberDeclarationSyntax => RunKind.EnumMember,
			DelegateDeclarationSyntax => RunKind.Delegate,
			BaseTypeDeclarationSyntax => RunKind.TypeDeclaration,
			BaseNamespaceDeclarationSyntax => RunKind.Namespace,
			_ => RunKind.None,
		};
	}

	public static RunKey GetTypeKey(SyntaxNode node, StanzaOptions options)
	{
		if (!options.SplitsDeclarationShapes && node is ExpressionStatementSyntax && GetDeclarationKind(node) == RunKind.Variable)
			return new RunKey(RunKind.Type, Name: "var");

		TypeSyntax? type = node switch
		{
			LocalDeclarationStatementSyntax localDeclaration => localDeclaration.Declaration.Type,
			FieldDeclarationSyntax fieldDeclaration => fieldDeclaration.Declaration.Type,
			EventFieldDeclarationSyntax eventField => eventField.Declaration.Type,
			_ => null,
		};

		if (type is null)
			return default;

		string typeKey = ReadTypeKey(type);

		// A const declaration never joins a run of non-const ones.
		RunKind kind = GetDeclarationKind(node) == RunKind.Constant ? RunKind.ConstantType : RunKind.Type;
		return new RunKey(kind, Name: typeKey);
	}

	/// <summary>Joins the type's tokens with single spaces, so whitespace inside a type cannot split a run.</summary>
	private static string ReadTypeKey(SyntaxNode type)
	{
		StringBuilder builder = new();

		foreach (SyntaxToken token in type.DescendantTokens())
		{
			if (builder.Length > 0)
				builder.Append(' ');

			builder.Append(token.Text);
		}

		return builder.ToString();
	}

	private static RunKey GetVariableLikeKey(SyntaxNode node)
	{
		RunKind kind = GetDeclarationKind(node);
		return kind == RunKind.None ? default : new RunKey(kind);
	}

	private static RunKind GetDeclarationKind(SyntaxNode node)
	{
		return node switch
		{
			// Taking a resource is a different job from declaring a value, so a `using` declaration is a kind of its own.
			LocalDeclarationStatementSyntax localDeclaration => localDeclaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
				? RunKind.UsingDeclaration
				: GetDeclarationKind(localDeclaration.IsConst, localDeclaration.Declaration.Type),

			FieldDeclarationSyntax fieldDeclaration => GetDeclarationKind(
				fieldDeclaration.Modifiers.Any(SyntaxKind.ConstKeyword),
				fieldDeclaration.Declaration.Type
			),

			// An event field is a field for a declaration run, but it can never be const.
			EventFieldDeclarationSyntax eventField => GetDeclarationKind(isConst: false, eventField.Declaration.Type),

			// A deconstruction such as `var (a, b) = Read();` declares in the syntax of an assignment.
			ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: DeclarationExpressionSyntax deconstruction } } =>
				GetDeclarationKind(isConst: false, deconstruction.Type),

			// So does `(int a, int b) = Read();`, while a tuple that writes an existing name, as `(int a, b)` does, assigns.
			ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: TupleExpressionSyntax tuple } } => GetDeclarationKind(tuple),
			_ => RunKind.None,
		};
	}

	/// <summary>Reads the kind a tuple declares, which is none unless every element declares.</summary>
	private static RunKind GetDeclarationKind(TupleExpressionSyntax tuple)
	{
		RunKind kind = RunKind.Variable;

		foreach (ArgumentSyntax argument in tuple.Arguments)
		{
			RunKind element = argument.Expression switch
			{
				DeclarationExpressionSyntax declaration => GetDeclarationKind(isConst: false, declaration.Type),
				TupleExpressionSyntax nested => GetDeclarationKind(nested),
				_ => RunKind.None,
			};

			if (element == RunKind.None)
				return RunKind.None;

			// One explicit type makes the whole a declaration with types, as `var` declares only where every element does.
			if (element == RunKind.ExplicitDeclaration)
				kind = RunKind.ExplicitDeclaration;
		}

		return kind;
	}

	private static RunKind GetDeclarationKind(bool isConst, TypeSyntax type)
	{
		if (isConst)
			return RunKind.Constant;

		if (type is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == "var")
			return RunKind.Variable;

		return RunKind.ExplicitDeclaration;
	}

	public static bool IsVariableLikeDeclaration(SyntaxNode node) => GetDeclarationKind(node) != RunKind.None;

	private static readonly WeakCache<SyntaxNode, Dictionary<(SyntaxKind Kind, string Name, int Arity), string>> s_partAccesses = new();
}
