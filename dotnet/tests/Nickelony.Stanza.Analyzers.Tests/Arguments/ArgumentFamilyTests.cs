using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Arguments;
using Nickelony.Stanza.Analyzers.Bodies;

using static Nickelony.Stanza.Analyzers.Tests.Bodies.BodyFamilyFixtures;

namespace Nickelony.Stanza.Analyzers.Tests.Arguments;

[TestClass]
public sealed class ArgumentFamilyTests
{
	private const string ConditionalParameter = """
		class Sample
		{
			void Outer(
		#if A
				System.Func<Second, int> f
		#else
				System.Func<First, int> f
		#endif
			) { }

			void Run() => Outer(x => x.Move(1, true));
		}
		""";

	private const string ConditionalMethod = """
		class Sample
		{
		#if A
			void Outer(System.Func<Second, int> f) { }
		#else
			void Outer(System.Func<First, int> f) { }
		#endif
			void Run() => Outer(x => x.Move(1, true));
		}
		""";

	private const string ConditionalShadow = """
		class Sample
		{
			void Move(int n, bool enabled) { }
			void Run()
			{
		#if A
				void Move(int n, bool cached) { }
		#endif
				Move(1, true);
			}
		}
		""";

	private const string ConditionalTarget = """
		class Sample
		{
			void Run()
			{
		#if A
				Second
		#else
				First
		#endif
				item = new(1, true);
			}
		}
		""";

	private const string ReceiverType = "\n#if A\nSecond\n#else\nFirst\n#endif\n";

	public static IEnumerable<object[]> ConditionalCallCases()
	{
		string[] samples =
		[
			ConditionalParameter,
			"class Sample { int Run(V v) => v.Move(1, true); }",
			"class Sample { int? Run(V v) => v?.Move(1, true); }",
			"class Sample { V Run() => new(1, true); }",
			"class Sample { V Run() => new V(1, true); }",
			"class Sample { void Make(V v) { } void Run() => Make(new(1, true)); }",
			"class Sample { void Run() { System.Func<V, int> f = v => v.Move(1, true); } }",
			"class Sample { void Run(System.Func<V, int> f) { } void M() => Run(v => v.Move(1, true)); }",
			ConditionalMethod,
			ConditionalShadow,
			ConditionalTarget,
			"class Sample { " + ReceiverType + "Run() => new(1, true); }",
			"class Sample { void Run() {" + ReceiverType + " v; v = new(1, true); } }",
			"class Sample { void Run() {" + ReceiverType + " v = null; v.Move(1, true); } }",
			"class Sample { void Run() {" + ReceiverType + " v = null; v?.Move(1, true); } }",

			"class Sample { void Make("
				+ ReceiverType
				+ "v) { } void Run() => Make(new(1, true)); }",

			"class Sample { void Run() { System.Func<"
				+ ReceiverType
				+ ", int> f = x => x.Move(1, true); } }",

			"class Sample { "
				+ ReceiverType
				+ " Get() => null; int Run() => Get().Move(1, true); }",

			"class Sample { void Make(First v) { } void Run() {\n#if A\nvoid Make(Second v) { }\n#endif\nMake(new(1, true)); } }",

			.. new[]
			{
				"c?.Move(1, true)",
				"c?.Outer(x => x.Move(1, true))",
				"c + (x => x.Move(1, true))",
				"(x => x.Move(1, true)) + c",
				"c[1, true]",
				"c[x => x.Move(1, true)]",
				"c?[x => x.Move(1, true)]",
				"c.Make(new(1, true))",
				"c?.Make(new(1, true))",
			}.Select(static expression =>
				"class Sample { int? Run(" + ReceiverType + " c) => " + expression + "; }"
			),
		];

		foreach (string sample in samples)
		{
			yield return [sample, false, false];
			yield return [sample, false, true];
			yield return [sample, true, false];
			yield return [sample, true, true];
		}
	}

	private static string BuildReceiver(string type, string parameter)
	{
		return $$"""
			class {{type}}(int n, bool {{parameter}})
			{
				public int Move(int n, bool {{parameter}}) => n;
				public int Outer(System.Func<{{type}}, int> f) => 1;
				public int Make({{type}} value) => 1;
				public int this[int n, bool {{parameter}}] => n;
				public int this[System.Func<{{type}}, int> f] => 1;
				public static int operator +({{type}} c, System.Func<{{type}}, int> f) => 1;
				public static int operator +(System.Func<{{type}}, int> f, {{type}} c) => 1;
			}

			""";
	}

