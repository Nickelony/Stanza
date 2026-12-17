using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Expressions;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Expressions;

[TestClass]
public sealed class UsePatternForNullCheckTests
{
	[TestMethod]
	public async Task CallsInBodiesLeaveNullChecksInHeadersAvailable()
	{
		string fixedSource = NullCheckViews
			.Headers.Replace("== null", "is null", System.StringComparison.Ordinal)
			.Replace("!= null", "is not null", System.StringComparison.Ordinal);

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(
			NullCheckViews.Headers,
			new RunOptions([new UsePatternForNullCheckAnalyzer()]) { DiagnosticOptions = Rule }
		);

		Assert.HasCount(8, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheFirstEditOfALongPredicateCanChangeTheOverloadOnItsOwn()
	{
		const string source =
			Pair
			+ """
				class C
				{
					int Pick(Func<object, object, bool?> f) => 1;
					int Pick(Func<Pair, int, bool> f) => 2;
					int Run() => Pick((x, y) => x == null || y == null || y == null || y == null || y == null);
				}
				""";

		string fixedSource = source.Replace("== null", "is null", StringComparison.Ordinal);

		Assert.IsFalse(
			await RoslynTestHarness.OffersFixWithoutPropertiesAsync(
				source,
				new UsePatternForNullCheckAnalyzer(),
				Rule
			)
		);

		Assert.HasCount(
			4,
			await RoslynTestHarness.GetActionsAsync(source, diagnosticOptions: Rule)
		);

		RoslynTestHarness.AssertFixedText(
			fixedSource,
			await RoslynTestHarness.RunFixAllAsync(source, Rule)
		);
	}

	[TestMethod]
	[DataRow(4, 15)]
	[DataRow(5, 1)]
	[DataRow(50, 1)]
	public void ALongPredicateBoundsTheTrialsAcrossCalls(int count, int expected)
	{
		string checks = string.Join(" || ", Enumerable.Repeat("x == null", count));

		string source =
			$"using System.Linq; class C {{ bool Run(string[] rows) => rows.Any(x => {checks}) || rows.All(x => x != null); }}";

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);
		NullCheckBinding.Trials = 0;

		foreach (
			BinaryExpressionSyntax check in model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
		)
		{
			if (
				check.IsKind(SyntaxKind.EqualsExpression)
				|| check.IsKind(SyntaxKind.NotEqualsExpression)
			)
			{
				Assert.IsFalse(NullCheckBinding.CanChangeTarget(model, check, default));
			}
		}

		Assert.AreEqual(expected, NullCheckBinding.Trials);
	}

	[TestMethod]
	[DataRow("bool Empty(string name) => name == null;")]
	[DataRow("bool Empty(List<string> names) => names.Exists(name => name == null);")]
	public async Task FixAllSkipsAnUnsafeFirstEditLeftByAPragma(string other)
	{
		string source =
			Pair
			+ $$"""
				class C
				{
					int Pick(Func<object, object, bool?> f) => 1;
					int Pick(Func<Pair, int, bool> f) => 2;
					int Run() => Pick((x, y) => x == null
				#pragma warning disable ZA0651
						|| y == null || y == null || y == null || y == null);
				#pragma warning restore ZA0651
					{{other}}
				}
				""";

		string fixedSource = source.Replace(
			"name == null",
			"name is null",
			StringComparison.Ordinal
		);

		RoslynTestHarness.AssertFixedText(
			fixedSource,
			await RoslynTestHarness.RunFixAllAsync(source, Rule, assertFixedPoint: false)
		);
	}

	[TestMethod]
	public async Task FixAllChecksTheSubsetOfALongPredicateLeftByAPragma()
	{
		const string source =
			Pair
			+ """
				class C
				{
					int Pick(Func<object, object, bool?> f) => 1;
					int Pick(Func<Pair, int, bool> f) => 2;
					int Run() => Pick((x, y) => x == null || x == null
				#pragma warning disable ZA0651
						|| y == null || y == null || y == null);
				#pragma warning restore ZA0651
				}
				""";

		string fixedSource = source.Replace(
			"x == null || x",
			"x is null || x",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(source, Rule);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("rows.Any(x => x.A == null || x.B == null || x.C == null || x.D == null)")]
	[DataRow("rows.Where(x => x.A == null || x.B == null || x.C == null || x.D == null).Any()")]
	[DataRow(
		"rows.Any(x => x.A == null || x.B == null || x.C == null || x.D == null || x.E == null)"
	)]
	[DataRow(
		"Wrap(rows.Where(x => x != null).Where(x => x != null).Where(x => x != null).Where(x => x != null).Any())"
	)]
	public async Task LongPredicatesAndWrappedChainsKeepEverySafeEdit(string predicate)
	{
		string source = $$"""
			using System.Linq;
			class Row
			{
				public string A, B, C, D, E;
				bool Wrap(bool result) => result;
				bool Run(Row[] rows) => {{predicate}};
			}
			""";

		string fixedSource = source
			.Replace("== null", "is null", StringComparison.Ordinal)
			.Replace("!= null", "is not null", StringComparison.Ordinal);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions([new UsePatternForNullCheckAnalyzer()]) { DiagnosticOptions = Rule }
		);
	}

	[TestMethod]
	public async Task ALongLambdaWithOneTargetKeepsEveryPattern()
	{
		const string source = """
			class C
			{
				bool Pick(Func<object, bool> f) => f(this);
				bool Run() => Pick(x => x == null || x != null || x == null || x != null);
				Func<object, bool> Filter => x => x == null || x != null || x == null || x != null;
			}
			""";

		string fixedSource = source
			.Replace("== null", "is null", StringComparison.Ordinal)
			.Replace("!= null", "is not null", StringComparison.Ordinal);

		RoslynTestHarness.AssertFixedText(
			fixedSource,
			await RoslynTestHarness.RunFixAllAsync(source, Rule)
		);
	}

	[TestMethod]
	public void OppositeDirectionsInOneStatementTakeSeparateTrials()
	{
		const string source = """
			using System;
			class C
			{
				int Pick(Func<object, bool?> f) => 1;
				int Pick(Func<int, bool> f) => 2;
				int Only(Func<object, bool> f) => 3;
				int Run() => Only(x => x == null) + Pick(x => x is null);
			}
			""";

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);
		SyntaxNode root = model.SyntaxTree.GetRoot();

		BinaryExpressionSyntax comparison = root.DescendantNodes()
			.OfType<BinaryExpressionSyntax>()
			.Single(static node => node.IsKind(SyntaxKind.EqualsExpression));

		IsPatternExpressionSyntax pattern = root.DescendantNodes()
			.OfType<IsPatternExpressionSyntax>()
			.Single();

		Assert.IsFalse(NullCheckBinding.CanChangeTarget(model, comparison, default));
		Assert.IsTrue(NullCheckBinding.CanChangeTarget(model, pattern, default));
	}

