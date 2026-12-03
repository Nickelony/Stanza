using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Arguments;

using static Nickelony.Stanza.Analyzers.Tests.Arguments.ArgumentFamilyFixtures;

namespace Nickelony.Stanza.Analyzers.Tests.Arguments;

[TestClass]
public sealed class RemoveRedundantArgumentNameTests
{
	[TestMethod]
	public async Task AnIdentifierThatRepeatsItsParameterLosesItsNameAndALiteralKeepsItsName()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(int width, int height, bool smooth, string path)
				{
				}

				internal static void Run(int width, int height, string path)
				{
					Draw(width: width, height: height, smooth: true, path: path);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void Draw(int width, int height, bool smooth, string path)
				{
				}

				internal static void Run(int width, int height, string path)
				{
					Draw(width, height, smooth: true, path);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.RemoveRedundantArgumentName)
			);

		Assert.HasCount(3, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	private static IReadOnlyDictionary<string, ReportDiagnostic> Rule { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.RemoveRedundantArgumentName);

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AnArgumentListWithADirectiveKeepsEveryNameInEachView(string view)
	{
		// Without B the second name sits at its parameter, and with B it does not,
		// so a name removed in the first view would bind `c` to `b` in the second.
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(int a, int b = 0, int c = 0)
					{
					}

					internal static void Call(int a, int b, int c) =>
						M(
							a: a,
				#if !B
							b: b,
				#endif
							c: c
						);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("#pragma warning disable CS0618")]
	[DataRow("#region Second\n#endregion")]
	public async Task ADirectiveThatIsNotConditionalAmongTheArgumentsStillLetsNamesGo(
		string directive
	)
	{
		// Neither a pragma nor a region changes which arguments a view holds, so no position can shift.
		string source = $$"""
			internal static class Sample
			{
				internal static void M(int a, int b)
				{
				}

				internal static void Call(int a, int b) =>
					M(
						a: a,
			{{directive}}
						b: b
					);
			}
			""";

		string fixedSource = $$"""
			internal static class Sample
			{
				internal static void M(int a, int b)
				{
				}

				internal static void Call(int a, int b) =>
					M(
						a,
			{{directive}}
						b
					);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AConditionalDirectiveInsideALambdaArgumentStillLetsNamesGo(string view)
	{
		// The lambda body holds the directive, so the list has the same arguments in each view.
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(System.Action a, int b)
					{
					}

					internal static void Call(int b) =>
						M(
							a: () =>
							{
				#if B
								Call(1);
				#endif
							},
							b: b
						);
				}
				""";

		string fixedSource =
			view
			+ """
				internal static class Sample
				{
					internal static void M(System.Action a, int b)
					{
					}

					internal static void Call(int b) =>
						M(
							a: () =>
							{
				#if B
								Call(1);
				#endif
							},
							b
						);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ADirectiveOutsideTheArgumentListLeavesItsNamesRedundant()
	{
		const string source = """
			internal static class Sample
			{
				internal static void M(int a, int b)
				{
				}

				internal static void Call(int a, int b)
				{
			#if DEBUG
					M(a: a, b: b);
			#endif
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void M(int a, int b)
				{
				}

				internal static void Call(int a, int b)
				{
			#if DEBUG
					M(a, b);
			#endif
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				"#define DEBUG\n" + source,
				Rule
			);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText("#define DEBUG\n" + fixedSource, result);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AConditionalDirectiveInsideAnArgumentKeepsEveryNameInEachView(string view)
	{
		// Without B the list holds two arguments, and with B it holds one named `a` after the colon: `b`.
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(int a, int b = 0)
					{
					}

					internal static void Call(int a, int b) =>
						M(
							a:
				#if !B
							a, b:
				#endif
							b
						);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AConditionalDirectiveAfterTheLastArgumentKeepsEveryNameInEachView(string view)
	{
		// The directive stands before the closing parenthesis, among the arguments, so a view may add one.
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(int a, int b = 0, int c = 0)
					{
					}

					internal static void Call(int a, int b, int c) =>
						M(
							a: a,
							b: b
				#if B
							, c: c
				#endif
						);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("a\n#pragma warning disable CS0618\n: a,", "#pragma warning disable CS0618\na,")]
	[DataRow(
		"/* first */ a\n#pragma warning disable CS0618\n: a,",
		"/* first */ \n#pragma warning disable CS0618\na,"
	)]
	[DataRow("a:\n#pragma warning disable CS0618\na,", "\n#pragma warning disable CS0618\na,")]
	[DataRow(
		"a\n#pragma warning disable CS0618\n:\n#pragma warning restore CS0618\na,",
		"#pragma warning disable CS0618\n\n#pragma warning restore CS0618\na,"
	)]
	public async Task ANameBesideADirectiveLeavesTheDirectiveOnItsOwnLine(
		string gap,
		string written
	)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				BuildNamedCall(gap, "b: b"),
				Rule
			);

		Assert.IsNotEmpty(result.Diagnostics);

		// The fixed code has to compile, which a directive that is not the first text of its line (CS1040) would break.
		Assert.IsEmpty(
			CSharpSyntaxTree
				.ParseText(result.FixedText)
				.GetDiagnostics()
				.Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error),

			result.FixedText
		);

		RoslynTestHarness.AssertFixedText(BuildNamedCall(written, "b"), result);
	}

	private static string BuildNamedCall(string firstArguments, string lastArgument)
	{
		return $$"""
			internal static class Sample
			{
				internal static void M(int a, int b)
				{
				}

				internal static void Call(int a, int b, int x) =>
					M(
			{{firstArguments}}
					{{lastArgument}}
					);
			}
			""".ReplaceLineEndings("\n");
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AMethodDeclaredUnderAConditionalKeepsEveryNameInEachView(string view)
	{
		// The two declarations order `b` and `c` differently,
		// so a name removed against the one that binds here would bind `c` to `b` in the other view.
		string source =
			view
			+ """
				internal static class Sample
				{
				#if B
					internal static void M(int a, int b, int c)
					{
					}
				#else
					internal static void M(int a, int c, int b)
					{
					}
				#endif

					internal static void Call(int a, int b, int c) =>
						M(a: a, b: b, c: c);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AConstructorOfATypeDeclaredUnderAConditionalKeepsEveryNameInEachView(
		string view
	)
	{
		string source =
			view
			+ """
				#if B
				internal sealed class Widget
				{
					internal Widget(int a, int b)
					{
					}
				}
				#else
				internal sealed class Widget
				{
					internal Widget(int b, int a)
					{
					}
				}
				#endif

				internal static class Sample
				{
					internal static Widget Make(int a, int b) =>
						new Widget(a: a, b: b);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AMethodWhoseParameterListHoldsAConditionalKeepsEveryNameInEachView(
		string view
	)
	{
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(
						int a,
				#if B
						int b
				#else
						long b
				#endif
					)
					{
					}

					internal static void Call(int a, int b) =>
						M(a: a, b: b);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#define B\n")]
	public async Task AConditionalInTheBodyOfTheBoundMethodLeavesItsNamesRedundant(string view)
	{
		string source =
			view
			+ """
				internal static class Sample
				{
					internal static void M(int a, int b)
					{
				#if B
						_ = a;
				#endif
					}

					internal static void Call(int a, int b) =>
						M(a: a, b: b);
				}
				""";

		string fixedSource =
			view
			+ """
				internal static class Sample
				{
					internal static void M(int a, int b)
					{
				#if B
						_ = a;
				#endif
					}

					internal static void Call(int a, int b) =>
						M(a, b);
				}
				""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task APositionalArgumentHasNoNameToRemoveBesideANamedOne()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(int width, int height, bool smooth, string path)
				{
				}

				internal static void Run(int width, int height, string path)
				{
					Draw(width, height, smooth: true, path: path);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void Draw(int width, int height, bool smooth, string path)
				{
				}

				internal static void Run(int width, int height, string path)
				{
					Draw(width, height, smooth: true, path);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnArgumentThatRepeatsItsParameterKeepsItsPosition()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third, int fourth) =>
					first + second + third + fourth;

				internal static int Run(int first, int second)
				{
					int third = 3;
					int fourth = 4;
					return Mix(first: first, second: second, third: third, fourth: fourth);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third, int fourth) =>
					first + second + third + fourth;

				internal static int Run(int first, int second)
				{
					int third = 3;
					int fourth = 4;
					return Mix(first, second, third, fourth);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnArgumentAfterANameThatIsOutOfPlaceKeepsItsName()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third) => first + second + third;

				internal static int Run(int first, int second, int third) =>
					Mix(first: first, third: third, second: second);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third) => first + second + third;

				internal static int Run(int first, int second, int third) =>
					Mix(first, third: third, second: second);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AReversedPairOfNamesLeavesTheCallAlone()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) => Mix(second: second, first: first);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AFileThatRequiresTheNameReportsNothing()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) => Mix(first: first, second: second);
			}
			""";

		AnalyzerRunResult required =
			await RoslynTestHarness.ReportAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(matchingName: "require")
			);

		Assert.IsEmpty(required.Diagnostics);

		AnalyzerRunResult allowed =
			await RoslynTestHarness.ReportAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(matchingName: "allow")
			);

		Assert.HasCount(2, allowed.Diagnostics);
	}

	[TestMethod]
	public async Task AnArgumentThatDiffersInCaseLosesItsNameWhenTheFileIgnoresTheCase()
	{
		const string source = """
			internal static class Sample
			{
				private const int Value = 1;

				internal static int Mix(int value, int second) => value + second;

				internal static int Run(int second) => Mix(value: Value, second: second);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				private const int Value = 1;

				internal static int Mix(int value, int second) => value + second;

				internal static int Run(int second) => Mix(Value, second);
			}
			""";

		AnalyzerRunResult insensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(nameCase: "insensitive")
			);

		Assert.HasCount(2, insensitive.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, insensitive);

		// The name that differs in case stays while the match is case-sensitive.
		AnalyzerRunResult sensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		const string sensitiveFixedSource = """
			internal static class Sample
			{
				private const int Value = 1;

				internal static int Mix(int value, int second) => value + second;

				internal static int Run(int second) => Mix(value: Value, second);
			}
			""";

		Assert.HasCount(1, sensitive.Diagnostics);
		RoslynTestHarness.AssertFixedText(sensitiveFixedSource, sensitive);
	}

	[TestMethod]
	public async Task AParameterWhoseIdentifierDiffersInCaseLosesItsNameWhenTheFileIgnoresTheCase()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int Value, int second) => Value + second;

				internal static int Run()
				{
					int value = 1;
					return Mix(Value: value, second: 2);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int Value, int second) => Value + second;

				internal static int Run()
				{
					int value = 1;
					return Mix(value, second: 2);
				}
			}
			""";

		AnalyzerRunResult insensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(nameCase: "insensitive")
			);

		Assert.HasCount(1, insensitive.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, insensitive);

		// Nothing changes while the match is case-sensitive, because `value` is not `Value`.
		AnalyzerRunResult sensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(sensitive.Diagnostics);

		// Under `require` the name stays, so the case decides nothing there.
		AnalyzerRunResult required =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(matchingName: "require", nameCase: "insensitive")
			);

		Assert.IsEmpty(required.Diagnostics);
	}

	[TestMethod]
	public async Task OnlyTheBareIdentifierLosesItsName()
	{
		const string source = """
			internal sealed class Sample
			{
				private readonly int _value = 1;

				private int other = 2;

				private int third = 3;

				private static int Mix(int value, int other, int third) => value + other + third;

				internal int Read() => Mix(value: this._value, other: (other), third: third);
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private readonly int _value = 1;

				private int other = 2;

				private int third = 3;

				private static int Mix(int value, int other, int third) => value + other + third;

				internal int Read() => Mix(value: this._value, other: (other), third);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AKeywordNameIsReadThroughItsEscape()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int @event, int second) => @event + second;

				internal static int Run(int @event, int second) => Mix(@event: @event, second: second);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int @event, int second) => @event + second;

