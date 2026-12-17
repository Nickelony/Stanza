using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Cli;
using Nickelony.Stanza.Tests.Shared;

using static Nickelony.Stanza.Markup.Tests.MarkupFixtures;
using static Nickelony.Stanza.Markup.Tests.MarkupFormatFixtures;

namespace Nickelony.Stanza.Markup.Tests;

[TestClass]
public sealed class MarkupDiagnosticSelectionTests
{
	[TestMethod]
	public void AnExcludedRuleWritesNoFix()
	{
		using TempDirectory directory = new();
		_ = directory.Write("sample.xml", LineFeed(Source));

		RunResult result = Run(
			directory,
			"format",
			"--exclude-diagnostics",
			"ZA2001",
			"sample.xml"
		);

		Assert.AreEqual(0, result.ExitCode, result.Error);
		Assert.AreEqual(LineFeed(Source), directory.Read("sample.xml"));
	}

	[TestMethod]
	public void FilteringTheCommentedRuleLeavesItInChargeOfItsGap()
	{
		using TempDirectory directory = new();

		const string source = "<root>\n<a/>\n<!-- two -->\n<b/>\n\n<?note three?>\n<c/>\n</root>";

		const string fixedSource =
			"<root>\n<a/>\n\n<!-- two -->\n<b/>\n\n<?note three?>\n<c/>\n</root>";

		_ = directory.Write("sample.xml", source);

		_ = directory.Write(
			".editorconfig",

			EditorConfig(
				"[*.xml]\ndotnet_diagnostic.ZA2003.severity = warning\ndotnet_diagnostic.ZA2004.severity = warning\n"
			)
		);

		RunResult tight = Run(directory, "format", "--diagnostics=ZA2003", "sample.xml");

		Assert.AreEqual(0, tight.ExitCode, tight.Error);
		Assert.AreEqual(source, directory.Read("sample.xml"));

		RunResult commented = Run(directory, "format", "--diagnostics=ZA2004", "sample.xml");

		Assert.AreEqual(0, commented.ExitCode, commented.Error);
		Assert.AreEqual(fixedSource, directory.Read("sample.xml"));
		Assert.AreEqual(0, Run(directory, "check", "--strict", "sample.xml").ExitCode);
	}

	[TestMethod]
	public void AnExcludedRuleLeavesNoFindingToACheck()
	{
		using TempDirectory directory = new();
		_ = directory.Write("sample.xml", LineFeed(Source));

		RunResult result = Run(
			directory,
			"check",
			"--strict",
			"--exclude-diagnostics=ZA2001",
			"sample.xml"
		);

		Assert.AreEqual(0, result.ExitCode, result.Output);
	}

	[TestMethod]
	public void AnExcludedRuleLeavesTheFixesOfTheOthers()
	{
		using TempDirectory directory = new();
		_ = directory.Write("sample.xml", LineFeed(Source));

		RunResult result = Run(
			directory,
			"format",
			"--exclude-diagnostics",
			"ZA2006,CA1822",
			"sample.xml"
		);

		Assert.AreEqual(0, result.ExitCode, result.Error);
		Assert.AreEqual(LineFeed(Formatted), directory.Read("sample.xml"));
	}

	[TestMethod]
	public void ADiagnosticsListReportsThoseRulesAlone()
	{
		using TempDirectory directory = new();
		_ = directory.Write("sample.xml", LineFeed(Source));

		RunResult listed = Run(
			directory,
			"check",
			"--format",
			"msbuild",
			"--diagnostics",
			"ZA2001",
			"sample.xml"
		);

		Assert.AreEqual(1, listed.ExitCode);
		Assert.Contains("warning ZA2001", listed.Output);

		RunResult other = Run(
			directory,
			"check",
			"--format",
			"msbuild",
			"--diagnostics",
			"ZA2006",
			"sample.xml"
		);

		Assert.AreEqual(0, other.ExitCode, other.Output);
		Assert.AreEqual(string.Empty, other.Output);
	}

	[TestMethod]
	public void ARepeatedOptionAddsItsIds()
	{
		Assert.IsTrue(
			MarkupCommandLine.TryParse(
				[
					"check",
					"--exclude-diagnostics",
					" , ZA2001, ZA2002, ",
					"--exclude-diagnostics",
					"CA1822",
					"a.xml",
				],

				out MarkupCommandLine? line,
				out string? error
			),

			error
		);

		Assert.AreSequenceEqual(["ZA2001", "ZA2002", "CA1822"], line.ExcludedRules);
		Assert.IsEmpty(line.OnlyRules);
	}

	[TestMethod]
	[DataRow("--exclude-diagnostics", "ZA")]
	[DataRow("--exclude-diagnostics", "2001")]
	[DataRow("--diagnostics", "ZA2001 ZA2002")]
	[DataRow("--diagnostics", "ZA-2001")]
	public void AWordThatIsNoIdIsRefused(string option, string value)
	{
		Assert.IsFalse(
			MarkupCommandLine.TryParse(["check", option, value, "a.xml"], out _, out string? error)
		);

		Assert.Contains($"the {option} option lists '", error);
		Assert.Contains("which is not a diagnostic ID such as ZA2001.", error);
	}

	[TestMethod]
	[DataRow("check", "--diagnostics", " ")]
	[DataRow("format", "--diagnostics", ",")]
	[DataRow("check", "--exclude-diagnostics", " , , ")]
	[DataRow("format", "--exclude-diagnostics", "\t")]
	public void EachDiagnosticListNeedsAnIdBeforeTheRunStarts(
		string command,
		string option,
		string value
	)
	{
		using TempDirectory directory = new();
		string source = LineFeed(Source);
		_ = directory.Write("sample.xml", source);

		RunResult first = Run(directory, command, "sample.xml", option, value);

		Assert.AreEqual(source, directory.Read("sample.xml"));
		Assert.AreEqual(2, first.ExitCode, first.Error);
		Assert.Contains(option, first.Error);

		RunResult repeated = Run(
			directory,
			command,
			"sample.xml",
			option,
			"CA1822",
			$"{option}={value}"
		);

		Assert.AreEqual(source, directory.Read("sample.xml"));
		Assert.AreEqual(2, repeated.ExitCode, repeated.Error);
		Assert.Contains(option, repeated.Error);
	}

	[TestMethod]
	public void AnEmptyListIsAMissingValue()
	{
		Assert.IsFalse(
			MarkupCommandLine.TryParse(
				["check", "--exclude-diagnostics=", "a.xml"],
				out _,
				out string? error
			)
		);

		Assert.AreEqual("the --exclude-diagnostics option needs a value.", error);
	}
}
