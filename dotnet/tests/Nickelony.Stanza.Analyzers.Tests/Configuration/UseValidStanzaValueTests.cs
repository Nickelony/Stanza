using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Configuration;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Analyzers.Tests.Configuration;

[TestClass]
public sealed class UseValidStanzaValueTests
{
	private const string Source = "internal sealed class Sample { }\n";

	[TestMethod]
	public async Task NoReportEscapesWhenAllFirstTokensAreHidden()
	{
		ImmutableArray<Diagnostic> diagnostics = await ConfigurationFixture.ReportAsync(
			analyzer: new UseValidStanzaValueAnalyzer(),
			globalConfig: "is_global = true",
			editorConfig: "root = true\n[*.cs]\nstanza_max_parameters = abc\n",

			paths:
			[
				("/A.cs", "#line hidden\nclass A { }"),
				("/B.cs", "#pragma warning disable ZA1102\n" + Source),
			]
		);

		Assert.IsEmpty(diagnostics);
	}

	[TestMethod]
	[DataRow("#line hidden\nclass A { }", Source)]
	[DataRow("[System.CodeDom.Compiler.GeneratedCode(\"x\", \"1\")] class A { }", Source)]
	[DataRow("#pragma warning disable ZA1\\u003102, ZA1\\u003101\nclass A { }", Source)]
	[DataRow(
		"#line hidden\nclass A { }",
		ConfigurationFixture.OrdinaryPart + ConfigurationFixture.GeneratedPart
	)]
	[DataRow(
		"#pragma warning disable ZA1101, ZA1102\nclass A { }",
		ConfigurationFixture.OrdinaryPart + ConfigurationFixture.GeneratedPart
	)]
	[DataRow(ConfigurationFixture.GeneratedPart, ConfigurationFixture.OrdinaryPart)]
	[DataRow(ConfigurationFixture.GeneratedPart + ConfigurationFixture.OrdinaryPart, Source)]
	public async Task AHiddenFirstTokenLeavesTheReportToTheNextFile(string hidden, string visible)
	{
		ImmutableArray<Diagnostic> diagnostics = await ConfigurationFixture.ReportAsync(
			analyzer: new UseValidStanzaValueAnalyzer(),
			globalConfig: "is_global = true",
			editorConfig: "root = true\n[*.cs]\nstanza_max_parameters = abc\n",
			paths: [("/A.cs", hidden), ("/B.cs", visible)]
		);

		Assert.AreEqual("/B.cs", Assert.ContainsSingle(diagnostics).Location.GetLineSpan().Path);
	}

	[TestMethod]
	public async Task ARejectedValueNamesItsKeyAndRangeOnceAtTheFirstToken()
	{
		AnalyzerRunResult result = await ReportAsync(
			new Dictionary<string, string>
			{
				["stanza_max_parameters"] = " abc ; too many",
				["stanza_max_arameters"] = "abc",
				["indent_size"] = "bogus",
				["max_line_length"] = "off",
				["tab_width"] = "wide",
			}
		);

		Diagnostic diagnostic = Assert.ContainsSingle(result.Diagnostics);

		Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual("/Test.cs", diagnostic.Location.GetLineSpan().Path);

		Assert.AreEqual(
			"internal",
			diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
		);

		Assert.AreEqual(
			"Correct the value of 'stanza_max_parameters' set to 'abc': not a whole number from 0 to 1000, so the default applies",
			Message(diagnostic)
		);

		Assert.Contains(WellKnownDiagnosticTags.CompilationEnd, diagnostic.Descriptor.CustomTags);
	}