				internal static int Run(int @event, int second) => Mix(@event, second);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheCountOfTheNamingRuleDoesNotDecide()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) => Mix(first: first, second: second);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) => Mix(first, second);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(minArguments: 0)
			);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnExpandedParamsArrayLetsTheArgumentsBeforeItKeepTheirName()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Sum(int first, params int[] rest) => first + rest.Length;

				internal static int Run(int first) => Sum(first: first, 2, 3);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Sum(int first, params int[] rest) => first + rest.Length;

				internal static int Run(int first) => Sum(first, 2, 3);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnIndexerIsJudgedTheSameWay()
	{
		const string source = """
			internal sealed class Grid
			{
				private readonly int[,] _cells = new int[4, 4];

				internal int this[int row, int column] => _cells[row, column];

				internal int Read(int row, int column) => this[row: row, column: column];
			}
			""";

		const string fixedSource = """
			internal sealed class Grid
			{
				private readonly int[,] _cells = new int[4, 4];

				internal int this[int row, int column] => _cells[row, column];

				internal int Read(int row, int column) => this[row, column];
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AConstructorInitializerIsJudgedTheSameWay()
	{
		const string source = """
			internal class Base
			{
				internal Base(int first, int second)
				{
				}
			}

			internal sealed class Derived : Base
			{
				internal Derived(int first, int second)
					: base(first: first, second: second)
				{
				}
			}
			""";

		const string fixedSource = """
			internal class Base
			{
				internal Base(int first, int second)
				{
				}
			}

			internal sealed class Derived : Base
			{
				internal Derived(int first, int second)
					: base(first, second)
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AReducedExtensionCallIsJudgedFromItsReceiverOnwards()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Bind(this string text, int second, int third) =>
					text.Length + second + third;

				internal static int Reduced(string text, int second, int third) =>
					text.Bind(second: second, third: third);

				internal static int Written(string text, int second, int third) =>
					Sample.Bind(text, second: second, third: third);

				internal static int Reversed(string text, int second, int third) =>
					text.Bind(third: third, second: second);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Bind(this string text, int second, int third) =>
					text.Length + second + third;

				internal static int Reduced(string text, int second, int third) =>
					text.Bind(second, third);

				internal static int Written(string text, int second, int third) =>
					Sample.Bind(text, second, third);

				internal static int Reversed(string text, int second, int third) =>
					text.Bind(third: third, second: second);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnObjectCreationIsJudgedTheSameWay()
	{
		const string source = """
			internal sealed class Draw
			{
				internal Draw(int width, int height)
				{
				}
			}

			internal static class Sample
			{
				internal static Draw Run(int width, int height)
				{
					Draw one = new(width: width, height: height);
					return new(width: width, height: height);
				}
			}
			""";

		const string fixedSource = """
			internal sealed class Draw
			{
				internal Draw(int width, int height)
				{
				}
			}

			internal static class Sample
			{
				internal static Draw Run(int width, int height)
				{
					Draw one = new(width, height);
					return new(width, height);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnAttributeArgumentListIsLeftAlone()
	{
		const string source = """
			internal sealed class MarkAttribute : Attribute
			{
				internal MarkAttribute(int value)
				{
				}
			}

			internal static class Sample
			{
				private const int value = 1;

				[Mark(value: value)]
				internal static void Run()
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ACommentInTheGapKeepsItsPlace()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) =>
					Mix(first: /* keep */ first, second: 2);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int first, int second) =>
					Mix(/* keep */ first, second: 2);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ACommentAfterTheColonLeavesNoSpaceBesideTheRemovedName()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third) => first + second + third;

				internal static int Run(int first, int second, int third) =>
					Mix(first, second: /* the second */ second, third /* a */ : /* b */ third);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third) => first + second + third;

				internal static int Run(int first, int second, int third) =>
					Mix(first, /* the second */ second, /* a */ /* b */ third);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task FixAllSettlesEveryNameInOnePass()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Left(int first, int second) => Mix(first: first, second: second);

				internal static int Right(int first, int second) => Mix(first: second, second: first);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Left(int first, int second) => Mix(first, second);

				internal static int Right(int first, int second) => Mix(first: second, second: first);
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnOmittedLeadingOptionalParameterHoldsEveryName()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first = 1, int second = 2, int third = 3) =>
					first + second + third;

				internal static int Run(int second, int third) =>
					Mix(second: second, third: third);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AnOmittedTrailingOptionalParameterHoldsNoName()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second = 2) => first + second;

				internal static int Run(int first) => Mix(first: first);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second = 2) => first + second;

				internal static int Run(int first) => Mix(first);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ACommentBetweenTheNameAndTheColonSurvives()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int value) => value;

				internal static int Run(int value) => Mix(value /* keep */: value);
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int value) => value;

				internal static int Run(int value) => Mix(/* keep */ value);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("ref")]
	[DataRow("in")]
	public async Task TheNameOfAnArgumentWithAModifierGoesWithoutLeavingAGap(string modifier)
	{
		string source = $$"""
			internal static class Sample
			{
				internal static void Draw({{modifier}} int value)
				{
				}

				internal static void Run()
				{
					int value = 1;
					Draw(value: {{modifier}} value);
				}
			}
			""";

		string fixedSource = $$"""
			internal static class Sample
			{
				internal static void Draw({{modifier}} int value)
				{
				}

				internal static void Run()
				{
					int value = 1;
					Draw({{modifier}} value);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheVariableOfAnOutDeclarationLosesItsName()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(out int run) => run = 1;

				internal static int Read()
				{
					Draw(run: out int run);
					return run;
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void Draw(out int run) => run = 1;

				internal static int Read()
				{
					Draw(out int run);
					return run;
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnOutDeclarationReadsByTheCaseRule()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(out int run) => run = 1;

				internal static int Read()
				{
					Draw(run: out int RUN);
					Draw(run: out int other);
					return RUN + other;
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void Draw(out int run) => run = 1;

				internal static int Read()
				{
					Draw(out int RUN);
					Draw(run: out int other);
					return RUN + other;
				}
			}
			""";

		AnalyzerRunResult insensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				source,
				Rule,
				analyzerConfigOptions: Config(nameCase: "insensitive")
			);

		Assert.HasCount(1, insensitive.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, insensitive);

		// The letters have to match in case, so nothing goes.
		AnalyzerRunResult sensitive =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(sensitive.Diagnostics);
	}

	[TestMethod]
	public async Task ANameIsRemovedInAnExpressionBodyAndAFieldInitializer()
	{
		const string source = """
			internal sealed class Draw
			{
				internal Draw(int width, int height)
				{
				}
			}

			internal static class Sample
			{
				private const int width = 1;

				private const int height = 2;

				private static readonly Draw s_draw = new(width: width, height: height);

				internal static Draw Run(int width, int height) => new(width: width, height: height);
			}
			""";

		const string fixedSource = """
			internal sealed class Draw
			{
				internal Draw(int width, int height)
				{
				}
			}

			internal static class Sample
			{
				private const int width = 1;

				private const int height = 2;

				private static readonly Draw s_draw = new(width, height);

				internal static Draw Run(int width, int height) => new(width, height);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ANameThatWouldFollowAKeptNameNeedsCSharp72()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second) => first + second;

				internal static int Run(int second) => Mix(first: 1, second: second);
			}
			""";

		using IDisposable older = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7_1);

		AnalyzerRunResult before =
			await RoslynTestHarness.ReportAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		using IDisposable newer = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7_2);

		AnalyzerRunResult after =
			await RoslynTestHarness.ReportAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(before.Diagnostics);
		Assert.HasCount(1, after.Diagnostics);
	}

	[TestMethod]
	public async Task ANameThatKeepsTheOverloadInPlaceIsKept()
	{
		// Without the name, the string argument binds to the second overload instead.
		const string source = """
			internal static class Sample
			{
				internal static void M(object a)
				{
				}

				internal static void M(string x = "", object a = default)
				{
				}

				internal static void Run(string a)
				{
					M(a: a);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task APrimaryConstructorBaseCallLosesTheNamesItRepeats()
	{
		const string source = """
			internal class Parent(int first, int second)
			{
				internal int Sum => first + second;
			}

			internal sealed class Child(int first, int second) : Parent(first: first, second: second);
			""";

		const string fixedSource = """
			internal class Parent(int first, int second)
			{
				internal int Sum => first + second;
			}

			internal sealed class Child(int first, int second) : Parent(first, second);
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheTwoArgumentNameRulesSettleOneCallTogether()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third, int fourth) =>
					first + second + third + fourth;

				internal static int Run()
				{
					int first = 1;
					int second = 2;

					return Mix(first: first, second, third: 3, fourth: 4);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third, int fourth) =>
					first + second + third + fourth;

				internal static int Run()
				{
					int first = 1;
					int second = 2;

					return Mix(first, second, third: 3, fourth: 4);
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, BothRules);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.RemoveRedundantArgumentName.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheTwoArgumentNameRulesSettleALooseNameTogether()
	{
		const string source = """
			internal static class Sample
			{
				private const int Value = 1;

				internal static int Mix(int value, int second, int third, int fourth) =>
					value + second + third + fourth;

				internal static int Run(int second, int third, int fourth)
				{
					return Mix(value: Value, second: second, third: third, fourth: fourth);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				private const int Value = 1;

				internal static int Mix(int value, int second, int third, int fourth) =>
					value + second + third + fourth;

				internal static int Run(int second, int third, int fourth)
				{
					return Mix(Value, second, third, fourth);
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunFixAllAsync(
			source,
			BothRules,
			analyzerConfigOptions: Config(nameCase: "insensitive")
		);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Before C# 7.2 the naming rule keeps the shorthand only for the leading arguments, which is where the other rule writes it.
	[TestMethod]
	public async Task BeforeCSharp72TheTwoArgumentNameRulesSettleTogether()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(int width, int height) { }

				internal static void Run(int width)
				{
					Draw(width: width, height: 480);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static void Draw(int width, int height) { }

				internal static void Run(int width)
				{
					Draw(width, height: 480);
				}
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7);

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
			source,
			diagnosticOptions: BothRules,
			analyzerConfigOptions: Config(minArguments: 2)
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The naming rule names the unnamed first argument before C# 7.2 and every argument after it,
	// so the removal rule leaves those names where they stand.
	[TestMethod]
	public async Task BeforeCSharp72ANameAfterAnUnnamedArgumentThatCarriesNoNameStays()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix(int first, int second, int third) => first + second + third;

				internal static int Run(int second, int third)
				{
					return Mix(5, second: second, third: third);
				}
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7);

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	// Before C# 7.2 a named argument has to follow every positional one,
	// and each fix removes every name the call loses, so no fix leaves a name before a position.
	[TestMethod]
	public async Task EachFixAloneCompilesBelowCSharp72()
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(int width, int height, int depth) { }

				internal static void Run(int width, int height, int depth)
				{
					Draw(width: width, height: height, depth: depth);
				}
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(LanguageVersion.CSharp7);

		string[] texts = await RoslynTestHarness.ApplyEachFixAloneAsync(
			source,
			DiagnosticDescriptors.RemoveRedundantArgumentName,
			TestRuleSets.Only(DiagnosticDescriptors.RemoveRedundantArgumentName)
		);

		string[] calls =
		[
			.. texts.Select(static text =>
				text.Split('\n')
					.Single(static line =>
						line.TrimStart().StartsWith("Draw(", StringComparison.Ordinal)
					)
					.Trim()
			),
		];

		Assert.AreSequenceEqual(
			[
				"Draw(width, height, depth);",
				"Draw(width, height, depth);",
				"Draw(width, height, depth);",
			],

			calls
		);
	}

	// Without only its first name, each call binds to the overload whose optional parameters take the rest.
	private const string OverloadSource = """
		internal static class Sample
		{
			internal static int Pick(object a, object b) => 1;

			internal static int Pick(string x, int skip = 0, string b = "") => 2;

			internal static int Take(object a, object b, object c) => 1;

			internal static int Take(string x, int skip = 0, string b = "", string c = "") => 2;

			internal static int Run(string a, string b, string c)
			{
				int picked = Pick(a: a, b: b);
				return picked + Take(a: a, b: b, c: c);
			}
		}
		""";

	private const string FixedOverloadSource = """
		internal static class Sample
		{
			internal static int Pick(object a, object b) => 1;

			internal static int Pick(string x, int skip = 0, string b = "") => 2;

			internal static int Take(object a, object b, object c) => 1;

			internal static int Take(string x, int skip = 0, string b = "", string c = "") => 2;

			internal static int Run(string a, string b, string c)
			{
				int picked = Pick(a, b);
				return picked + Take(a, b, c);
			}
		}
		""";

	[TestMethod]
	[DataRow(LanguageVersion.CSharp7_1)]
	[DataRow(LanguageVersion.Latest)]
	public async Task EachFixAloneRemovesTheWholeSetItsCallWasCheckedWith(
		LanguageVersion languageVersion
	)
	{
		using IDisposable version = RoslynTestHarness.AtLanguageVersion(languageVersion);

		// The harness also checks that each fix keeps the member every call binds to.
		string[] texts = await RoslynTestHarness.ApplyEachFixAloneAsync(
			OverloadSource,
			DiagnosticDescriptors.RemoveRedundantArgumentName,
			Rule
		);

		string[] calls =
		[
			.. texts.Select(static text =>
				text.Split('\n')
					.Where(static line =>
						line.Contains(" Pick(a", StringComparison.Ordinal)
						|| line.Contains(" Take(a", StringComparison.Ordinal)
					)
					.Select(static line => line.Trim())
					.Aggregate(static (first, second) => $"{first} {second}")
			),
		];

		const string pickFixed = "int picked = Pick(a, b); return picked + Take(a: a, b: b, c: c);";
		const string takeFixed = "int picked = Pick(a: a, b: b); return picked + Take(a, b, c);";

		Assert.AreSequenceEqual([pickFixed, pickFixed, takeFixed, takeFixed, takeFixed], calls);
	}

	[TestMethod]
	[DataRow(LanguageVersion.CSharp7_1)]
	[DataRow(LanguageVersion.Latest)]
	public async Task EveryPathKeepsTheOverloadOfACallThatLosesItsNames(
		LanguageVersion languageVersion
	)
	{
		using IDisposable version = RoslynTestHarness.AtLanguageVersion(languageVersion);

		AnalyzerRunResult onePass =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(
				OverloadSource,
				Rule
			);

		AnalyzerRunResult oneAtATime = await RoslynTestHarness.RunIterativelyAsync(
			OverloadSource,
			Rule
		);

		AnalyzerRunResult fixAll = await RoslynTestHarness.RunFixAllAsync(OverloadSource, Rule);

		Assert.HasCount(5, onePass.Diagnostics);

		RoslynTestHarness.AssertFixedText(FixedOverloadSource, onePass);
		RoslynTestHarness.AssertFixedText(FixedOverloadSource, oneAtATime);
		RoslynTestHarness.AssertFixedText(FixedOverloadSource, fixAll);
	}

	// A silenced name stays, so the call is judged without it, and here the other overload would win.
	[TestMethod]
	public async Task ANameAPragmaSilencesStaysAndTheNamesBesideItAreJudgedWithoutIt()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Pick(object a, object b) => 1;

				internal static int Pick(string x, int skip = 0, string b = "") => 2;

				internal static void Draw(int width, int height) { }

				internal static int Run(string a, string b, int width, int height)
				{
					Draw(
						width: width,
			#pragma warning disable ZA0503
						height: height
			#pragma warning restore ZA0503
					);

					return Pick(
						a: a,
			#pragma warning disable ZA0503
						b: b
			#pragma warning restore ZA0503
					);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Pick(object a, object b) => 1;

				internal static int Pick(string x, int skip = 0, string b = "") => 2;

				internal static void Draw(int width, int height) { }

				internal static int Run(string a, string b, int width, int height)
				{
					Draw(
						width,
			#pragma warning disable ZA0503
						height: height
			#pragma warning restore ZA0503
					);

					return Pick(
						a: a,
			#pragma warning disable ZA0503
						b: b
			#pragma warning restore ZA0503
					);
				}
			}
			""";

		AnalyzerRunResult fixAll = await RoslynTestHarness.RunFixAllAsync(source, Rule);

		AnalyzerRunResult onePass =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, fixAll.Diagnostics);

		RoslynTestHarness.AssertFixedText(fixedSource, fixAll);
		RoslynTestHarness.AssertFixedText(fixedSource, onePass);
	}

	// Before C# 7.2 a silenced name ends the run of names that can go, as a name that stays does.
	[TestMethod]
	[DataRow(LanguageVersion.CSharp7_1)]
	[DataRow(LanguageVersion.CSharp7_2)]
	public async Task ASilencedNameBeforeAnotherKeepsBothBelowCSharp72(
		LanguageVersion languageVersion
	)
	{
		const string source = """
			internal static class Sample
			{
				internal static void Draw(int width, int height) { }

				internal static void Run(int width, int height)
				{
					Draw(
			#pragma warning disable ZA0503
						width: width,
			#pragma warning restore ZA0503
						height: height
					);
				}
			}
			""";

		using IDisposable version = RoslynTestHarness.AtLanguageVersion(languageVersion);

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		bool namesMayPrecedePositions = languageVersion >= LanguageVersion.CSharp7_2;

		Assert.HasCount(namesMayPrecedePositions ? 1 : 0, result.Diagnostics);

		// The silenced name stays in every version.
		Assert.Contains("width: width", result.FixedText);
	}

	// A report the pragma suppresses keeps the pragma in use, so IDE0079 never calls it unnecessary.
	// The harness leaves out suppressed reports, so the compilation is analyzed here with them kept.
	[TestMethod]
	[DataRow(LanguageVersion.CSharp7_1)]
	[DataRow(LanguageVersion.CSharp7_2)]
	public async Task ASilencedNameIsReportedUnderItsPragmaWithNoFixData(
		LanguageVersion languageVersion
	)
	{
		const string source = """
			internal static class Sample
			{
				internal static int Pick(object a, object b) => 1;

				internal static int Pick(string x, int skip = 0, string b = "") => 2;

				internal static void Draw(int width, int height) { }

				internal static int Run(string a, string b, int width, int height)
				{
					Draw(
			#pragma warning disable ZA0503
						width: width,
			#pragma warning restore ZA0503
						height: height
					);

					return Pick(
						a: a,
			#pragma warning disable ZA0503
						b: b
			#pragma warning restore ZA0503
					);
				}
			}
			""";

		var compilation = CSharpCompilation.Create(
			assemblyName: "Sample",

			syntaxTrees:
			[
				CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(languageVersion)),
			],

			references: RoslynTestHarness.MetadataReferences,

			options: new CSharpCompilationOptions(
				OutputKind.DynamicallyLinkedLibrary,
				specificDiagnosticOptions: Rule
			)
		);

		CompilationWithAnalyzersOptions options = new(
			options: new AnalyzerOptions([]),
			onAnalyzerException: null,
			concurrentAnalysis: false,
			logAnalyzerExecutionTime: false,
			reportSuppressedDiagnostics: true
		);

		Diagnostic[] diagnostics =
		[
			.. await compilation
				.WithAnalyzers([new RemoveRedundantArgumentNameAnalyzer()], options)
				.GetAnalyzerDiagnosticsAsync(),
		];

		string[] ReadNames(bool suppressed)
		{
			return
			[
				.. diagnostics
					.Where(diagnostic => diagnostic.IsSuppressed == suppressed)
					.OrderBy(static diagnostic => diagnostic.Location.SourceSpan.Start)
					.Select(diagnostic =>
						source.Substring(
							diagnostic.Location.SourceSpan.Start,
							diagnostic.Location.SourceSpan.Length
						)
					),
			];
		}

		// The name of `a` stays unreported, as removing it alone lets the other `Pick` win.
		Assert.AreSequenceEqual(["width:", "b:"], ReadNames(suppressed: true));

		Assert.IsTrue(
			diagnostics
				.Where(static diagnostic => diagnostic.IsSuppressed)
				.All(static diagnostic => diagnostic.Properties.IsEmpty)
		);

		// Before C# 7.2 the silenced name of `width` ends the run, so `height` keeps its name too.
		string[] reported = languageVersion >= LanguageVersion.CSharp7_2 ? ["height:"] : [];
		Assert.AreSequenceEqual(reported, ReadNames(suppressed: false));
	}

	// Without the names, an outer overload that the names ruled out can win, with a lambda that calls another method.
	[TestMethod]
	public async Task ANameThatKeepsOuterCandidatesOutOfALambdaArgumentIsKept()
	{
		const string source = """
			internal sealed class First
			{
				internal int Move(int width, int height) => 1;
			}

			internal sealed class Second
			{
				internal int Move(int left, int right) => 2;
			}

			internal static class Sample
			{
				internal static void Outer(Func<First, long> map)
				{
				}

				internal static void Outer(Func<Second, int> map)
				{
				}

				internal static void Run(int width, int height)
				{
					Outer(item => item.Move(width: width, height: height));
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.IsEmpty(result.Diagnostics);
	}

	// A guard that returns or throws declares the name its condition reads for every statement after it.
	[TestMethod]
	public async Task ANameInAnInitializerLambdaStillReadsTheNameOfAnEarlierGuard()
	{
		const string source = """
			internal sealed class Sample
			{
				private static readonly Sample? s_sample = null;

				internal static readonly Func<string, int> Parse = text =>
				{
					if (!int.TryParse(text, out int value))
						return 0;

					return s_sample?.Clamp(value: value, low: 0, high: 10) ?? 0;
				};

				internal static readonly Func<object?, int> Cast = item =>
				{
					if (item is not int value)
						throw new ArgumentException();

					return s_sample?.Clamp(value: value, low: 0, high: 10) ?? 0;
				};

				internal int Clamp(int value, int low, int high) => value;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private static readonly Sample? s_sample = null;

				internal static readonly Func<string, int> Parse = text =>
				{
					if (!int.TryParse(text, out int value))
						return 0;

					return s_sample?.Clamp(value, low: 0, high: 10) ?? 0;
				};

				internal static readonly Func<object?, int> Cast = item =>
				{
					if (item is not int value)
						throw new ArgumentException();

					return s_sample?.Clamp(value, low: 0, high: 10) ?? 0;
				};

				internal int Clamp(int value, int low, int high) => value;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The call that takes the lambda keeps the return its overload reads, so the name inside is still judged.
	[TestMethod]
	public async Task ANameInALambdaOfAnInitializerCallIsRemovedWhileTheLambdaKeepsItsReturn()
	{
		const string source = """
			using System.Linq;

			internal sealed class Sample
			{
				private static readonly string[] s_names = ["a"];

				private static readonly IEnumerable<int> s_lengths = s_names.Select(name =>
				{
					Validate(name: name);
					return name.Length;
				});

				private static void Validate(string name)
				{
				}
			}
			""";

		const string fixedSource = """
			using System.Linq;

			internal sealed class Sample
			{
				private static readonly string[] s_names = ["a"];

				private static readonly IEnumerable<int> s_lengths = s_names.Select(name =>
				{
					Validate(name);
					return name.Length;
				});

				private static void Validate(string name)
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The name of a tuple element labels the element and names no parameter, so it stays.
	[TestMethod]
	public async Task ANameInATupleLiteralStaysWhileTheNamesOfTheCallAroundItGo()
	{
		const string source = """
			internal static class Sample
			{
				internal static int Mix((int first, int second) pair, int third) => pair.first + third;

				internal static int Run(int first, int second, int third)
				{
					var pair = (first: first, second: second);
					return Mix(pair: (first: first, second: second), third: third);
				}
			}
			""";

		const string fixedSource = """
			internal static class Sample
			{
				internal static int Mix((int first, int second) pair, int third) => pair.first + third;

				internal static int Run(int first, int second, int third)
				{
					var pair = (first: first, second: second);
					return Mix(pair: (first: first, second: second), third);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<RemoveRedundantArgumentNameAnalyzer>(source, Rule);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}
}