	[TestMethod]
	[DynamicData(nameof(ConditionalCallCases))]
	public async Task AConditionalDeclarationCanChangeTheParameterOfACall(
		string sample,
		bool literalsOnly,
		bool alternate
	)
	{
		string fixedSource =
			(alternate ? "#define A\n" : string.Empty)
			+ (
				sample.Contains('V')
					? "#if A\nusing V = Second;\n#else\nusing V = First;\n#endif\n"
					: string.Empty
			)
			+ BuildReceiver("First", "enabled")
			+ BuildReceiver("Second", "cached")
			+ sample;

		var options = new RunOptions([
			new NameArgumentsOfCallAnalyzer(),
			new NameLiteralArgumentsOfCallAnalyzer(),
		])
		{
			DiagnosticOptions = TestRuleSets.Only(
				literalsOnly
					? DiagnosticDescriptors.NameLiteralArgumentsOfCall
					: DiagnosticDescriptors.NameArgumentsOfCall
			),

			AnalyzerConfigOptions = ArgumentFamilyFixtures.Config(minArguments: 2),
		};

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(fixedSource, options);

		ArgumentFamilyFixtures.AssertBindingsKept(fixedSource, result.FixedText);
		Assert.IsEmpty(result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("M(1, true, 2, 3)", "new Other().")]
	[DataRow("M(1, true)", "new Other().")]
	[DataRow("N(1, enabled: enabled)", "new Other().")]
	[DataRow("M(1, true)", "new Other()?. /* receiver */\n#region Details\n// message\n#endregion")]
	[DataRow("M(1, true)", "#if A\nnew Other().\n#endif")]
	[DataRow("M(1, true)", "new Other().\n#if B\nM(1, true);\n#endif")]
	[DataRow("M(1, true)", "#if A\nnew Other().\n#else\nM(1, true);\n#endif")]
	[DataRow("M(1, true, 2, 3)", "new Other().\n#if B\nM(1, true);\n#endif")]
	[DataRow("N(1, enabled: enabled)", "#if A\nnew Other().\n#else\nN(1, enabled);\n#endif")]
	public async Task ADisabledReceiverCanChangeTheParameterInAnotherView(
		string call,
		string receiver
	)
	{
		string source = $$"""
			class Other
			{
				public void M(int n, bool cached, int x, int y) { }
				public void M(int n, bool cached) { }
				public void N(int n, decimal enabled) { }
				public void N(int n, double cached) { }
			}

			class Sample
			{
				void M(int n, bool enabled, int x, int y) { }
				void M(int n, bool enabled) { }
				void N(int n, uint enabled) { }

				void Run(uint enabled)
				{
			#if A
					{{receiver}}
			#endif
					// The receiver is optional.
			#region Call
					{{call}};
			#endregion
				}
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.NameArgumentsOfCall,
			DiagnosticDescriptors.NameLiteralArgumentsOfCall,
			DiagnosticDescriptors.RemoveRedundantArgumentName
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(source, rules);

		AnalyzerRunResult other = await RoslynTestHarness.RunFixAllAsync(
			"#define A\n" + result.FixedText,
			rules
		);

		Assert.IsEmpty(result.Diagnostics);
		Assert.IsEmpty(other.Diagnostics);
	}

	[TestMethod]
	[DataRow("#if A\nnew Other().M(1, true);\n#else", "\n#endif")]
	[DataRow("#if A\nnew Other().M(1, true);\n#endif", "")]
	[DataRow("#if A\n#if B\nnew Other().\n#endif\nM(1, true);\n#else", "\n#endif")]
	[DataRow("#if A\n// A comment ending in a dot.\n#endif", "")]
	[DataRow("#if A\nvoid Other(int n, bool cached) { }\n#endif", "")]
	[DataRow("#if A\n#if B\nnew Other().M(1, true);\n#else\nM(1, true);\n#endif\n#endif", "")]
	[DataRow("#if A\nnew Other().M(1, true);\n#region Next\nM(1, true);\n#endregion\n#endif", "")]
	public async Task AWholeDisabledStatementLeavesTheNextCallIndependent(
		string before,
		string after
	)
	{
		string source = $$"""
			class Other { public void M(int n, bool cached) { } }
			class Sample
			{
				void M(int n, bool enabled) { }
				void Run()
				{
			{{before}}
					M(2, true);{{after}}
				}
			}
			""";

		string fixedSource = source.Replace(
			"M(2, true)",
			"M(2, enabled: true)",
			StringComparison.Ordinal
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.NameArgumentsOfCall,
				DiagnosticDescriptors.NameLiteralArgumentsOfCall
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public void AdjacentDisabledStatementsCostOneVisitPerLeadingDirective()
	{
		const int count = 4096;
		string statements = string.Concat(Enumerable.Repeat("#if A\nM(1, true);\n#endif\n", count));

		string source = $$"""
			class Sample
			{
				void M(int n, bool enabled) { }
				void Run()
				{
					{{statements}}
					M(2, true);
				}
			}
			""";

		ArgumentListSyntax list = CSharpSyntaxTree
			.ParseText(source)
			.GetRoot()
			.DescendantNodes()
			.OfType<InvocationExpressionSyntax>()
			.Single()
			.ArgumentList;

		ConditionalCalls.DirectivesRead = 0;

		Assert.IsFalse(
			ConditionalCalls.HasConditionalDirectiveInCall(list, CancellationToken.None)
		);

		Assert.AreEqual(count * 2, ConditionalCalls.DirectivesRead);
	}

	[TestMethod]
	public void CallsInOneLambdaShareTheScanOfItsConditionalDirectives()
	{
		const int count = 512;

		string statements = string.Concat(
			Enumerable.Repeat("#pragma warning disable CS0618\nCall(1, true);\n", count)
		);

		string source = $$"""
			static class Sample
			{
				static void Call(int i, bool enabled) { }
				static void Outer(System.Action body) { }
				static void Run() => Outer(() => {
					{{statements}}
			#if DEBUG
					Call(2, false);
			#endif
				});
			}
			""";

		SyntaxTree tree = CSharpSyntaxTree.ParseText(source);

		ArgumentListSyntax list = tree.GetRoot()
			.DescendantNodes()
			.OfType<ArgumentListSyntax>()
			.First();

		ConditionalCalls.DirectivesRead = 0;

		for (int index = 0; index < count; index++)
		{
			Assert.IsTrue(
				ConditionalCalls.HasConditionalDirectiveInCall(list, CancellationToken.None)
			);
		}

		Assert.AreEqual(count + 1, ConditionalCalls.DirectivesRead);
	}

	[TestMethod]
	public void ASharedLambdaIsReboundOnceForTheWholeBatch()
	{
		const int count = 512;
		string statements = string.Concat(Enumerable.Repeat("Call(i: i);\n", count));

		string source = $$"""
			static class Sample
			{
				static void Call(int i) { }
				static void Outer(System.Action body) { }
				static void Run(int i) => Outer(() => { {{statements}} });
			}
			""";

		SyntaxTree tree = CSharpSyntaxTree.ParseText(source);
		SyntaxNode root = tree.GetRoot();

		var compilation = CSharpCompilation.Create(
			"Calls",
			[tree],
			RoslynTestHarness.MetadataReferences
		);

		SemanticModel model = compilation.GetSemanticModel(tree);

		ImmutableArray<TextChange> changes =
		[
			.. root.DescendantNodes()
				.OfType<NameColonSyntax>()
				.Select(static name => new TextChange(name.Span, string.Empty)),
		];

		long before = GC.GetAllocatedBytesForCurrentThread();

		List<ArgumentBatch> groups = ArgumentBatch.FindSharedCalls(
			root,
			changes,
			CancellationToken.None
		);

		ImmutableArray<TextChange> accepted = ArgumentBatch.CollectSafeEdits(
			groups,
			changes,
			semanticModel: model,
			cancellationToken: CancellationToken.None
		);

		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

		Assert.HasCount(1, groups);
		Assert.HasCount(count, accepted);

		Assert.IsLessThan(
			100_000L * count,
			allocated,
			$"The batch allocated {allocated / count:N0} bytes per call."
		);
	}

	[TestMethod]
	[DataRow(false, "")]
	[DataRow(false, "#define A\n")]
	[DataRow(true, "")]
	[DataRow(true, "#define A\n")]
	public async Task AConditionalOverloadKeepsTheLiteralPositionalInBothViews(
		bool literalsOnly,
		string view
	)
	{
		const string source = """
			static class Sample
			{
				static void M(int n, bool enabled) { }
				static void M(string s, bool cached) { }

				static void Run()
				{
					M((
			#if A
						"s"
			#else
						1
			#endif
					), true);
				}
			}
			""";

		string fixedSource = view + source;

		var options = new RunOptions([
			new NameArgumentsOfCallAnalyzer(),
			new NameLiteralArgumentsOfCallAnalyzer(),
		])
		{
			DiagnosticOptions = TestRuleSets.Only(
				literalsOnly
					? DiagnosticDescriptors.NameLiteralArgumentsOfCall
					: DiagnosticDescriptors.NameArgumentsOfCall
			),

			AnalyzerConfigOptions = ArgumentFamilyFixtures.Config(minArguments: 2),
		};

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(fixedSource, options);

		string otherView =
			view.Length == 0 ? "#define A\n" + result.FixedText : result.FixedText[view.Length..];

		AnalyzerRunResult other = await RoslynTestHarness.ReportAsync(otherView, options);

		Assert.IsEmpty(other.Diagnostics);
		Assert.IsEmpty(result.Diagnostics);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task NamingTheArgumentsOfACallCanWidenABodyPastTheWidth()
	{
		const string source = """
			class C
			{
				static int Draw(int width, int height, bool smooth, int depth) { return width; }

				static int M() => Draw(640, 480, true, 3);
			}
			""";

		AnalyzerRunResult before =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(70)
			);

		Assert.IsEmpty(before.Diagnostics, "The body fits before the arguments are named.");

		AnalyzerRunResult named = await RoslynTestHarness.RunAsync<NameArgumentsOfCallAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.NameArgumentsOfCall),
			analyzerConfigOptions: Width(70)
		);

		AnalyzerRunResult after =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				named.FixedText,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(70)
			);

		const string fixedSource = """
			class C
			{
				static int Draw(int width, int height, bool smooth, int depth) { return width; }

				static int M() =>
					Draw(width: 640, height: 480, smooth: true, depth: 3);
			}
			""";

		Assert.HasCount(1, after.Diagnostics, "The named arguments leave work for the arrow rule.");
		RoslynTestHarness.AssertFixedText(fixedSource, after);
	}

	// A wider scope rebinds the calls beside each call, which makes the work quadratic.
	private const string CallsBesideEachOther = """
		record Q(int A, int B, int C, int D);

		class Data
		{
			static readonly int Total = Mix(1, 2, 3, 4);

			static readonly Q[] Items = [new Q(1, 2, 3, 4), new(5, 6, 7, 8)];

			static Q[] Arrow => [new Q(1, 2, 3, 4), new(5, 6, 7, 8)];

			static void Run()
			{
				Q[] items = [new Q(1, 2, 3, 4), new(5, 6, 7, 8)];
			}

			static void Alone()
			{
				Mix(1, 2, 3, 4);
			}

			static int Mix(int a, int b, int c, int d) => a;
		}
		""";

	// An `if` holds every `else if` below it, so speculating the statement rebinds the rest of the chain for each call.
	private const string CallsAfterAConditionalAccess = """
		using System.Linq;

		class Data
		{
			static int Run(string s, int[] values)
			{
				if (s?.StartsWith("a") == true)
					return 1;
				else if (s?.StartsWith("b") == true)
					return 2;

				var mixed = (from value in values select Mix(value, 1), Other(1, 2));
				return mixed.Item2;
			}

			static int Mix(int a, int b) => a;

			static int Other(int a, int b) => b;
		}
		""";

	[TestMethod]
	[DataRow(CallsBesideEachOther, DisplayName = "calls beside each other")]
	[DataRow(CallsAfterAConditionalAccess, DisplayName = "calls after a conditional access")]
	public void EachCallIsSpeculatedWithoutTheCallsAroundIt(string source)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

		foreach (SyntaxNode call in root.DescendantNodes().Where(IsCall))
		{
			SyntaxNode scope = ArgumentSpeculation.FindSpeculationScope(call)!;

			// A call that binds alone is its own scope.
			// One that a query or a `?.` gives its meaning takes the clause or access around it, with no other call in it.
			if (!IsBoundByItsSurroundings(call))
			{
				Assert.AreSame(call, scope, call.ToString());
				continue;
			}

			Assert.AreSame(
				call,
				Assert.ContainsSingle(IsCall, scope.DescendantNodesAndSelf()),
				call.ToString()
			);
		}
	}

	[TestMethod]
	public void ABlockLambdaKeepsItsStatementScopeUnlessAnInitializerHoldsIt()
	{
		SyntaxNode root = CSharpSyntaxTree
			.ParseText(
				"""
				using System;

				class Data
				{
					static readonly Func<Data?, int?> s_field = d => { return d?.Mix(1, 2); };

					Data(Func<Data?, int?> f) { }

					Data() : this(d => { return d?.Mix(3, 4); }) { }

					Func<Data?, int?> Arrow => d => { return d?.Mix(5, 6); };

					event Func<Data?, int?> Changed = d => { return d?.Mix(7, 8); };

					int Mix(int a, int b) => a;
				}

				class Holder(Func<Data?, int?> f) : Data(d => { return d?.Mix(9, 10); });
				"""
			)
			.GetRoot();

		SyntaxNode[] scopes =
		[
			.. root.DescendantNodes()
				.OfType<InvocationExpressionSyntax>()
				.Select(static call => ArgumentSpeculation.FindSpeculationScope(call)!),
		];

		// Only a field or property initializer cannot speculate a lambda's statement, so only it costs the whole clause.
		Assert.IsInstanceOfType<EqualsValueClauseSyntax>(scopes[0]);
		Assert.IsInstanceOfType<ConditionalAccessExpressionSyntax>(scopes[1]);
		Assert.IsInstanceOfType<ConditionalAccessExpressionSyntax>(scopes[2]);
		Assert.IsInstanceOfType<EqualsValueClauseSyntax>(scopes[3]);
		Assert.IsInstanceOfType<ConditionalAccessExpressionSyntax>(scopes[4]);
	}

	[TestMethod]
	public void ACallInALambdaIsSpeculatedWithoutTheStatementsBesideIt()
	{
		string statements = string.Concat(
			Enumerable.Range(0, 50).Select(static i => $"Foo({i}, 2, 3, 4);\n")
		);

		string source = $$"""
			using System;

			class Data
			{
				static void Foo(int a, int b, int c, int d) { }

				static void Run(Action a) { }

				static void M()
				{
					Run(() =>
					{
						{{statements}}
					});
				}
			}
			""";

		ArgumentSpeculation.Speculation speculation = Speculate(source, callIndex: 25);

		// The speculation keeps the outer call and the checked call, and none of the 49 calls beside it.
		Assert.HasCount(
			2,
			speculation.Edited.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
		);
	}

	// The cut facts of a block are read once, so the speculations of its calls cost the block's size and not its square.
	[TestMethod]
	public void TheCallsOfALargeLambdaAreSpeculatedInWorkLinearInTheBlock()
	{
		const int calls = 800;

		string statements = string.Concat(
			Enumerable
				.Range(0, calls)
				.Select(static i => $"Foo({i}, 2, 3, 4);\nBar(Foo({i}, 2, 3, 4));\n")
		);

		string source = $$"""
			using System;

			class Data
			{
				static int Foo(int a, int b, int c, int d) { return a; }

				static void Bar(int a) { }

				static void Run(Action a) { }

				static void M()
				{
					Run(() =>
					{
						{{statements}}
					});
				}
			}
			""";

		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

		InvocationExpressionSyntax[] inside =
		[
			.. root.DescendantNodes()
				.OfType<InvocationExpressionSyntax>()
				.Where(static call =>
					call.Expression is IdentifierNameSyntax { Identifier.Text: "Foo" }
				),
		];

		long allocated = 0;

		foreach (InvocationExpressionSyntax call in inside)
		{
			List<(ArgumentSyntax Argument, string Name)> arguments =
			[
				.. call.ArgumentList.Arguments.Select(static argument => (argument, "a")),
			];

			long before = GC.GetAllocatedBytesForCurrentThread();

			ArgumentSpeculation.BuildSpeculation(call, arguments, namesThem: true);

			allocated += GC.GetAllocatedBytesForCurrentThread() - before;
		}

		// The bytes a speculation allocates stand for the work it does, and unlike its time they do not depend on the machine.
		Assert.IsLessThan(
			inside.Length * 64L * 1024,
			allocated,
			$"{inside.Length} speculations allocated {allocated / inside.Length:N0} bytes each."
		);
	}

	// The other branch of a guard is asked whether it exits once per call, so reading it again each time would cost its size per call.
	[TestMethod]
	[DoNotParallelize]
	public void TheBranchBesideTheCallsOfALambdaIsReadForExitsOnce()
	{
		const int calls = 200;

		string elseCalls = string.Concat(
			Enumerable.Range(0, calls).Select(static i => $"Foo({i}, 2, 3, 4);\n")
		);

		string thenCalls = string.Concat(
			Enumerable.Range(0, calls * 16).Select(static i => $"Foo({i}, 2, 3, 4);\n")
		);

		string source = $$"""
			using System;

			class Data
			{
				static int Foo(int a, int b, int c, int d) { return a; }

				static void Run(Action a) { }

				static void M(bool flag)
				{
					Run(() =>
					{
						if (flag)
						{
							{{thenCalls}}
						}
						else
						{
							{{elseCalls}}
						}
					});
				}
			}
			""";

		// A walk allocates next to nothing, so time stands for its work: it takes about 50 ms with the branch read once and over 1.5 s with each call reading it.
		LinearCost.AssertWalkEndsWithin(
			milliseconds: 600,
			source,

			static root =>
			{
				InvocationExpressionSyntax[] inside =
				[
					.. root.DescendantNodes()
						.OfType<IfStatementSyntax>()
						.Single()
						.Else!.DescendantNodes()
						.OfType<InvocationExpressionSyntax>(),
				];

				foreach (InvocationExpressionSyntax call in inside)
				{
					List<(ArgumentSyntax Argument, string Name)> arguments =
					[
						.. call.ArgumentList.Arguments.Select(static argument => (argument, "a")),
					];

					ArgumentSpeculation.BuildSpeculation(call, arguments, namesThem: true);
				}
			}
		);
	}

	[TestMethod]
	public void ALambdaKeepsTheReturnsBesideTheCallInItsSpeculation()
	{
		const string source = """
			using System;

			class Data
			{
				static void Foo(int a, int b, int c, int d) { }

				static void Run(Func<int> f) { }

				static void M(bool flag)
				{
					Run(() =>
					{
						Foo(1, 2, 3, 4);
						Foo(5, 6, 7, 8);
						if (flag)
							return 1;
						Foo(9, 10, 11, 12);
						return 2;
					});
				}
			}
			""";

		ArgumentSpeculation.Speculation speculation = Speculate(source, callIndex: 2);

		Assert.HasCount(
			2,
			speculation.Edited.DescendantNodesAndSelf().OfType<ReturnStatementSyntax>()
		);

		Assert.HasCount(
			2,
			speculation.Edited.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
		);
	}

	private static ArgumentSpeculation.Speculation Speculate(string source, int callIndex)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

		InvocationExpressionSyntax call = root.DescendantNodes()
			.OfType<InvocationExpressionSyntax>()
			.ElementAt(callIndex);

		List<(ArgumentSyntax Argument, string Name)> arguments =
		[
			.. call.ArgumentList.Arguments.Select(static argument => (argument, "a")),
		];

		return ArgumentSpeculation.BuildSpeculation(call, arguments, namesThem: true)!;
	}

	private static bool IsCall(SyntaxNode node) =>
		node is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax;

	private static bool IsBoundByItsSurroundings(SyntaxNode call)
	{
		return call.Ancestors()
			.TakeWhile(static ancestor => ancestor is not StatementSyntax)
			.Any(static ancestor =>
				ancestor is QueryExpressionSyntax or ConditionalAccessExpressionSyntax
			);
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task AConditionalArgumentCanChangeTheOverloadOfAPositionalCall(bool literalsOnly)
	{
		const string source = """
			#if A
			using Input = Second;
			#else
			using Input = First;
			#endif
			class First { public long Width => 1; }
			class Second { public int Width => 1; }
			class C
			{
				int M(long width, bool enabled) => 1;
				int M(int left, bool cached) => 2;
				int Read(Input v) => M(v.Width, true);
				int Run(long stable,
			#if A
					int
			#else
					long
			#endif
					width) => M(width, true) + M(stable, true);
			}
			""";

		string fixedSource = source.Replace(
			"M(stable, true)",
			literalsOnly ? "M(stable, enabled: true)" : "M(width: stable, enabled: true)",
			StringComparison.Ordinal
		);

		var options = new RunOptions([
			new NameArgumentsOfCallAnalyzer(),
			new NameLiteralArgumentsOfCallAnalyzer(),
		])
		{
			DiagnosticOptions = TestRuleSets.Only(
				literalsOnly
					? DiagnosticDescriptors.NameLiteralArgumentsOfCall
					: DiagnosticDescriptors.NameArgumentsOfCall
			),

			AnalyzerConfigOptions = ArgumentFamilyFixtures.Config(minArguments: 2),
		};

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);
		ArgumentFamilyFixtures.AssertBindingsKept(source, fixedSource);
	}

	[TestMethod]
	[DataRow("M(1,true)", "M(1,enabled: true)")]
	[DataRow("M(1,enabled: enabled)", "M(1,enabled)")]
	public async Task TheCallerArgumentExpressionTracksTheEditedCall(string before, string after)
	{
		static string BuildSource(string expression)
		{
			return $$"""
				using System.Runtime.CompilerServices;
				class Sample
				{
					int M(int n, bool enabled) => n;
					string Check(int n, [CallerArgumentExpression("n")] string text = "") => text;
					string Run(bool enabled) => Check({{expression}});
				}
				""";
		}

		static string ReadCapturedText(string source)
		{
			SyntaxTree tree = CSharpSyntaxTree.ParseText(source);

			var compilation = CSharpCompilation.Create(
				"Calls",
				[tree],
				RoslynTestHarness.MetadataReferences
			);

			InvocationExpressionSyntax outer = tree.GetRoot()
				.DescendantNodes()
				.OfType<InvocationExpressionSyntax>()
				.First();

			var operation = (IInvocationOperation)
				compilation.GetSemanticModel(tree).GetOperation(outer)!;

			return (string)
				operation
					.Arguments.Single(static argument => argument.IsImplicit)
					.Value.ConstantValue.Value!;
		}

		string source = BuildSource(before);
		string fixedSource = BuildSource(after);

		var options = new RunOptions([
			new NameLiteralArgumentsOfCallAnalyzer(),
			new RemoveRedundantArgumentNameAnalyzer(),
		])
		{
			DiagnosticOptions = TestRuleSets.Only(
				DiagnosticDescriptors.NameLiteralArgumentsOfCall,
				DiagnosticDescriptors.RemoveRedundantArgumentName
			),
		};

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(source, options);
		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
		ArgumentFamilyFixtures.AssertBindingsKept(source, result.FixedText);

		Assert.AreEqual(before, ReadCapturedText(source));
		Assert.AreEqual(after, ReadCapturedText(result.FixedText));
	}

	[TestMethod]
	[DataRow(32)]
	[DataRow(64)]
	[DataRow(128)]
	[DataRow(256)]
	public void SpeculationKeepsOneIndependentInitializerPerCall(int count)
	{
		string statements = string.Concat(
			Enumerable.Range(0, count).Select(static i => $"var v{i} = M(width: width);\n")
		);

		string source = $$"""
			class Sample
			{
				int M(int width) => width;
				void Outer(System.Action action) { }
				void Run(int width) => Outer(() => { {{statements}} });
			}
			""";

		int retained = 0;

		foreach (
			InvocationExpressionSyntax call in CSharpSyntaxTree
				.ParseText(source)
				.GetRoot()
				.DescendantNodes()
				.OfType<InvocationExpressionSyntax>()
				.Where(static call =>
					call.Expression is IdentifierNameSyntax { Identifier.Text: "M" }
				)
		)
		{
			ArgumentSpeculation.Speculation speculation = ArgumentSpeculation.BuildSpeculation(
				call,
				[(call.ArgumentList.Arguments[0], "width")],
				namesThem: false
			)!;

			retained += speculation
				.Edited.DescendantNodes()
				.OfType<LocalDeclarationStatementSyntax>()
				.Count();
		}

		Assert.AreEqual(count, retained);
	}
}
