using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class ResetBlankLinesTests
{
	private static IReadOnlyDictionary<string, ReportDiagnostic> RuleOnly { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.ResetBlankLines);

	private static async Task AssertResetAsync(string source, string fixedSource)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<ResetBlankLinesAnalyzer>(
			source,
			RuleOnly
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);

		// A second reset of its own output changes nothing.
		AnalyzerRunResult again = await RoslynTestHarness.ReportAsync<ResetBlankLinesAnalyzer>(
			fixedSource,
			RuleOnly
		);

		Assert.IsEmpty(again.Diagnostics);
	}

	[TestMethod]
	public async Task EveryBlankLineBetweenMembersAndStatementsIsRemoved()
	{
		const string source = """
			using System;

			namespace Sample;


			internal sealed class Sample
			{

				private int _total;

				private int _count;


				public void Run()
				{

					_total++;

					_count++;

					Console.WriteLine(_total + _count);

				}

			}
			""";

		const string fixedSource = """
			using System;
			namespace Sample;
			internal sealed class Sample
			{
				private int _total;
				private int _count;
				public void Run()
				{
					_total++;
					_count++;
					Console.WriteLine(_total + _count);
				}
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task BlankLinesBesideDirectivesAndRegionMarkersAreRemoved()
	{
		const string source = """
			internal sealed class Sample
			{
				#region Fields

				private int _total;

				#endregion

				#pragma warning disable CS0414

				private int _count = 0;

				#pragma warning restore CS0414

			#if !NEVER

				private int _debug;

			#endif
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				#region Fields
				private int _total;
				#endregion
				#pragma warning disable CS0414
				private int _count = 0;
				#pragma warning restore CS0414
			#if !NEVER
				private int _debug;
			#endif
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task BlankLinesInsideStringsBlockCommentsAndDisabledCodeStay()
	{
		const string source = """"
			internal sealed class Sample
			{
				private const string Verbatim = @"first

			second";

				private const string Raw = """
					first

					second
					""";

				private int _total; /* first

				second */

			#if NEVER
				private int _never;

				private int _gone;
			#endif

				private int _count;
			}
			"""";

		// A comment that starts after code counts as a trailing comment to its last line.
		const string fixedSource = """"
			internal sealed class Sample
			{
				private const string Verbatim = @"first

			second";
				private const string Raw = """
					first

					second
					""";
				private int _total; /* first

				second */
			#if NEVER
				private int _never;

				private int _gone;
			#endif
				private int _count;
			}
			"""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task ABlockCommentThatStartsOnItsOwnLineCountsToItsLastLine()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;

				/* first
				   second */

				private int _count; /* first
				   second */

				private int _last;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private int _total;

				/* first
				   second */

				private int _count; /* first
				   second */
				private int _last;
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task ABlockCommentAfterAnotherCommentOnItsLineCountsToItsLastLine()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;

				/* a */ /* b
				   c */

				private int _count;
			}
			""";

		await AssertResetAsync(source, source);
	}

	[TestMethod]
	public async Task OneBlankLineStaysBetweenTwoImportDirectives()
	{
		const string source = """
			global using System.Text;


			using System;
			using System.Linq;


			using static System.Math;

			namespace Sample;

			internal sealed class Sample
			{
			}
			""";

		const string fixedSource = """
			global using System.Text;

			using System;
			using System.Linq;

			using static System.Math;
			namespace Sample;
			internal sealed class Sample
			{
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	[DataRow("\u0085")]
	[DataRow("\u2028")]
	[DataRow("\u2029")]
	public async Task TheLineBelowALineSeparatorIsNoBlankLine(string separator)
	{
		string source =
			$"internal sealed class Sample\n{{\n\t// A note.{separator}\n\n\n\tprivate int _total;{separator}\n\n\tprivate int _count;\n}}\n";

		string fixedSource =
			$"internal sealed class Sample\n{{\n\t// A note.{separator}\n\n\tprivate int _total;{separator}\n\tprivate int _count;\n}}\n";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task OneBlankLineStaysAboveAndBelowACommentOnlyLine()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;

				// The counters below.

				private int _count;

				/// <summary>The last one.</summary>
				private int _last;

				private int _first; // A trailing comment.

				private int _second;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private int _total;

				// The counters below.

				private int _count;

				/// <summary>The last one.</summary>
				private int _last;
				private int _first; // A trailing comment.
				private int _second;
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task ADetachedRunOfCommentsKeepsItsBlankLineOnEachSide()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;

				// A note on the class,
				// which runs over two lines,
				// and a third.

				private int _count;
			}
			""";

		await AssertResetAsync(source, source);
	}

	[TestMethod]
	public async Task ABlankLineBetweenTwoCommentLinesStays()
	{
		const string source = """
			internal sealed class Sample
			{
				// The first note.

				// The second note.
				private int _total;
			}
			""";

		await AssertResetAsync(source, source);
	}

	[TestMethod]
	public async Task SeveralBlankLinesBesideACommentShrinkToOne()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;



				/* A block comment
				   on two lines. */


				private int _count;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private int _total;

				/* A block comment
				   on two lines. */

				private int _count;
			}
			""";

		await AssertResetAsync(source, fixedSource);
	}

	[TestMethod]
	public async Task ACommentThatTouchesTheCodeBelowGetsNoBlankLine()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _total;
				// The count.
				private int _count;
			}
			""";

		await AssertResetAsync(source, source);
	}

	[TestMethod]
	public async Task BlankLinesAtTheStartAndTheEndOfTheFileAreRemoved()
	{
		const string source = """


			// A header.
			internal sealed class Sample
			{
			}
			// A footer.


			""";

		const string fixedSource = """
			// A header.
			internal sealed class Sample
			{
			}
			// A footer.

			""";

		await AssertResetAsync(source, fixedSource);
	}
}
