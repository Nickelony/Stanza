using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class SeparateFileHeaderTests
{
	private const string TemplateKey = "file_header_template";

	public static IEnumerable<object[]> Headers { get; } =
	[
		[
			"a line comment above a using",

			"""
				// Copyright (c) Acme.
				using System;
				class C { }
				""",

			"""
				// Copyright (c) Acme.

				using System;
				class C { }
				""",
		],

		[
			"several line comments above a using",

			"""
				// Copyright (c) Acme.
				// Licensed under the MIT license.
				using System;
				class C { }
				""",

			"""
				// Copyright (c) Acme.
				// Licensed under the MIT license.

				using System;
				class C { }
				""",
		],

		[
			"a block comment above a using",

			"""
				/*
				 * Copyright (c) Acme.
				 */
				using System;
				class C { }
				""",

			"""
				/*
				 * Copyright (c) Acme.
				 */

				using System;
				class C { }
				""",
		],

		[
			"a comment above a file-scoped namespace",

			"""
				// Copyright (c) Acme.
				namespace N;
				class C { }
				""",

			"""
				// Copyright (c) Acme.

				namespace N;
				class C { }
				""",
		],

		[
			"a comment above a namespace with a body",

			"""
				// Copyright (c) Acme.
				namespace N
				{
					class C { }
				}
				""",

			"""
				// Copyright (c) Acme.

				namespace N
				{
					class C { }
				}
				""",
		],

		[
			"a comment above an assembly attribute",

			"""
				// Copyright (c) Acme.
				[assembly: System.CLSCompliant(true)]
				class C { }
				""",

			"""
				// Copyright (c) Acme.

				[assembly: System.CLSCompliant(true)]
				class C { }
				""",
		],

		[
			"a comment above a module attribute",

			"""
				// Copyright (c) Acme.
				[module: System.Runtime.CompilerServices.SkipLocalsInit]
				class C { }
				""",

			"""
				// Copyright (c) Acme.

				[module: System.Runtime.CompilerServices.SkipLocalsInit]
				class C { }
				""",
		],

		[
			"a header below leading blank lines",

			"""

				// Copyright (c) Acme.
				using System;
				class C { }
				""",

			"""

				// Copyright (c) Acme.

				using System;
				class C { }
				""",
		],

		[
			"a whitespace line does not end a run of line comments",
			"// Copyright (c) Acme.\n  \n// Licensed MIT.\nusing System;\nclass C { }",
			"// Copyright (c) Acme.\n  \n// Licensed MIT.\n\nusing System;\nclass C { }",
		],

		[
			"a header on a file of one directive",

			"""
				// Copyright (c) Acme.
				using System;
				""",

			"""
				// Copyright (c) Acme.

				using System;
				""",
		],

		[
			"a block comment below the line comments leads the using",

			"""
				// Copyright (c) Acme.
				/* Generated. */
				using System;

				// About the type.
				class C { }
				""",

			"""
				// Copyright (c) Acme.

				/* Generated. */
				using System;

				// About the type.
				class C { }
				""",
		],

		[
			"a line comment below a block comment leads the using",

			"""
				/* Copyright (c) Acme. */
				// Generated.
				using System;
				class C { }
				""",

			"""
				/* Copyright (c) Acme. */

				// Generated.
				using System;
				class C { }
				""",
		],

		[
			"a header below a nullable directive",

			"""
				#nullable enable
				// Copyright (c) Acme.
				using System;
				class C { }
				""",

			"""
				#nullable enable
				// Copyright (c) Acme.

				using System;
				class C { }
				""",
		],

		[
			"a header below a pragma and a conditional",

			"""
				#pragma warning disable CS0618
				#if NET8_0
				#endif
				// Copyright (c) Acme.
				using System;
				class C { }
				""",

			"""
				#pragma warning disable CS0618
				#if NET8_0
				#endif
				// Copyright (c) Acme.

				using System;
				class C { }
				""",
		],
	];

	public static IEnumerable<object[]> LeftAlone { get; } =
	[
		[
			"a header with its blank line",

			"""
				// Copyright (c) Acme.

				using System;
				class C { }
				""",
		],

		[
			"a comment above a type",

			"""
				// The widget of the dialog.
				class C { }
				""",
		],

		[
			"a comment above a type after a using",

			"""
				using System;

				// The widget of the dialog.
				class C { }
				""",
		],

		[
			"a documentation comment above a type",

			"""
				/// <summary>The widget of the dialog.</summary>
				class C { }
				""",
		],

		[
			"a documentation comment above a using",

			"""
				/// <summary>Not a header.</summary>
				using System;
				class C { }
				""",
		],

		[
			"a comment above a global statement",

			"""
				// Start the app.
				System.Console.WriteLine();
				""",
		],

		[
			"a file of only a header",

			"""
				// Copyright (c) Acme.
				""",
		],

		[
			"a comment on the line of the using",

			"""
				/* Copyright */ using System;
				class C { }
				""",
		],

		[
			"a comment that a blank line sets apart from the using",

			"""
				// Copyright (c) Acme.

				// Needed for the type below.
				using System;
				class C { }
				""",
		],

		[
			"a directive between the header and the code",

			"""
				// Copyright (c) Acme.
				#nullable enable
				using System;
				class C { }
				""",
		],

		[
			"a region between the header and the code",

			"""
				// Copyright (c) Acme.
				#region Imports
				using System;
				#endregion
				class C { }
				""",
		],

		[
			"a pragma between the header and the code",

			"""
				// Copyright (c) Acme.
				#pragma warning disable CS0618
				using System;
				class C { }
				""",
		],

		[
			"disabled text above the comments stops the search as for IDE0073",

			"""
				#if NEVER
				junk
				#endif
				// Copyright (c) Acme.
				using System;
				class C { }
				""",
		],

		[
			"a documentation comment below the header",

			"""
				// Copyright (c) Acme.
				/// <summary>Not a header.</summary>
				using System;
				class C { }
				""",
		],

		[
			"a using with no comment",

			"""
				using System;
				class C { }
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(Headers),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheBlankLineIsWrittenBelowTheHeader(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader)
		);

		Assert.HasCount(1, result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(fixedSource, result, name);
	}

	[TestMethod]
	public async Task ACommentAboveAnExternAliasIsAHeader()
	{
		const string source = """
			// Copyright (c) Acme.
			extern alias Legacy;
			class C { }
			""";

		ImmutableArray<Diagnostic> diagnostics = await RoslynTestHarness.RunWithoutCompilingAsync(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader)
		);

		Assert.HasCount(
			1,

			diagnostics.Where(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.SeparateFileHeader.Id
			)
		);
	}

	[TestMethod]
	[DynamicData(
		nameof(LeftAlone),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheFileIsLeftAsWritten(string name, string source)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader)
		);

		Assert.IsEmpty(result.Diagnostics, name);
	}

	[TestMethod]
	public async Task TheHeaderIsTheTemplateExactly()
	{
		const string source = """
			// Copyright (c) Acme.
			// Licensed under the MIT license.
			using System;
			class C { }
			""";

		const string fixedSource = """
			// Copyright (c) Acme.
			// Licensed under the MIT license.

			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(@"Copyright (c) Acme.\nLicensed under the MIT license.")
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ABlockCommentHeaderIsTheTemplateWithoutItsMarks()
	{
		const string source = """
			/*
			 * Copyright (c) Acme.
			 * Licensed under the MIT license.
			 */
			using System;
			class C { }
			""";

		const string fixedSource = """
			/*
			 * Copyright (c) Acme.
			 * Licensed under the MIT license.
			 */

			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),

			analyzerConfigOptions: Template(
				@"Copyright (c) Acme.\r\nLicensed under the MIT license."
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheFileNameStandsWhereThePlaceholderIs()
	{
		const string source = """
			// Copyright (c) Acme. See Test.cs.
			using System;
			class C { }
			""";

		const string fixedSource = """
			// Copyright (c) Acme. See Test.cs.

			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template("Copyright (c) Acme. See {fileName}.")
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ACommentThatIsNotTheTemplateIsLeftToTheIdeRule()
	{
		const string source = """
			// TODO: remove the import.
			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template("Copyright (c) Acme.")
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AHeaderThatHoldsMoreThanTheTemplateIsLeftToTheIdeRule()
	{
		const string source = """
			// Copyright (c) Acme.
			// TODO: remove the import.
			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template("Copyright (c) Acme.")
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ATemplateWithAnotherLineCountIsNoMatch()
	{
		const string source = """
			// Copyright (c) Acme.
			using System;
			class C { }
			""";

		// A trailing line break is a second, empty line, and an empty line at the end is not trimmed.
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(@"Copyright (c) Acme.\n")
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ALoneCarriageReturnOfTheTemplateIsNoLineBreakAsForIde0073()
	{
		const string source = """
			// Copyright (c) Acme.
			// Licensed under the MIT license.
			using System;
			class C { }
			""";

		// IDE0073 splits the template on the line feed and the CRLF pair only, so a lone CR is text of one line.
		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(@"Copyright (c) Acme.\rLicensed under the MIT license.")
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow(
		"/*\n\n Copyright (c) Acme.\n Licensed under the MIT license.\n*/",
		"Copyright (c) Acme.\\nLicensed under the MIT license.",
		1
	)]
	[DataRow(
		"/*\n Copyright (c) Acme.\n Licensed under the MIT license.\n\n*/",
		"Copyright (c) Acme.\\nLicensed under the MIT license.",
		1
	)]
	[DataRow(
		"/* Copyright (c) Acme.\n * Licensed under the MIT license. */",
		"Copyright (c) Acme.\\nLicensed under the MIT license.",
		1
	)]
	[DataRow(
		"/* ********\n * Copyright (c) Acme.\n * Licensed under the MIT license.\n ******** */",
		"Copyright (c) Acme.\\nLicensed under the MIT license.",
		0
	)]
	[DataRow(
		"/* ********\n * Copyright (c) Acme.\n * Licensed under the MIT license.\n ******** */",
		"\\nCopyright (c) Acme.\\nLicensed under the MIT license.\\n",
		1
	)]
	[DataRow(
		"/*\n * Copyright (c) Acme.\n * Licensed under the MIT license.\n */",
		"\\nCopyright (c) Acme.\\nLicensed under the MIT license.\\n",
		0
	)]
	public async Task ABlockIsTrimmedAsAWholeThenLineByLineAsForIde0073(
		string block,
		string template,
		int expectedCount
	)
	{
		string source = block + "\nusing System;\nclass C { }\n";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(template)
		);

		Assert.HasCount(expectedCount, result.Diagnostics);

		// A fix writes one blank line below the block and changes nothing else.
		string fixedSource =
			expectedCount == 0 ? source : block + "\n\nusing System;\nclass C { }\n";

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ABlockCommentLineIsTrimmedOfSpacesAndStars()
	{
		const string source = """
			/*
			 ** Copyright (c) Acme.
			   ***   Licensed under the MIT license.
			 */
			using System;
			class C { }
			""";

		const string fixedSource = """
			/*
			 ** Copyright (c) Acme.
			   ***   Licensed under the MIT license.
			 */

			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(@"Copyright (c) Acme.\nLicensed under the MIT license.")
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("Unset", "Unset")]
	[DataRow("UNSET", "UNSET")]
	[DataRow("  ", "  ")]
	[DataRow("unset", null)]
	[DataRow("", null)]
	public void OnlyTheLowercaseUnsetAndAnEmptyValueAreNoTemplate(string value, string? expected)
	{
		// A Roslyn config parser lowercases the reserved unset and trims a value, so the key is read here as given.
		var options = StanzaOptions.From(
			new FixedConfigOptions(new Dictionary<string, string> { [TemplateKey] = value })
		);

		Assert.AreEqual(expected, options.FileHeaderTemplate);
	}

	[TestMethod]
	[DataRow("unset")]
	[DataRow("")]
	public async Task AnUnsetTemplateTakesAnyPlainComment(string template)
	{
		const string source = """
			// TODO: remove the import.
			using System;
			class C { }
			""";

		const string fixedSource = """
			// TODO: remove the import.

			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateFileHeaderAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader),
			analyzerConfigOptions: Template(template)
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task NoOtherRuleReportsTheGapBelowTheHeader()
	{
		const string source = """
			// Copyright (c) Acme.
			using System;
			class C { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateFileHeader)
		);

		string[] reported =
		[
			.. result
				.Diagnostics.Select(diagnostic => diagnostic.Id)
				.Distinct()
				.Order(System.StringComparer.Ordinal),
		];

		// ZA0019 owns the gap below the import section, and nothing else reports on these lines.
		Assert.AreEqual(
			string.Join(
				",",
				DiagnosticDescriptors.SeparateImportSection.Id,
				DiagnosticDescriptors.SeparateFileHeader.Id
			),

			string.Join(",", reported)
		);
	}

	private static Dictionary<string, string> Template(string value) =>
		new() { [TemplateKey] = value };
}
