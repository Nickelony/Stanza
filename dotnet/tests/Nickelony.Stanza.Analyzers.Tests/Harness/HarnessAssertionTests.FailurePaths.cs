using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Arguments;
using Nickelony.Stanza.Analyzers.Braces;

namespace Nickelony.Stanza.Analyzers.Tests.Harness;

public sealed partial class HarnessAssertionTests
{
	[TestMethod]
	public async Task AnIterativeRunThatDoesNotSettleFailsWithTheDiagnosticsStillStanding()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions([new AlwaysReportingAnalyzer()])
				{
					Providers = [new AlwaysChangingFixProvider()],
				}
			)
		);

		Assert.Contains("did not converge", failure.Message);
		Assert.Contains(AlwaysReportingAnalyzer.Descriptor.Id, failure.Message);
	}

	[TestMethod]
	public async Task ARunOfARuleThatShipsOffFailsUnlessASeverityNamesIt()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunAsync<RemoveRedundantBracesAnalyzer>(source)
		);

		Assert.Contains("ships off", failure.Message);

		AssertFailedException byDefault = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunAsync<RemoveRedundantBracesAnalyzer>(
					source,

					new Dictionary<string, ReportDiagnostic>
					{
						[DiagnosticDescriptors.RemoveRedundantBraces.Id] = ReportDiagnostic.Default,
					}
				)
		);

		Assert.Contains("ships off", byDefault.Message);

		AnalyzerRunResult disabled =
			await RoslynTestHarness.RunAsync<RemoveRedundantBracesAnalyzer>(
				source,

				new Dictionary<string, ReportDiagnostic>
				{
					[DiagnosticDescriptors.RemoveRedundantBraces.Id] = ReportDiagnostic.Suppress,
				}
			);

		Assert.IsEmpty(disabled.Diagnostics);
	}

	// Each row writes the ending the other form of the fixture does not use.
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AFixThatWritesTheOtherLineEndingFailsTheRun(bool carriageReturn)
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException once = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new LineBreakMarkerFixProvider(carriageReturn)]
			)
		);

		AssertFailedException iterative = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunIterativelyAsync(
					source,

					new RunOptions([new UnmarkedTreeAnalyzer()])
					{
						Providers = [new LineBreakMarkerFixProvider(carriageReturn)],
					}
				)
		);

		Assert.Contains("line ending", once.Message);
		Assert.Contains("line ending", iterative.Message);
	}

	[TestMethod]
	public async Task AFixThatWritesATokenForATriviaRuleFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new MarkerClassFixProvider()]
			)
		);

		Assert.Contains("changed a token", failure.Message);
	}

	[TestMethod]
	public async Task AFixThatMovesACallToAnotherOverloadFailsTheRun()
	{
		// Without only its first name, the call still compiles and binds to the overload whose optional parameters take the rest.
		const string source = """
			class C
			{
				static int Pick(object a, object b) => 1;

				static int Pick(string x, int skip = 0, string b = "") => 2;

				static int Run(string a, string b) => Pick(a: a, b: b);
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions([new RemoveRedundantArgumentNameAnalyzer()])
				{
					DiagnosticOptions = TestRuleSets.Only(
						DiagnosticDescriptors.RemoveRedundantArgumentName
					),

					Providers = [new LoneNameRemovingFixProvider()],
				}
			)
		);

		Assert.Contains("changed the member a call binds to", failure.Message);
	}

	[TestMethod]
	public async Task AFixThatLeavesADefaultRuleReportingFailsTheRun()
	{
		const string source = """
			class C
			{
				void A() { A(); }

				/// <summary>Calls B.</summary>
				void B() { B(); }
			}
			""";

		AssertFailedException once = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new GapClosingFixProvider()]
			)
		);

		AssertFailedException iterative = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunIterativelyAsync(
					source,

					new RunOptions([new UnmarkedTreeAnalyzer()])
					{
						Providers = [new GapClosingFixProvider()],
					}
				)
		);

		Assert.Contains(DiagnosticDescriptors.SeparateDocumentedSibling.Id, once.Message);
		Assert.Contains(DiagnosticDescriptors.SeparateDocumentedSibling.Id, iterative.Message);
	}

	[TestMethod]
	public async Task ASnippetThatDoesNotCompileFailsTheRun()
	{
		const string source = """
			class C
			{
				int
			}
			""";

		AssertFailedException once = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new LineBreakMarkerFixProvider(carriageReturn: false)]
			)
		);

		AssertFailedException iterative = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunIterativelyAsync(
					source,

					new RunOptions([new UnmarkedTreeAnalyzer()])
					{
						Providers = [new LineBreakMarkerFixProvider(carriageReturn: false)],
					}
				)
		);

		Assert.Contains("does not compile", once.Message);
		Assert.Contains("does not compile", iterative.Message);
	}

	[TestMethod]
	public async Task AFixThatBreaksTheSnippetFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException once = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new BrokenSnippetFixProvider()]
			)
		);

		AssertFailedException iterative = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunIterativelyAsync(
					source,

					new RunOptions([new UnmarkedTreeAnalyzer()])
					{
						Providers = [new BrokenSnippetFixProvider()],
					}
				)
		);

		Assert.Contains("does not compile", once.Message);
		Assert.Contains("does not compile", iterative.Message);
	}

	[TestMethod]
	public async Task AFixThatWritesOtherTextInTheOtherLineEndingFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException once = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new UnmarkedTreeAnalyzer(),
				providers: [new EndingDependentMarkerFixProvider()]
			)
		);

		AssertFailedException iterative = await Assert.ThrowsExactlyAsync<AssertFailedException>(
			() =>
				RoslynTestHarness.RunIterativelyAsync(
					source,

					new RunOptions([new UnmarkedTreeAnalyzer()])
					{
						Providers = [new EndingDependentMarkerFixProvider()],
					}
				)
		);

		Assert.Contains("differs between the CRLF and the LF form", once.Message);
		Assert.Contains("differs between the CRLF and the LF form", iterative.Message);
	}

	[TestMethod]
	public async Task AFixThatLeavesItsDiagnosticStandingFailsASingleRunOnTheSecondPass()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new AlwaysReportingAnalyzer(),
				providers: [new AlwaysChangingFixProvider()]
			)
		);

		Assert.Contains("for a second pass", failure.Message);
		Assert.Contains(AlwaysReportingAnalyzer.Descriptor.Id, failure.Message);
	}

	[TestMethod]
	public async Task ADiagnosticThatStandsAtOtherPlacesInTheOtherLineEndingFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunOneAsync(
				source,
				new FixedOffsetAnalyzer(),
				providers: [new EndingAwareMarkerFixProvider()]
			)
		);

		Assert.Contains("different places", failure.Message);
	}

	[TestMethod]
	public async Task AFixAllPerIdThatNeverSettlesFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
				expected: source,
				source,

				new RunOptions([new AlwaysReportingAnalyzer()])
				{
					Providers = [new AlwaysChangingFixProvider()],
				}
			)
		);

		Assert.Contains("did not settle", failure.Message);
	}

	[TestMethod]
	public async Task AFixAllPerIdThatSettlesOnOtherTextThanExpectedFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
				expected: source,
				source,

				new RunOptions([new UnmarkedTreeAnalyzer()])
				{
					Providers = [new EndingAwareMarkerFixProvider()],
				}
			)
		);

		Assert.Contains("settle on different text", failure.Message);
	}

	[TestMethod]
	public async Task AFixAllThatOffersNoActionFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AssertFailedException failure = await Assert.ThrowsExactlyAsync<AssertFailedException>(() =>
			RoslynTestHarness.RunFixAllAsync(
				source,

				new RunOptions([new UnmarkedTreeAnalyzer()])
				{
					Providers = [new NoFixAllActionProvider()],
				}
			)
		);

		Assert.Contains("offers no Fix All", failure.Message);
	}

	[TestMethod]
	public async Task ARuleOutsideTheReportOnlyListThatHasNoFixFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		InvalidOperationException failure =
			await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
				RoslynTestHarness.RunOneAsync(source, new AlwaysReportingAnalyzer(), providers: [])
			);

		Assert.Contains(AlwaysReportingAnalyzer.Descriptor.Id, failure.Message);
		Assert.Contains("claimed by no provider", failure.Message);
	}

	[TestMethod]
	public async Task AnAnalyzerThatThrowsFailsTheRun()
	{
		const string source = """
			class C
			{
			}
			""";

		AnalyzerCrashException crash = await Assert.ThrowsExactlyAsync<AnalyzerCrashException>(() =>
			RoslynTestHarness.RunIterativelyAsync(
				source,
				new RunOptions([new ThrowingAnalyzer()]) { Providers = [] }
			)
		);

		Assert.Contains(nameof(ThrowingAnalyzer), crash.Message);
	}

	// The RS rules guard analyzers that ship, and the fakes below never ship.
#pragma warning disable RS1036, RS1038, RS1041, RS2008

	// Reports at the start of each tree, so every pass finds the diagnostic the last fix left.
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	private sealed class AlwaysReportingAnalyzer : DiagnosticAnalyzer
	{
		public static DiagnosticDescriptor Descriptor { get; } =
			new(
				id: "ZA9999",
				title: "A diagnostic that no fix clears",
				messageFormat: "Clear this",
				category: "Test",
				defaultSeverity: DiagnosticSeverity.Warning,
				isEnabledByDefault: true
			);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[Descriptor];

		public override void Initialize(AnalysisContext context)
		{
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();

			context.RegisterSyntaxTreeAction(treeContext =>
				treeContext.ReportDiagnostic(
					Diagnostic.Create(
						Descriptor,
						Location.Create(treeContext.Tree, new TextSpan(0, 0))
					)
				)
			);
		}
	}

	// Throws from its first syntax tree action, so the run reports AD0001.
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	private sealed class ThrowingAnalyzer : DiagnosticAnalyzer
	{
		private static readonly DiagnosticDescriptor s_descriptor = new(
			id: "ZA9997",
			title: "A diagnostic that is never reported",
			messageFormat: "Never reported",
			category: "Test",
			defaultSeverity: DiagnosticSeverity.Warning,
			isEnabledByDefault: true
		);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[s_descriptor];

		public override void Initialize(AnalysisContext context)
		{
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();

			context.RegisterSyntaxTreeAction(_ =>
				throw new InvalidOperationException("The fake analyzer fails on purpose.")
			);
		}
	}

	// Reports at the start of a tree until its marker comment is there.
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	private sealed class UnmarkedTreeAnalyzer : DiagnosticAnalyzer
	{
		public const string Marker = "// marked";

		public static DiagnosticDescriptor Descriptor { get; } =
			new(
				id: "ZA9996",
				title: "A tree without its marker",
				messageFormat: "Mark this tree",
				category: "Test",
				defaultSeverity: DiagnosticSeverity.Warning,
				isEnabledByDefault: true
			);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[Descriptor];

		public override void Initialize(AnalysisContext context)
		{
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();

			context.RegisterSyntaxTreeAction(treeContext =>
			{
				SourceText text = treeContext.Tree.GetText(treeContext.CancellationToken);

				if (text.ToString().Contains(Marker))
					return;

				treeContext.ReportDiagnostic(
					Diagnostic.Create(
						Descriptor,
						Location.Create(treeContext.Tree, new TextSpan(0, 0))
					)
				);
			});
		}
	}

	// Writes the marker line with a CRLF or an LF, whatever ending the document uses.
	private sealed class LineBreakMarkerFixProvider(bool carriageReturn) : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);

						return context.Document.WithText(
							SourceText.From(
								$"{UnmarkedTreeAnalyzer.Marker}{(carriageReturn ? "\r\n" : "\n")}{text}"
							)
						);
					},

					equivalenceKey: "MarkTheTree"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	// Reports at a fixed offset until the marker is there, which falls on another line in the other ending.
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	private sealed class FixedOffsetAnalyzer : DiagnosticAnalyzer
	{
		public static DiagnosticDescriptor Descriptor { get; } =
			new(
				id: "ZA9995",
				title: "A tree without its marker",
				messageFormat: "Mark this tree",
				category: "Test",
				defaultSeverity: DiagnosticSeverity.Warning,
				isEnabledByDefault: true
			);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[Descriptor];

		public override void Initialize(AnalysisContext context)
		{
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();

			context.RegisterSyntaxTreeAction(treeContext =>
			{
				SourceText text = treeContext.Tree.GetText(treeContext.CancellationToken);

				if (text.ToString().Contains(UnmarkedTreeAnalyzer.Marker))
					return;

				treeContext.ReportDiagnostic(
					Diagnostic.Create(
						Descriptor,
						Location.Create(treeContext.Tree, new TextSpan(10, 0))
					)
				);
			});
		}
	}

	// Writes the marker line with the ending the document uses.
	private sealed class EndingAwareMarkerFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id, FixedOffsetAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);
						string ending = text.ToString().Contains("\r\n") ? "\r\n" : "\n";

						return context.Document.WithText(
							SourceText.From($"{UnmarkedTreeAnalyzer.Marker}{ending}{text}")
						);
					},

					equivalenceKey: "MarkTheTreeAsItsEndingGoes"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	// Writes a longer marker line in a CRLF document than in an LF one, so the two forms of a fixture settle on other text.
	private sealed class EndingDependentMarkerFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree by its ending",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);
						bool crlf = text.ToString().Contains("\r\n");

						return context.Document.WithText(
							SourceText.From(
								crlf
									? $"{UnmarkedTreeAnalyzer.Marker} in crlf\r\n{text}"
									: $"{UnmarkedTreeAnalyzer.Marker}\n{text}"
							)
						);
					},

					equivalenceKey: "MarkTheTreeByItsEnding"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	// Writes the marker and a directive that does not compile, which leaves every token as it was.
	private sealed class BrokenSnippetFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree with a broken line",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);

						return context.Document.WithText(
							SourceText.From($"{UnmarkedTreeAnalyzer.Marker}\n#error broken\n{text}")
						);
					},

					equivalenceKey: "MarkTheTreeWithABrokenLine"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	// Offers a fix whose Fix All provider has no action to give.
	private sealed class NoFixAllActionProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => new NoActionFixAllProvider();

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree",
					cancellationToken => Task.FromResult(context.Document),
					equivalenceKey: "MarkTheTreeNever"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	private sealed class NoActionFixAllProvider : FixAllProvider
	{
		public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext) =>
			Task.FromResult<CodeAction?>(null);
	}

	// Writes the marker with a class after it, so the fix adds tokens though its rule is not a token rule.
	private sealed class MarkerClassFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Mark the tree with a class",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);

						return context.Document.WithText(
							SourceText.From(
								$"{UnmarkedTreeAnalyzer.Marker}\nclass Marked {{ }}\n{text}"
							)
						);
					},

					equivalenceKey: "MarkTheTreeWithAClass"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	// Writes the marker and removes the blank line between the members, which ZA0001 wants back.
	private sealed partial class GapClosingFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[UnmarkedTreeAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Close the gap",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);

						string closed = GapBeforeB().Replace(text.ToString(), "}$1$2");

						return context.Document.WithText(
							SourceText.From($"{UnmarkedTreeAnalyzer.Marker}\n{closed}")
						);
					},

					equivalenceKey: "CloseTheGap"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}

		[GeneratedRegex(@"\}(\r?\n)\r?\n(\s+///)", RegexOptions.CultureInvariant)]
		private static partial Regex GapBeforeB();
	}

	// Appends a line on each fix, so the document changes every round and the diagnostic stays.
	// Removes only the reported name and the space after it, whatever the other names of the call.
	private sealed class LoneNameRemovingFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[DiagnosticDescriptors.RemoveRedundantArgumentName.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			TextSpan name = context.Diagnostics[0].Location.SourceSpan;

			context.RegisterCodeFix(
				CodeAction.Create(
					"Remove the lone name",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);

						var removal = new TextChange(
							new TextSpan(name.Start, name.Length + 1),
							string.Empty
						);

						return context.Document.WithText(text.WithChanges(removal));
					},

					equivalenceKey: "RemoveTheLoneName"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}

	private sealed class AlwaysChangingFixProvider : CodeFixProvider
	{
		public override ImmutableArray<string> FixableDiagnosticIds { get; } =
		[AlwaysReportingAnalyzer.Descriptor.Id];

		public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

		public override Task RegisterCodeFixesAsync(CodeFixContext context)
		{
			context.RegisterCodeFix(
				CodeAction.Create(
					"Append a line",

					async cancellationToken =>
					{
						SourceText text = await context.Document.GetTextAsync(cancellationToken);
						return context.Document.WithText(SourceText.From($"{text}\n"));
					},

					equivalenceKey: "AppendALine"
				),

				context.Diagnostics
			);

			return Task.CompletedTask;
		}
	}
#pragma warning restore RS1036, RS1038, RS1041, RS2008
}