	[TestMethod]
	[DataRow("from x in this select x == null")]
	[DataRow("Pick(checked(x => x == null))")]
	[DataRow("Pick((x, y) => x == null || y == null)")]
	[DataRow("Pick((x, y) => x == null || y == null || x == null || y == null)")]
	public async Task AQueryOrPartialRewriteCanPickAnotherOverload(string call)
	{
		string source =
			Pair
			+ $$"""
				class C
				{
					public int Select(Func<object, bool?> f) => 1;
					public int Select(Func<Pair, bool> f) => 2;
					int Pick(Func<object, bool?> f) => 1;
					int Pick(Func<Pair, bool> f) => 2;
					int Pick(Func<object, object, bool?> f) => 1;
					int Pick(Func<Pair, int, bool> f) => 2;
					int Run() => {{call}};
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task MatchingOverloadsAndCollectionInitializersKeepSafePatterns()
	{
		const string source =
			Pair
			+ """
				class C
				{
					int Pick(Func<object, bool> f) => 1;
					int Pick(Func<Pair, bool> f) => 2;
					int Run() => Pick(x => x == null);
					Func<string, bool>[] tests = { x => x == null };
				}
				""";

		string fixedSource = source.Replace("== null", "is null", StringComparison.Ordinal);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions([new UsePatternForNullCheckAnalyzer()]) { DiagnosticOptions = Rule }
		);
	}

	[TestMethod]
	public async Task TheSelectOfAQueryableLeftJoinStaysInTheExpressionTree()
	{
		const string source = """
			using System.Linq;
			class C
			{
				object Run(IQueryable<string> items) =>
					from x in items
					join y in items on x equals y into matches
					from z in matches.DefaultIfEmpty()
					select z == null ? "none" : z;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task ACollectionOrExpressionTreeOverloadCanChangeAnInferredLambdaTarget()
	{
		const string types =
			Pair
			+ """
				class Bag : System.Collections.IEnumerable
				{
					public System.Collections.IEnumerator GetEnumerator() => null;
					public void Add(Func<object, bool?> f) { }
					public void Add(Func<Pair, bool> f) { }
					void Pick(Func<object, bool?> f) { }
					void Pick(System.Linq.Expressions.Expression<Func<Pair, bool>> f) { }

				""";

		const string source =
			types
			+ """
					void Run()
					{
						Pick(x => x == null);
						Pick((object x) => x == null);
						_ = new Bag { x => x == null, (object x) => x == null };
					}
				}
				""";

		const string fixedSource =
			types
			+ """
					void Run()
					{
						Pick(x => x == null);
						Pick((object x) => x is null);
						_ = new Bag { x => x == null, (object x) => x is null };
					}
				}
				""";

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions([new UsePatternForNullCheckAnalyzer()]) { DiagnosticOptions = Rule }
		);
	}

	[TestMethod]
	public async Task AnOverloadedIndexerOrConstructorInitializerCanChangeTheLambdaTarget()
	{
		const string source =
			Pair
			+ """
				class Parent
				{
					public Parent(Func<object, bool?> f) { }
					public Parent(Func<Pair, bool> f) { }
				}
				class C : Parent
				{
					C() : base(x => x == null) { }
					int this[Func<object, bool?> f] => 1;
					int this[Func<Pair, bool> f] => 2;
					int Run() => this[x => x == null];
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AReturnedLambdaCanTakeItsParameterTypeFromAnOverload()
	{
		const string source =
			Pair
			+ """
				class C
				{
					int Pick(Func<Func<object, bool?>> f) => 1;
					int Pick(Func<Func<Pair, bool>> f) => 2;
					int Run() => Pick(() => x => x == null);
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public void LambdaComparisonsInAChainShareOneTrial()
	{
		string source =
			"using System.Linq; class C { bool Wrap(bool value) => value; bool Run(string[] rows) => Wrap(rows"
			+ string.Concat(Enumerable.Repeat(".Where(x => x == null)", 65))
			+ ".Any()); }";

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);
		NullCheckBinding.Trials = 0;

		foreach (
			BinaryExpressionSyntax binary in model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
		)
		{
			if (
				binary.IsKind(SyntaxKind.EqualsExpression)
				|| binary.IsKind(SyntaxKind.NotEqualsExpression)
			)
			{
				Assert.IsFalse(NullCheckBinding.CanChangeTarget(model, binary, default));
			}
		}

		Assert.AreEqual(1, NullCheckBinding.Trials);
	}

	[TestMethod]
	[DataRow("x => x == null")]
	[DataRow("x => x == null || x == null")]
	[DataRow("(x => x is null || x == null)")]
	public async Task APatternThatCanChangeTheLambdaOverloadIsLeftAlone(string argument)
	{
		string source =
			Pair
			+ $$"""
				class C
				{
					int Pick(Func<object, bool?> f) => 1;
					int Pick(Func<Pair, bool> f) => 2;
					int Run() => Pick({{argument}});
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task APatternWithAFixedLambdaParameterTypeStillReplacesTheComparison()
	{
		const string source =
			Pair
			+ """
				class C
				{
					int Pick(Func<object, bool?> f) => 1;
					int Pick(Func<Pair, bool> f) => 2;
					int Only(Func<object, bool> f) => 3;
					int Run() => Pick((object x) => x == null) + Only(x => x == null);
				}
				""";

		const string fixedSource =
			Pair
			+ """
				class C
				{
					int Pick(Func<object, bool?> f) => 1;
					int Pick(Func<Pair, bool> f) => 2;
					int Only(Func<object, bool> f) => 3;
					int Run() => Pick((object x) => x is null) + Only(x => x is null);
				}
				""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	private const string Token =
		"class Token\n{\n"
		+ "\tpublic static bool operator ==(Token left, Token right) => true;\n"
		+ "\tpublic static bool operator !=(Token left, Token right) => false;\n"
		+ "\tpublic override bool Equals(object other) => true;\n"
		+ "\tpublic override int GetHashCode() => 0;\n"
		+ "}\n\n";

	private const string Money =
		"struct Money\n{\n"
		+ "\tpublic static bool operator ==(Money left, Money right) => true;\n"
		+ "\tpublic static bool operator !=(Money left, Money right) => false;\n"
		+ "\tpublic override bool Equals(object other) => true;\n"
		+ "\tpublic override int GetHashCode() => 0;\n"
		+ "}\n\n";

	private const string Pair =
		"class Pair\n{\n"
		+ "\tpublic static object operator ==(Pair left, Pair right) => left;\n"
		+ "\tpublic static object operator !=(Pair left, Pair right) => right;\n"
		+ "\tpublic override bool Equals(object other) => true;\n"
		+ "\tpublic override int GetHashCode() => 0;\n"
		+ "}\n\n";

	private const string ExtensionOperators =
		"class Token\n{\n}\n\nstatic class TokenOperators\n{\n\textension(Token)\n\t{\n"
		+ "\t\tpublic static bool operator ==(Token left, Token right) => true;\n"
		+ "\t\tpublic static bool operator !=(Token left, Token right) => false;\n"
		+ "\t}\n}\n\n";

	private static IReadOnlyDictionary<string, ReportDiagnostic> Rule { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.UsePatternForNullCheck);

	// A comparison whose == against null tests only for null, with the types it needs, the parameters and the pattern it becomes.
	public static IEnumerable<object[]> NullChecks { get; } =
	[
		["an == of an object", "", "object value", "value == null", "value is null"],
		["a != of an object", "", "object value", "value != null", "value is not null"],
		["null on the left of ==", "", "object value", "null == value", "value is null"],
		["null on the left of !=", "", "object value", "null != value", "value is not null"],
		["a parenthesized operand", "", "object value", "(value) == null", "(value) is null"],
		["a parenthesized check", "", "object value", "(value != null)", "(value is not null)"],
		["a string", "", "string name", "name == null", "name is null"],

		[
			"a sealed record",
			"sealed record Order(int Id);\n\n",
			"Order order",
			"order != null",
			"order is not null",
		],

		["a delegate", "", "Action handler", "handler == null", "handler is null"],
		["a Delegate", "", "Delegate handler", "handler != null", "handler is not null"],

		[
			"a MulticastDelegate",
			"",
			"MulticastDelegate handler",
			"null == handler",
			"handler is null",
		],

		["a nullable int", "", "int? count", "count == null", "count is null"],

		[
			"a nullable struct whose operator lifts",
			Money,
			"Money? price",
			"price == null",
			"price is null",
		],

		["an interface", "", "IDisposable resource", "resource != null", "resource is not null"],

		[
			"a conditional access to a value",
			"",
			"string name",
			"name?.Length == null",
			"name?.Length is null",
		],

		[
			"a conditional access to a string",
			"",
			"Exception error",
			"error?.Message != null",
			"error?.Message is not null",
		],

		["an as cast", "", "object value", "value as string == null", "value as string is null"],

		[
			"an as cast to a nullable value",
			"",
			"object value",
			"value as int? == null",
			"value as int? is null",
		],

		[
			"a check compared again",
			"",
			"object value, bool flag",
			"value == null == flag",
			"value is null == flag",
		],

		[
			"an equality that returns an object",
			Pair,
			"Pair left, Pair right",
			"left == right == null",
			"(left == right) is null",
		],

		[
			"a cast to object of a type with its own operator",
			Token,
			"Token token",
			"(object)token == null",
			"(object)token is null",
		],

		["a null-forgiving operand", "", "object value", "value! != null", "value! is not null"],

		[
			"an operand on the line above",
			"",
			"object value",
			"value\n\t\t== null",
			"value\n\t\tis null",
		],

		[
			"a comment before the operator",
			"",
			"object value",
			"value /* first */ == null",
			"value /* first */ is null",
		],

		["an == that touches both sides", "", "object value", "value==null", "value is null"],
		["an == that touches null", "", "object value", "value ==null", "value is null"],
		["an == that touches the operand", "", "object value", "value== null", "value is null"],
		["a != that touches both sides", "", "object value", "value!=null", "value is not null"],
		["a != that touches null", "", "object value", "value !=null", "value is not null"],
		["a != that touches the operand", "", "object value", "value!= null", "value is not null"],

		[
			"a comment that touches the operator",
			"",
			"object value",
			"value/* first */==null",
			"value/* first */ is null",
		],

		[
			"a comment after the operator",
			"",
			"object value",
			"value==/* first */null",
			"value is /* first */null",
		],

		[
			"an operand on the line above a touching ==",
			"",
			"object value",
			"value\n\t\t==null",
			"value\n\t\tis null",
		],

		[
			"null on the line below a touching ==",
			"",
			"object value",
			"value==\n\t\tnull",
			"value is\n\t\tnull",
		],

		[
			"a touching parenthesized operand",
			"",
			"object value",
			"(value)==null",
			"(value) is null",
		],

		[
			"a touching conditional access",
			"",
			"string name",
			"name?.Length==null",
			"name?.Length is null",
		],

		[
			"a touching equality that returns an object",
			Pair,
			"Pair left, Pair right",
			"left==right==null",
			"(left==right) is null",
		],
	];

	// A comparison whose pattern would not mean the same, or would not compile, with the types it needs and the parameters.
	public static IEnumerable<object[]> OtherComparisons { get; } =
	[
		["a type with its own operator", Token, "Token token", "token == null"],
		["a type with its own operator, null on the left", Token, "Token token", "null != token"],

		[
			"a type that inherits an operator",
			Token + "class Coin : Token { }\n\n",
			"Coin coin",
			"coin == null",
		],

		[
			"a nullable struct with an operator of a nullable",
			NullableOperator,
			"Slot? slot",
			"slot == null",
		],

		["a non-nullable value type", "", "int count", "count == null"],
		["a non-nullable struct whose operator lifts", Money, "Money price", "price != null"],

		[
			"a constant",
			"static class Names\n{\n\tpublic const string Empty = null;\n}\n\n",
			"",
			"Names.Empty == null",
		],

		["two nulls", "", "", "null == null"],

		[
			"a record that defines its own equality",
			RecordWithEquality,
			"Order order",
			"order == null",
		],

		[
			"a comment that the reversed operands would lose",
			"",
			"object value",
			"null /* first */ == value",
		],

		["a comparison with a parenthesized null", "", "object value", "value == (null)"],
	];

	private const string NullableOperator =
		"struct Slot\n{\n"
		+ "\tpublic static bool operator ==(Slot? left, Slot? right) => true;\n"
		+ "\tpublic static bool operator !=(Slot? left, Slot? right) => false;\n"
		+ "\tpublic override bool Equals(object other) => true;\n"
		+ "\tpublic override int GetHashCode() => 0;\n"
		+ "}\n\n";

	private const string RecordWithEquality =
		"sealed record Order(int Id)\n{\n"
		+ "\tpublic bool Equals(Order other) => true;\n"
		+ "\tpublic override int GetHashCode() => Id;\n"
		+ "}\n\n";

	[TestMethod]
	[DynamicData(
		nameof(NullChecks),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ANullCheckBecomesAPattern(
		string name,
		string types,
		string parameters,
		string condition,
		string pattern
	)
	{
		AnalyzerRunResult result = await RunAsync(Member(types, parameters, condition));

		Assert.HasCount(1, result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(Member(types, parameters, pattern), result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(OtherComparisons),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AComparisonThatIsNoPlainNullCheckIsLeftAlone(
		string name,
		string types,
		string parameters,
		string condition
	)
	{
		AnalyzerRunResult result = await RunAsync(Member(types, parameters, condition));
		Assert.IsEmpty(result.Diagnostics, name);
	}

	[TestMethod]
	public async Task AnUnconstrainedTypeParameterBecomesAPattern()
	{
		const string source = """
			class C
			{
				bool M<T>(T item) => item == null;
			}
			""";

		const string fixedSource = """
			class C
			{
				bool M<T>(T item) => item is null;
			}
			""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	[TestMethod]
	public async Task ATypeParameterWhoseBaseClassHasItsOwnOperatorIsLeftAlone()
	{
		string source =
			Token
			+ """
				class C
				{
					bool M<T>(T item)
						where T : Token => item == null;
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AStaticAbstractOperatorOfAConstraintIsLeftAlone()
	{
		const string source = """
			interface IEquatableToken<T>
				where T : IEquatableToken<T>
			{
				static abstract bool operator ==(T left, T right);

				static abstract bool operator !=(T left, T right);
			}

			class C
			{
				bool M<T>(T item)
					where T : class, IEquatableToken<T> => item != null;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AnOperatorInAnotherViewLeavesTheCheckAloneInBothViews()
	{
		const string types = """
			class Token
			{
			#if EXTRA
				public static bool operator ==(Token left, Token right) => true;

				public static bool operator !=(Token left, Token right) => false;
			#endif

				public override bool Equals(object other) => true;

				public override int GetHashCode() => 0;
			}


			""";

		foreach (string view in new[] { string.Empty, "#define EXTRA\n" })
		{
			AnalyzerRunResult result = await RunAsync(
				view + Member(types, "Token token", "token == null")
			);

			Assert.IsEmpty(result.Diagnostics, $"view '{view.Trim()}'");
		}
	}

	[TestMethod]
	public async Task ARecordEqualsInAnotherViewLeavesTheCheckAloneInBothViews()
	{
		const string types = """
			sealed record Order(int Id)
			{
			#if EXTRA
				public bool Equals(Order other) => true;

				public override int GetHashCode() => Id;
			#endif
			}


			""";

		foreach (string view in new[] { string.Empty, "#define EXTRA\n" })
		{
			AnalyzerRunResult result = await RunAsync(
				view + Member(types, "Order order", "order == null")
			);

			Assert.IsEmpty(result.Diagnostics, $"view '{view.Trim()}'");
		}
	}

	// CS8521 forbids other patterns on a pointer, but C# 8 lets it take the null constant.
	[TestMethod]
	public async Task APointerBecomesAPattern()
	{
		const string source = """
			unsafe class C
			{
				bool M(int* pointer) => pointer == null;

				bool N(delegate*<void> pointer) => pointer != null;
			}
			""";

		const string fixedSource = """
			unsafe class C
			{
				bool M(int* pointer) => pointer is null;

				bool N(delegate*<void> pointer) => pointer is not null;
			}
			""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	// The pattern would not compile: CS8370 asks for C# 8 before a pointer takes the null constant.
	[TestMethod]
	public async Task CSharp7KeepsThePointerComparisonAndRewritesTheOther()
	{
		const string source = """
			unsafe class C
			{
				bool M(int* pointer) => pointer == null;

				bool N(object value) => value == null;
			}
			""";

		const string fixedSource = """
			unsafe class C
			{
				bool M(int* pointer) => pointer == null;

				bool N(object value) => value is null;
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7_3);

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The pattern would not compile: CS8511 asks for C# 8 before an open type takes the null constant.
	[TestMethod]
	public async Task CSharp7KeepsTheTypeParameterComparisonAndRewritesTheOther()
	{
		const string source = """
			using System;

			class C
			{
				bool M<T>(T item) => item == null;

				bool N<T>(T item) where T : IDisposable => item == null;

				bool O(object value) => value == null;
			}
			""";

		const string fixedSource = """
			using System;

			class C
			{
				bool M<T>(T item) => item == null;

				bool N<T>(T item) where T : IDisposable => item == null;

				bool O(object value) => value is null;
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7_3);

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The pattern would not compile: CS0037 forbids null for a non-nullable value type.
	[TestMethod]
	public async Task ANonNullableValueTypeIsLeftAloneWhereThePatternWouldNotCompile()
	{
		const string source = """
			class C
			{
				bool M(int count) => count == null;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task ADynamicOperandIsLeftAlone()
	{
		const string source = """
			class C
			{
				bool M(dynamic value) => value == null;
			}
			""";

		Assert.IsEmpty((await ReportAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AnOperandThatDoesNotBindIsLeftAlone()
	{
		const string source = """
			class C
			{
				bool M() => missing == null;
			}
			""";

		Assert.IsEmpty((await ReportAsync(source)).Diagnostics);
	}

	// The pattern would not compile: CS8122 forbids a pattern in an expression tree.
	[TestMethod]
	public async Task ALambdaThatBecomesAnExpressionTreeIsLeftAlone()
	{
		const string source = """
			using System.Linq.Expressions;

			class C
			{
				Expression<Func<Item, bool>> M() => item => item.Name != null;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task ALambdaInsideAnExpressionTreeIsLeftAlone()
	{
		const string source = """
			using System.Linq;
			using System.Linq.Expressions;

			class C
			{
				Expression<Func<Item, bool>> M() => item => item.Tags.Any(tag => tag == null);
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AQueryableFilterIsLeftAlone()
	{
		const string source = """
			using System.Linq;

			class C
			{
				IQueryable<Item> M(IQueryable<Item> items) => items.Where(item => item.Name != null);
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AQueryOverAQueryableIsLeftAlone()
	{
		const string source = """
			using System.Linq;

			class C
			{
				IQueryable<string> M(IQueryable<Item> items) =>
					from item in items
					where item.Name != null
					orderby item.Name == null
					select item.Name;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AQueryableFilterOfAnItemIsLeftAlone()
	{
		const string source = """
			using System.Linq;

			class C
			{
				IQueryable<string> M(IQueryable<string> items) => items.Where(item => item == null);
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	// A join takes its inner sequence as an ordinary argument, so a lambda or a comparison there holds a pattern.
	[TestMethod]
	public async Task TheInnerSequenceOfAJoinOverAQueryableBecomesAPattern()
	{
		const string source = """
			using System.Collections.Generic;
			using System.Linq;

			class C
			{
				IQueryable<string> M(IQueryable<string> items, IEnumerable<string> others) =>
					from item in items
					join other in (others != null ? others : items) on item equals other
					select item;

				IQueryable<string> N(IQueryable<string> items, IEnumerable<string> others) =>
					from item in items
					join other in others.Where(name => name == null) on item equals other
					select item;
			}
			""";

		const string fixedSource = """
			using System.Collections.Generic;
			using System.Linq;

			class C
			{
				IQueryable<string> M(IQueryable<string> items, IEnumerable<string> others) =>
					from item in items
					join other in (others is not null ? others : items) on item equals other
					select item;

				IQueryable<string> N(IQueryable<string> items, IEnumerable<string> others) =>
					from item in items
					join other in others.Where(name => name is null) on item equals other
					select item;
			}
			""";

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheKeysOfAJoinOverAQueryableAreLeftAlone()
	{
		const string source = """
			using System.Collections.Generic;
			using System.Linq;

			class C
			{
				IQueryable<string> M(IQueryable<Item> items, IEnumerable<Item> others) =>
					from item in items
					join other in others on item.Name == null equals other.Name == null
					select item.Name;
			}
			""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task AQueryOverAnEnumerableBecomesAPattern()
	{
		const string source = """
			using System.Linq;

			class C
			{
				IEnumerable<string> M(IEnumerable<Item> items) =>
					from item in items
					where item.Name != null
					select item.Name;
			}
			""";

		const string fixedSource = """
			using System.Linq;

			class C
			{
				IEnumerable<string> M(IEnumerable<Item> items) =>
					from item in items
					where item.Name is not null
					select item.Name;
			}
			""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	[TestMethod]
	[DataRow("Tuple((1, x => x == null))")]
	[DataRow("Plain((x => x == null)!)")]
	[DataRow("Many(x => x == null)")]
	[DataRow("Infer(x => x == null, Array.Empty<Func<Pair, bool>>())")]
	[DataRow("Tree(x => x == null, Array.Empty<Func<Pair, bool>>())")]
	[DataRow("Constrained(x => x == null, Array.Empty<Func<Pair, bool>>())")]
	public async Task AnIndirectLambdaTargetCanChangeTheSelectedOverload(string call)
	{
		using IDisposable preview = RoslynTestHarness.AtLanguageVersion(LanguageVersion.Preview);

		const string types =
			"using System;\n"
			+ Pair
			+ """
				class C
				{
					int Tuple((int, Func<object, bool?>) pair) => 1;
					int Tuple((int, Func<Pair, bool>) pair) => 2;
					int Plain(Func<object, bool?> f) => 1;
					int Plain(Func<Pair, bool> f) => 2;
					int Many(params ReadOnlySpan<Func<object, bool?>> values) => 1;
					int Many(params ReadOnlySpan<Func<Pair, bool>> values) => 2;
					int Infer(Func<object, bool?> f, Func<Pair, bool>[] other) => 1;
					int Infer<T>(T f, T[] other) => 2;
					int Tree(Func<object, bool?> f, Func<Pair, bool>[] other) => 1;
					int Tree<T>(System.Linq.Expressions.Expression<T> f, T[] other) => 2;
					int Constrained(Func<object, bool?> f, Func<Pair, bool>[] other) => 1;
					int Constrained<T>(System.Linq.Expressions.Expression<T> f, T[] other) where T : Delegate => 2;

				""";

		string source =
			types
			+ $$"""
					int Run() => {{call}};
				}
				""";

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	[TestMethod]
	public async Task TypedArgumentsAndSingleOverloadsKeepTheirLambdaInputs()
	{
		using IDisposable preview = RoslynTestHarness.AtLanguageVersion(LanguageVersion.Preview);

		const string types =
			"using System;\n"
			+ Pair
			+ """
				class C
				{
					int Tuple((int, Func<object, bool?>) pair) => 1;
					int Many(params ReadOnlySpan<Func<object, bool?>> values) => 1;
					int Many(params ReadOnlySpan<Func<Pair, bool>> values) => 2;
					int Infer(Func<object, bool?> f, Func<Pair, bool>[] other) => 1;
					int Infer<T>(T f, T[] other) => 2;
					int Tree(Func<object, bool?> f, Func<Pair, bool>[] other) => 1;
					int Tree<T>(System.Linq.Expressions.Expression<T> f, T[] other) => 2;

				""";

		const string source =
			types
			+ """
					int Run() => Tuple((1, x => x == null)) + Many((object x) => x == null)
						+ Infer(((object x) => x == null)!, Array.Empty<Func<Pair, bool>>())
						+ Tree((object x) => x == null, Array.Empty<Func<Pair, bool>>());
				}
				""";

		const string fixedSource =
			types
			+ """
					int Run() => Tuple((1, x => x is null)) + Many((object x) => x is null)
						+ Infer(((object x) => x is null)!, Array.Empty<Func<Pair, bool>>())
						+ Tree((object x) => x is null, Array.Empty<Func<Pair, bool>>());
				}
				""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	[TestMethod]
	public async Task ALambdaThatBecomesADelegateBecomesAPattern()
	{
		const string source = """
			class C
			{
				Func<Item, bool> M() => item => item.Name != null;
			}
			""";

		const string fixedSource = """
			class C
			{
				Func<Item, bool> M() => item => item.Name is not null;
			}
			""";

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	[TestMethod]
	public async Task CSharp8KeepsTheInequalityAndRewritesTheEquality()
	{
		const string source = """
			class C
			{
				bool M(object value) => value == null;

				bool N(object value) => value != null;
			}
			""";

		const string fixedSource = """
			class C
			{
				bool M(object value) => value is null;

				bool N(object value) => value != null;
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp8);

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task CSharp7RewritesTheEquality()
	{
		const string source = """
			class C
			{
				bool M(object value) => value == null;
			}
			""";

		const string fixedSource = """
			class C
			{
				bool M(object value) => value is null;
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7);

		RoslynTestHarness.AssertFixedText(fixedSource, await RunAsync(source));
	}

	[TestMethod]
	public async Task CSharp6KeepsBothComparisons()
	{
		const string source = """
			class C
			{
				bool M(object value) => value == null;

				bool N(object value) => value != null;
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp6);

		Assert.IsEmpty((await RunAsync(source)).Diagnostics);
	}

	// The comparison binds to the reference equality of object ahead of the extension, so it calls no operator.
	[TestMethod]
	public async Task AnExtensionOperatorTheComparisonDoesNotCallLeavesItAPattern()
	{
		RoslynTestHarness.RequireRoslynWithCSharp14();

		AnalyzerRunResult result = await RunAsync(
			Member(ExtensionOperators, "Token token", "token == null")
		);

		RoslynTestHarness.AssertFixedText(
			Member(ExtensionOperators, "Token token", "token is null"),
			result
		);
	}

	[TestMethod]
	[DataRow("x ==\n#if EXTRA\ny\n#else\nnull\n#endif\n")]
	[DataRow("x !=\n#if EXTRA\ny\n#else\nnull\n#endif\n")]
	[DataRow("#if EXTRA\ny\n#else\nnull\n#endif\n == x")]
	[DataRow("#if EXTRA\ntoken\n#else\nx\n#endif\n != null")]
	[DataRow("null ==\n#if EXTRA\ntoken\n#else\nx\n#endif\n")]
	[DataRow("#if EXTRA\nbox.\n#endif\nx == null")]
	public async Task ASplitCheckStaysInBothConfigurations(string expression)
	{
		string source = Member(
			NullCheckViews.Operators + "class Box { public Token x; }\n",
			"object x, object y, Token token, Box box",
			"\n" + expression
		);

		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("partial class Token { }\n#if EXTRA\n", "#endif\n", "Token x")]
	[DataRow(
		"#if EXTRA\nusing Input = Token;\n#else\nusing Input = System.Object;\n#endif\n",
		"",
		"Input x"
	)]
	[DataRow("#if EXTRA\n", "#endif\n", "\n#if EXTRA\nToken\n#else\nobject\n#endif\n x")]
	public async Task AConditionalTypeKeepsTheCheckInBothConfigurations(
		string prefix,
		string suffix,
		string parameter
	)
	{
		string source = Member(prefix + NullCheckViews.Operators + suffix, parameter, "x == null");
		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public void ADisabledPartInAnotherFileAffectsOnlyItsOwnChecksInBothConfigurations()
	{
		const string source = """
			partial class Token { }
			partial class Plain { }
			class C
			{
				bool M(Token token, Plain plain) => token == null || plain == null || token != null;
			}
			""";

		const string other = "#if EXTRA\n" + NullCheckViews.Operators + "#endif\n";

		foreach (bool extra in new[] { false, true })
		{
			SemanticModel model = ConditionalSnippet.Compile(source, extra, other);

			bool[] safe =
			[
				.. model
					.SyntaxTree.GetRoot()
					.DescendantNodes()
					.OfType<BinaryExpressionSyntax>()
					.Where(binary => binary.Right.IsKind(SyntaxKind.NullLiteralExpression))
					.Select(binary =>
						Analyzers.Expressions.NullChecks.IsPlainNullCheck(
							model,
							binary.Left,
							default
						)
					),
			];

			Assert.AreSequenceEqual([false, true, false], safe);
		}
	}

	[TestMethod]
	[DataRow("parameter")]
	[DataRow("field")]
	[DataRow("alias")]
	[DataRow("modifier")]
	[DataRow("name")]
	[DataRow("interface")]
	public async Task AConditionalDeclarationKeepsItsOperatorInBothConfigurations(string shape)
	{
		string source = NullCheckViews.ReadConditionalDeclaration(shape, "x == null");
		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AParameterOutsideTheBranchStillAllowsTheCheckToChange()
	{
		const string parameters = "\n#if EXTRA\nint a,\n#else\nint b,\n#endif\nobject x";

		string source = Member("", parameters, "x == null");
		string fixedSource = Member("", parameters, "x is null");

		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AWholeCheckInOneBranchStillCompilesInBothConfigurations()
	{
		const string parameters = "object x, object y";

		string source = Member(
			"",
			parameters,
			"\n#if EXTRA\nx == null\n#else\nx == null\n#endif\n"
		);

		string fixedSource = Member(
			"",
			parameters,
			"\n#if EXTRA\nx == null\n#else\nx is null\n#endif\n"
		);

		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	private static string Member(string types, string parameters, string condition) =>
		$"{types}class C\n{{\n\tbool M({parameters}) => {condition};\n}}\n";

	private static Task<AnalyzerRunResult> RunAsync(string source) =>
		RoslynTestHarness.RunAsync<UsePatternForNullCheckAnalyzer>(source, Rule);

	private static Task<AnalyzerRunResult> ReportAsync(string source)
	{
		return RoslynTestHarness.ReportAsync(
			source,

			new RunOptions([new UsePatternForNullCheckAnalyzer()])
			{
				DiagnosticOptions = Rule,
				RequireCompiles = false,
			}
		);
	}

	[TestMethod]
	public async Task ABaseRecordKeepsTheCallToDerivedEqualityUnchanged()
	{
		const string source = """
			#if EXTRA
			class Other { }
			#endif
			record Base;
			sealed record Derived : Base
			{
				public bool Equals(Derived other) => true;
				public override int GetHashCode() => 0;
			}
			sealed record Leaf : Base;
			class C
			{
				bool Check(Base x, Leaf y) => x == null || x != null || null == x || y == null;
			}
			""";

		const string fixedSource = """
			#if EXTRA
			class Other { }
			#endif
			record Base;
			sealed record Derived : Base
			{
				public bool Equals(Derived other) => true;
				public override int GetHashCode() => 0;
			}
			sealed record Leaf : Base;
			class C
			{
				bool Check(Base x, Leaf y) => x == null || x != null || x is null || y is null;
			}
			""";

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions([new UsePatternForNullCheckAnalyzer()]) { DiagnosticOptions = Rule }
		);
	}

	[TestMethod]
	[DataRow("Get() =>", "")]
	[DataRow("Field =", "")]
	[DataRow("Property =>", "")]
	[DataRow("Field;", "void Set() => Field =")]
	public async Task AConditionalLambdaTargetCanRequireAnExpressionTree(
		string member,
		string assignment
	)
	{
		string source = $$"""
			using System;
			using System.Linq.Expressions;
			class C
			{
			#if EXTRA
				Expression<Func<object, bool>>
			#else
				Func<object, bool>
			#endif
				{{member}} {{assignment}} x => x == null;
				Func<object, bool> Safe = y => y == null;
			}
			""";

		string fixedSource = source.Replace("y == null", "y is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	public async Task TheReceiverSiblingAndTypeArgumentCanSelectAnExpressionTree()
	{
		const string source = """
			using System;
			using System.Linq.Expressions;
			#if EXTRA
			using Receiver = Second;
			using Width = System.Int32;
			using Target = System.Linq.Expressions.Expression<System.Func<object, bool>>;
			#else
			using Receiver = First;
			using Width = System.Int64;
			using Target = System.Func<object, bool>;
			#endif
			class First { public void M(Func<object, bool> f) { } }
			class Second { public void M(Expression<Func<object, bool>> f) { } }
			class C
			{
				void M(long n, Func<object, bool> f) { }
				void M(int n, Expression<Func<object, bool>> f) { }
				void Use<T>(T f) { }
				T Get<T>() => default;
				void Run(Receiver v, Width width, Action<Target> d, Action<Func<object, bool>> stable)
				{
					v.M(x => x == null);
					M(width, x => x == null);
					Use<Target>(x => x == null);
					M(Get<Width>(), x => x == null);
					d(x => x == null);
					d.Invoke(x => x == null);
					stable(y => y == null);
					M(1L, y => y == null);
				}
			}
			""";

		string fixedSource = source.Replace("y == null", "y is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	public void ASecondFileCanSupplyTheLambdaTargetWithoutDirectivesAtTheCall()
	{
		const string source = """
			partial class C
			{
				void Run()
				{
					Field = x => x == null;
					Use(x => x == null);
					Apply(x => x == null);
					Safe(x => x == null);
				}
			}
			""";

		const string other = """
			#if EXTRA
			using Target = System.Linq.Expressions.Expression<System.Func<object, bool>>;
			#else
			using Target = System.Func<object, bool>;
			#endif
			partial class C
			{
			#if EXTRA
				System.Linq.Expressions.Expression<System.Func<object, bool>>
			#else
				System.Func<object, bool>
			#endif
				Field;
				void Use(
			#if EXTRA
					System.Linq.Expressions.Expression<System.Func<object, bool>>
			#else
					System.Func<object, bool>
			#endif
					f) { }
				void Apply(Target f) { }
				void Safe(System.Func<object, bool> f) { }
			}
			""";

		foreach (bool extra in new[] { false, true })
		{
			SemanticModel model = ConditionalSnippet.Compile(source, extra, other);
			ConditionalImports.ImportsRead = 0;

			bool[] guarded =
			[
				.. model
					.SyntaxTree.GetRoot()
					.DescendantNodes()
					.OfType<BinaryExpressionSyntax>()
					.Select(binary => ExpressionTrees.IsInside(model, binary, default)),
			];

			Assert.AreSequenceEqual([true, true, true, false], guarded);
			Assert.AreEqual(1, ConditionalImports.ImportsRead);
		}
	}

	[TestMethod]
	public void LambdaChecksShareTheScanOfTheirSiblingArguments()
	{
		const string source = """
			class C
			{
				void M(int n, System.Func<object, bool> first, System.Func<object, bool> second) { }
				void Run() => M(
			#pragma warning disable CS0618
					1, x => x == null || x != null, y => y == null);
			}
			""";

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);

		ConditionalCalls.ArgumentsRead = 0;
		ConditionalCalls.DirectivesRead = 0;

		foreach (
			BinaryExpressionSyntax binary in model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
		)
		{
			Assert.IsFalse(ExpressionTrees.IsInside(model, binary, default));
		}

		Assert.AreEqual(3, ConditionalCalls.ArgumentsRead);
		Assert.AreEqual(1, ConditionalCalls.DirectivesRead);
	}

	[TestMethod]
	public async Task ABranchInASiblingOrTypeArgumentCanSelectAnExpressionTree()
	{
		const string source = """
			using System;
			using System.Linq.Expressions;
			class C
			{
				void M(long n, Func<object, bool> f) { }
				void M(int n, Expression<Func<object, bool>> f) { }
				void Use<T>(T f) { }
				void Run()
				{
					M(
			#if EXTRA
						1,
			#else
						1L,
			#endif
						x => x == null);
					Use<
			#if EXTRA
						Expression<Func<object, bool>>
			#else
						Func<object, bool>
			#endif
					>(x => x == null);
			#region Stable
					M(1L, y => y == null);
			#endregion
				}
			}
			""";

		string fixedSource = source.Replace("y == null", "y is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	public async Task ATargetTypedConstructorCanRequireAnExpressionTree()
	{
		const string source = """
			using System;
			using System.Linq.Expressions;
			#if EXTRA
			using Target = Second;
			#else
			using Target = First;
			#endif
			class First { public First(Func<object, bool> f) { } }
			class Second { public Second(Expression<Func<object, bool>> f) { } }
			class C
			{
				void Make(Target value) { }
				Target Create() => new(x => x == null);
				void Run() => Make(new(x => x == null));
				First Safe() => new(y => y == null);
			}
			""";

		string fixedSource = source.Replace("y == null", "y is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	public async Task ACallThatSuppliesAnInferredArgumentCanSelectAnExpressionTree()
	{
		const string source = ConditionalSnippet.InferredArguments;
		string fixedSource = source.Replace("y == null", "y is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	public async Task ComputedValuesCanSelectAnEqualityOperatorInAnotherBuild()
	{
		const string source = NullCheckViews.Computed;

		string fixedSource = source
			.Replace(
				"stable?.Me()?.Read() == null",
				"stable?.Me()?.Read() is null",
				System.StringComparison.Ordinal
			)
			.Replace("await task == null", "await task is null", System.StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		NullCheckViews.AssertSameOperators(source, await RunAsync(source));
	}

	[TestMethod]
	public async Task AConditionalQuerySourceCanRequireExpressionTrees()
	{
		const string source = """
			using System.Collections.Generic;
			using System.Linq;
			class C
			{
				void Run(
			#if EXTRA
					IQueryable<string> items,
			#else
					IEnumerable<string> items,
			#endif
					IEnumerable<string> stable)
				{
					var select = from x in items select x == null;
					var nested = from x in (from y in items select y) select x == null;
					var data = from y in items where y.Length > 0 select y;
					var stored = from x in data select x == null;
					var local = from z in (from y in stable select y) select z == null;
					var direct = from x in
			#if EXTRA
						stable.AsQueryable()
			#else
						stable
			#endif
						select x == null;
					var filter = from x in items where x == null orderby x != null group x by x == null;
					var pair = from x in items from y in stable where y == null select x;
					var keys = from x in items
						join y in stable.Where(z => z == null) on x == null equals y == null
						select x;
					var safe = from z in stable select z == null;
				}
			}
			""";

		string fixedSource = source.Replace("z == null", "z is null", StringComparison.Ordinal);

		var options = new RunOptions([new UsePatternForNullCheckAnalyzer()])
		{
			DiagnosticOptions = Rule,
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);

		foreach (bool extra in new[] { false, true })
			ConditionalSnippet.Compile(fixedSource, extra);
	}

	[TestMethod]
	[DataRow("using Two;", "using One;", "Item")]
	[DataRow("using M = Two;", "using M = One;", "M::Item")]
	[DataRow("using Item = Two.Item;", "using Item = One.Item;", "Item")]
	public void AFactoryReturnTypeCanDependOnImportsFromAnotherFile(
		string alternate,
		string active,
		string item
	)
	{
		const string consumer =
			"class C { bool Run() => Factory.Read() == null || Factory.Fixed() == null; }";

		string factory =
			$"class Factory {{ public static {item} Read() => new {item}(); public static object Fixed() => new object(); }}";

		string types =
			"namespace One { public class Item { } }\nnamespace Two {\n"
			+ NullCheckViews.Operators.Replace("Token", "Item", StringComparison.Ordinal)
			+ "}";

		SyntaxTree tree = CSharpSyntaxTree.ParseText(consumer);

		Compilation shared = CSharpCompilation.Create(
			assemblyName: "Factory",

			syntaxTrees:
			[
				tree,
				CSharpSyntaxTree.ParseText(factory),
				CSharpSyntaxTree.ParseText(types),
			],

			references: RoslynTestHarness.MetadataReferences,
			options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
		);

		foreach (bool conditional in new[] { true, false })
		{
			string imports = conditional
				? $"#if EXTRA\nglobal {alternate}\n#else\nglobal {active}\n#endif"
				: "global " + active;

			Compilation compilation = shared.AddSyntaxTrees(CSharpSyntaxTree.ParseText(imports));

			Assert.IsFalse(
				compilation
					.GetDiagnostics()
					.Any(error => error.Severity == DiagnosticSeverity.Error)
			);

			SemanticModel current = compilation.GetSemanticModel(tree);
			ConditionalImports.ImportsRead = 0;

			bool[] safe =
			[
				.. tree.GetRoot()
					.DescendantNodes()
					.OfType<BinaryExpressionSyntax>()
					.Where(binary => binary.Right.IsKind(SyntaxKind.NullLiteralExpression))
					.Select(binary =>
						Analyzers.Expressions.NullChecks.IsPlainNullCheck(
							current,
							binary.Left,
							default
						)
					),
			];

			Assert.AreSequenceEqual([!conditional, true], safe);
			Assert.AreEqual(conditional ? 1 : 0, ConditionalImports.ImportsRead);
		}
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("global ")]
	public async Task ADisabledAliasCanReplaceAnImportedType(string prefix)
	{
		string source =
			$"#if EXTRA\n{prefix}using Token = Two.Token;\n#endif\nusing One;\n"
			+ "namespace One { public class Token { } }\nnamespace Two {\n"
			+ NullCheckViews.Operators
			+ """
				}
				class C
				{
					Token Read() => new Token();
					bool Run(One.Token stable) => Read() == null || stable == null;
				}
				""";

		string fixedSource = source.Replace(
			"stable == null",
			"stable is null",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RunAsync(source);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);
	}

	[TestMethod]
	[DataRow("using Two;")]
	[DataRow("using static Types;")]
	public async Task AnInnerImportCanHideAnOuterType(string directive)
	{
		string source =
			"using One;\nnamespace Inner {\n#if EXTRA\n"
			+ directive
			+ "\n#endif\n"
			+ """
				class Factory
				{
					Token Read() => new Token();
					bool Run(One.Token stable) => Read() == null || stable == null;
				}
				}
				namespace One { public class Token { } }
				"""
			+ (directive == "using Two;" ? "\nnamespace Two {\n" : "\npublic class Types {\n")
			+ NullCheckViews.Operators.Replace(
				"partial class",
				"public partial class",
				StringComparison.Ordinal
			)
			+ "}";

		string fixedSource = source.Replace(
			"stable == null",
			"stable is null",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RunAsync(source);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);
	}

	[TestMethod]
	public async Task AnImportCanSelectAnExtensionWithADifferentReturnType()
	{
		string source =
			"""
				#if EXTRA
				using Two;
				#else
				using One;
				#endif
				namespace One { static class Api { public static object Read(this object o) => new object(); } }
				namespace Two { static class Api { public static Token Read(this object o) => new Token(); } }
				static class Common { public static object Stable(this object o) => new object(); }
				class C
				{
					bool Run(object o) => o.Read() == null || One.Api.Read(o) == null || o.Stable() == null;
				}

				""" + NullCheckViews.Operators;

		string fixedSource = source
			.Replace("One.Api.Read(o) == null", "One.Api.Read(o) is null", StringComparison.Ordinal)
			.Replace("o.Stable() == null", "o.Stable() is null", StringComparison.Ordinal);

		AnalyzerRunResult result = await RunAsync(source);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);
		ConditionalImports.ExtensionScopesRead = 0;

		foreach (
			InvocationExpressionSyntax call in model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<InvocationExpressionSyntax>()
		)
		{
			Assert.AreEqual(
				call.ToString() == "o.Read()",
				ConditionalTypes.HasConditionalSource(model, call, default)
			);
		}

		Assert.AreEqual(2, ConditionalImports.ExtensionScopesRead);
	}

	[TestMethod]
	public void EachParenthesizedConditionalReceiverIsVisitedOnce()
	{
		const int length = 16;
		string receiver = "p";

		for (int index = 0; index < length; index++)
			receiver = $"({receiver}?.Next)";

		string source =
			$"#nullable disable\nclass Link {{ Link Next => this; bool Run(Link p) => {receiver} == null; }}";

		SemanticModel model = ConditionalSnippet.Compile(source, extra: false);

		BinaryExpressionSyntax check = model
			.SyntaxTree.GetRoot()
			.DescendantNodes()
			.OfType<BinaryExpressionSyntax>()
			.Single();

		ConditionalTypes.AccessesRead = 0;

		Assert.IsFalse(ConditionalTypes.HasConditionalSource(model, check.Left, default));
		Assert.AreEqual(length, ConditionalTypes.AccessesRead);
	}

	[TestMethod]
	[DataRow(".", "#else\nusing ScopeAlias.One;\n")]
	[DataRow(".", "")]
	[DataRow("::", "")]
	public async Task AConditionalImportCanStartWithAnOuterAlias(string separator, string fallback)
	{
		string source =
			"using ScopeAlias = Other;\nusing Other.One;\nnamespace Inner {\n#if EXTRA\n"
			+ $"using ScopeAlias{separator}Two;\n{fallback}#endif\n"
			+ """
				class C
				{
					Token Read() => new Token();
					bool Run(Other.One.Token stable) => Read() == null || stable == null;
				}
				}
				namespace Other.One { public class Token { } }
				namespace Other.Two {

				"""
			+ NullCheckViews.Operators
			+ "}";

		string fixedSource = source.Replace(
			"stable == null",
			"stable is null",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RunAsync(source);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);
	}

	[TestMethod]
	public async Task AStaticImportCanSupplyAMethodOrProperty()
	{
		string source =
			"""
				#if EXTRA
				using static Two.Api;
				#else
				using static One.Api;
				#endif
				namespace One
				{
					static class Api
					{
						public static object ReadToken() => new object();
						public static object TokenValue => new object();
					}
				}
				namespace Two
				{
					static class Api
					{
						public static Token ReadToken() => new Token();
						public static Token TokenValue => new Token();
					}
				}
				class C
				{
					bool Run() => ReadToken() == null || TokenValue == null ||
						One.Api.ReadToken() == null || One.Api.TokenValue == null;
				}

				""" + NullCheckViews.Operators;

		string fixedSource = source
			.Replace(
				"One.Api.ReadToken() == null",
				"One.Api.ReadToken() is null",
				StringComparison.Ordinal
			)
			.Replace(
				"One.Api.TokenValue == null",
				"One.Api.TokenValue is null",
				StringComparison.Ordinal
			);

		AnalyzerRunResult result = await RunAsync(source);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);
	}

	[TestMethod]
	public async Task AnImportedAwaiterCanChangeTheTypeOfAnAwaitedResult()
	{
		string source =
			"""
				using System.Runtime.CompilerServices;
				using System.Threading.Tasks;
				#if EXTRA
				using Two;
				#else
				using One;
				#endif
				class AwaitableInput { }
				namespace One
				{
					static class Api
					{
						public static TaskAwaiter<object> GetAwaiter(this AwaitableInput item) => Task.FromResult(new object()).GetAwaiter();
					}
				}
				namespace Two
				{
					static class Api
					{
						public static TaskAwaiter<Token> GetAwaiter(this AwaitableInput item) => Task.FromResult(new Token()).GetAwaiter();
					}
				}
				class C
				{
					async Task<bool> Run(Task<object> stable) => await new AwaitableInput() == null || await stable == null;
				}

				""" + NullCheckViews.Operators;

		string fixedSource = source.Replace(
			"stable == null",
			"stable is null",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RunAsync(source);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
		NullCheckViews.AssertSameOperators(source, result);
	}

	[TestMethod]
	public void ADisabledImportCanUseAGlobalAliasFromAnotherFile()
	{
		const string source = """
			using One;
			namespace Inner
			{
			#if EXTRA
				using ScopeAlias::Two;
			#endif
				class C { bool Run(Token token) => token == null; }
			}
			namespace One { public class Token { } }
			""";

		const string other =
			"global using ScopeAlias = Other;\nnamespace Other.Two {\n"
			+ NullCheckViews.Operators
			+ "}";

		foreach (bool extra in new[] { false, true })
		{
			SemanticModel model = ConditionalSnippet.Compile(source, extra, other);

			BinaryExpressionSyntax check = model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
				.Single();

			Assert.IsFalse(
				Analyzers.Expressions.NullChecks.IsPlainNullCheck(model, check.Left, default)
			);
		}
	}

	[TestMethod]
	[DataRow("Other", "Alias.Two", "Other", "Inner.Alias.Two")]
	[DataRow("Other", "Alias.Two", "Inner.Other.Two", "Other.Two")]
	[DataRow("Other", "Alias::Two", "Inner.Other.Two", "Other.Two")]
	[DataRow("Other.Two", "Alias", "Unrelated", "Other.Two")]
	[DataRow("ScopeRoot::Two", "Alias.Sub", "Unrelated", "Two.Sub")]
	[DataRow("ScopeRoot::Two", "Alias", "Unrelated", "Two")]
	public async Task ADisabledImportCanUseANearerNamespaceOrAnOuterAlias(
		string target,
		string import,
		string empty,
		string provider
	)
	{
		string source =
			$$"""
				using One;
				using ScopeRoot = Outer;
				namespace Outer
				{
					using Alias = {{target}};
					namespace Inner
					{
				#if EXTRA
						using {{import}};
				#endif
						class C
						{
							Token Read() => new Token();
							bool Run(One.Token stable) => Read() == null || stable == null;
						}
					}
				}
				namespace One { public class Token { } }
				namespace Outer.{{empty}} { }
				namespace Outer.{{provider}} {

				"""
			+ NullCheckViews.Operators
			+ "}";

		string fixedSource = source.Replace(
			"stable == null",
			"stable is null",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RunAsync(source);

		NullCheckViews.AssertSameOperators(source, result);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("ScopeRoot::Two", "Alias.Sub", "Other.Two.Sub", "Unrelated")]
	[DataRow("ScopeRoot.Two", "Alias.Sub", "Other.Two.Sub", "ScopeRoot.Two.Sub")]
	[DataRow("ScopeRoot.Two", "Alias", "Other.Two", "ScopeRoot.Two")]
	[DataRow("ScopeRoot.Two", "Alias", "Outer.Middle.ScopeRoot.Two", "Other.Two")]
	public void AFactoryInAnotherFileCanImportThroughTwoAliases(
		string target,
		string import,
		string provider,
		string empty
	)
	{
		const string source =
			"class C { bool Run() => Outer.Middle.Inner.Factory.Read() == null; }";

		string factory =
			$$"""
				using One;
				namespace Outer
				{
					using ScopeRoot = Other;
					namespace Middle
					{
						using Alias = {{target}};
						namespace Inner
						{
				#if EXTRA
							using {{import}};
				#endif
							static class Factory { public static Token Read() => new Token(); }
						}
					}
				}
				namespace One { public class Token { } }
				namespace {{empty}} { }
				namespace {{provider}} {

				"""
			+ NullCheckViews.Operators
			+ "}";

		foreach (bool extra in new[] { false, true })
		{
			SemanticModel model = ConditionalSnippet.Compile(source, extra, factory);

			BinaryExpressionSyntax check = model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
				.Single();

			Assert.IsFalse(
				Analyzers.Expressions.NullChecks.IsPlainNullCheck(model, check.Left, default)
			);
		}
	}
}