	[TestMethod]
	public async Task EveryRestrictedKeyRejectsAnUnusableValueAndTheFreeWordListAcceptsIt()
	{
		var keys = OptionKeys.Known.ToDictionary(key => key, _ => "bad value");

		AnalyzerRunResult result = await ReportAsync(keys);

		string[] expected =
		[
			.. keys
				.Keys.Where(key => key != OptionKeys.DocWeakLineEndWords)
				.Order(StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(
			expected,
			[.. result.Diagnostics.Select(diagnostic => Message(diagnostic).Split('\'')[1])]
		);
	}

	[TestMethod]
	public async Task WholeValueNoneClearsEveryListAndUnsetResetsEveryKey()
	{
		Dictionary<string, string> lists = new()
		{
			["stanza_assertion_roots"] = " NonE ",
			["stanza_guard_roots"] = " NONE ",
			["stanza_receiver_roots"] = "None",
			["stanza_doc_weak_line_end_words"] = " none ",
			["stanza_doc_lowercase_words"] = " NONe ",
			["stanza_doc_langwords"] = " None ",
			["stanza_markup_separated_elements"] = " nONE ",
			["stanza_format_report_only"] = " nONe ",
		};

		Assert.IsEmpty((await ReportAsync(lists)).Diagnostics);

		Assert.IsEmpty(
			(
				await ReportAsync(OptionKeys.Known.ToDictionary(key => key, _ => " UnSet "))
			).Diagnostics
		);
	}

	[TestMethod]
	public async Task SpecialNamesSeparatorsAndLimitsPassAsTheReadersTakeThem()
	{
		AnalyzerRunResult result = await ReportAsync(
			new Dictionary<string, string>
			{
				["stanza_assertion_roots"] = " None, ",
				["stanza_guard_roots"] = " , Δelta, _guard, class ",
				["stanza_receiver_roots"] = "db, *",
				["stanza_markup_profile"] = "MSBUILD",
				["stanza_markup_scope"] = "Containers",
				["stanza_markup_doc_reprint"] = "cleanup",

				["stanza_markup_separated_elements"] =
					"ui:Separator, None, A\u00b7B, e\u0301, e\u0301:A\u00b7B",

				["stanza_doc_lowercase_words"] = "iPhone, none",
				["stanza_doc_langwords"] = "null, TRUE, Default",
				["stanza_doc_indent_size"] = "Tab # indent",
				["stanza_max_line_length"] = "+1000",
				["stanza_doc_max_line_length"] = "0",
				["stanza_survey"] = "true",
				["stanza_format_report_only"] = "ca1822, MS_TEST123\tIDE0005 # comment",
				["stanza_named_argument_literals"] = "BOOL",
			}
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[DataRow("stanza_max_parameters", "-1", "whole number")]
	[DataRow("stanza_max_line_length", "1001", "ignored")]
	[DataRow("stanza_doc_indent_size", "65", "64")]
	[DataRow("stanza_multi_line_member_part", "all", "either")]
	[DataRow("stanza_survey", "on", "true")]
	[DataRow("stanza_assertion_roots", "Check, NUnit.Assert", "NUnit.Assert")]
	[DataRow("stanza_guard_roots", "*", "single name")]
	[DataRow("stanza_receiver_roots", "ok, db.Log", "db.Log")]
	[DataRow("stanza_doc_langwords", "true, None, wrong", "'None' is not")]
	[DataRow("stanza_doc_lowercase_words", "foo, None,", "'None' is not")]
	[DataRow("stanza_markup_separated_elements", "\u0301bad:Tag", "element name")]
	[DataRow("stanza_markup_separated_elements", "ui:\u00b7bad", "element name")]
	[DataRow("stanza_markup_separated_elements", "None,ui::Tag", "ui::Tag")]
	[DataRow("stanza_format_report_only", "None, CA1822", "diagnostic ID")]
	[DataRow("stanza_format_report_only", "ZA0206:warning", "diagnostic ID")]
	public async Task ARejectedEntryExplainsTheFailure(string key, string value, string reason)
	{
		AnalyzerRunResult result = await ReportAsync(
			new Dictionary<string, string> { [key] = value }
		);

		Assert.Contains(reason, Message(Assert.ContainsSingle(result.Diagnostics)));
	}

	[TestMethod]
	public async Task ALongInvalidWordIsQuotedWithinABound()
	{
		AnalyzerRunResult result = await ReportAsync(
			new Dictionary<string, string> { ["stanza_doc_langwords"] = new string('a', 100000) }
		);

		string message = Message(Assert.ContainsSingle(result.Diagnostics));

		Assert.Contains("...", message);
		Assert.IsLessThan(600, message.Length);
	}

	[TestMethod]
	public async Task OnlyEffectiveValuesReportOncePerKeyAndValueAtTheFirstVisibleFileInPathOrder()
	{
		ImmutableArray<Diagnostic> diagnostics = await ConfigurationFixture.ReportAsync(
			analyzer: new UseValidStanzaValueAnalyzer(),
			globalConfig: "is_global = true\nstanza_max_parameters = overridden\n",

			editorConfig: """
			root = true

			[*.md]
			stanza_max_ternary_operators = ignored

			[*.cs]
			Stanza_Max_Parameters = zzz

			[C.cs]
			stanza_max_parameters = aaa

			[D.cs]
			stanza_max_parameters = unset

			[E.cs]
			stanza_max_parameters = 5
			""",

			paths:
			[
				("/E.cs", Source),
				("/C.cs", Source),
				("/D.cs", Source),
				("/B.cs", Source),
				("/A.cs", "#pragma warning disable ZA1102\n" + Source),
				("/0.g.cs", Source),
			]
		);

		Assert.HasCount(2, diagnostics);
		Assert.Contains("'aaa'", Message(diagnostics[0]));
		Assert.AreEqual("/C.cs", diagnostics[0].Location.GetLineSpan().Path);
		Assert.Contains("'zzz'", Message(diagnostics[1]));
		Assert.AreEqual("/B.cs", diagnostics[1].Location.GetLineSpan().Path);
	}

	[TestMethod]
	public async Task AGlobalValueReachesTheFilesThatKeepItAndAHiddenValueStaysHidden()
	{
		ImmutableArray<Diagnostic> diagnostics = await ConfigurationFixture.ReportAsync(
			analyzer: new UseValidStanzaValueAnalyzer(),
			globalConfig: "is_global = true\nstanza_max_parameters = abc\n",
			editorConfig: "root = true\n[A.cs]\nstanza_doc_indent_size = 100\n",

			paths:
			[
				("/A.cs", "#pragma warning disable\n" + Source),
				("/B.cs", "#pragma warning disable\n#pragma warning restore ZA1102\n" + Source),
			]
		);

		Diagnostic diagnostic = Assert.ContainsSingle(diagnostics);

		Assert.Contains("stanza_max_parameters", Message(diagnostic));
		Assert.AreEqual("/B.cs", diagnostic.Location.GetLineSpan().Path);
	}

	[TestMethod]
	[DataRow("ZA1102")]
	[DataRow("dotnet_analyzer_diagnostic.category-Stanza.Configuration.severity")]
	public async Task ASeverityOfNoneDisablesTheCheck(string severity)
	{
		AnalyzerRunResult result = await RoslynTestHarness.ReportAsync(
			Source,

			new RunOptions([new UseValidStanzaValueAnalyzer()])
			{
				AnalyzerConfigOptions = new Dictionary<string, string>
				{
					["stanza_max_blank_lines"] = "-1",
				},

				TreeOptions = new Dictionary<string, ReportDiagnostic>
				{
					[severity] = ReportDiagnostic.Suppress,
				},
			}
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	private static string Message(Diagnostic diagnostic) =>
		diagnostic.GetMessage(CultureInfo.InvariantCulture);

	private static Task<AnalyzerRunResult> ReportAsync(IReadOnlyDictionary<string, string> keys)
	{
		return RoslynTestHarness.ReportAsync(
			Source,
			new RunOptions([new UseValidStanzaValueAnalyzer()]) { AnalyzerConfigOptions = keys }
		);
	}
}
