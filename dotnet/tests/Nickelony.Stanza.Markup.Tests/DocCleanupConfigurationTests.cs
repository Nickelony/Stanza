using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Configuration;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Formatting;
using Nickelony.Stanza.Tests.Shared;

using static Nickelony.Stanza.Markup.Tests.MarkupFormatFixtures;

namespace Nickelony.Stanza.Markup.Tests;

[TestClass]
public sealed class DocCleanupConfigurationTests
{
	[TestMethod]
	public void AKeywordInsideAPrefixedSummaryTakesThePeriodOnTheFirstPass()
	{
		string source = Member("<d:summary xmlns:d='urn:d'>Returns null</d:summary>");

		string expected = Member(
			"<d:summary xmlns:d='urn:d'>Returns <d:see langword=\"null\"/>.</d:summary>"
		);

		MarkupFormatResult result = FormatFromConfiguration(source, string.Empty, "cleanup");

		Assert.AreEqual(expected, result.Text);
		Assert.IsFalse(FormatFromConfiguration(result.Text, string.Empty, "cleanup").HasEdits);
	}

	[TestMethod]
	[DataRow("Returns <c>true</c>", "Returns <see langword=\"true\"/>.")]
	[DataRow("Returns <c>false</c>", "Returns <see langword=\"false\"/>.")]
	[DataRow("Returns <c>default</c>", "Returns <see langword=\"default\"/>.")]
	[DataRow("Returns <c>null</c>", "Returns <c>null</c>")]
	[DataRow("Returns true null values", "Returns true <see langword=\"null\"/> values.")]
	[DataRow("Returns True null values", "Returns True <see langword=\"null\"/> values.")]
	[DataRow("Returns false null values", "Returns false <see langword=\"null\"/> values.")]
	[DataRow("Otherwise false null values", "Otherwise false <see langword=\"null\"/> values.")]
	[DataRow("Returns true positives", "Returns true positives.")]
	[DataRow(
		"Returns true if null",
		"Returns <see langword=\"true\"/> if <see langword=\"null\"/>."
	)]
	[DataRow("Returns true, null", "Returns <see langword=\"true\"/>, <see langword=\"null\"/>.")]
	[DataRow("value.null", "Value.<see langword=\"null\"/>.")]
	[DataRow(
		"Returns <see title='a langword=example'/>",
		"Returns <see title='a langword=example'/>"
	)]
	[DataRow("Returns <see xlangword='true'/>", "Returns <see xlangword='true'/>")]
	[DataRow("Returns <see langword = 'true'/>", "Returns <see langword = 'true'/>.")]
	public void TheCapitalAndPeriodFollowTheFinalKeywordMarkup(string input, string expected)
	{
		const string config =
			"stanza_max_line_length = 100\nstanza_doc_langwords = null,true,false,default\n";

		MarkupFormatResult once = FormatFromConfiguration(
			Member($"<summary>{input}</summary>"),
			config,
			"cleanup"
		);

		Assert.AreEqual(Member($"<summary>{expected}</summary>"), once.Text);
		Assert.IsFalse(FormatFromConfiguration(once.Text, config, "cleanup").HasEdits);
	}

	[TestMethod]
	[DataRow(
		"Returns true\n\nThis clears it.",
		"Returns <see langword=\"true\"/>.",
		"This clears it."
	)]
	[DataRow(
		"Returns false\n\nnull",
		"Returns <see langword=\"false\"/>.",
		"<see langword=\"null\"/>."
	)]
	[DataRow(
		"Returns true\n\n<see langword='null'/>",
		"Returns <see langword=\"true\"/>.",
		"<see langword='null'/>."
	)]
	[DataRow(
		"<b>Result</b>\n\ntrue if bound",
		"<b>Result</b>",
		"<see langword=\"true\"/> if bound."
	)]
	[DataRow(
		"<para>Result</para> false if missing",
		"Result.",
		"<see langword=\"false\"/> if missing."
	)]
	[DataRow("Returns\n\ntrue", "Returns.", "true.")]
	public void KeywordPhrasesStayWithinTheParagraphsTheFirstPassWrites(
		string input,
		string first,
		string second
	)
	{
		const string config = "stanza_doc_langwords = null,true,false,default\n";

		string source = Member($"<summary>{input}</summary>");

		string fixedSource = Member(
			$"<summary>\n  <para>\n  {first}\n  </para>\n  <para>\n  {second}\n  </para>\n  </summary>"
		);

		MarkupFormatResult once = FormatFromConfiguration(source, config, "cleanup");

		Assert.AreEqual(fixedSource, once.Text);
		Assert.IsFalse(FormatFromConfiguration(once.Text, config, "cleanup").HasEdits);
	}

	[TestMethod]
	[DataRow("members", 120)]
	[DataRow("members", 20)]
	[DataRow("cleanup", 120)]
	[DataRow("cleanup", 20)]
	public void AListKeepsTheBlankLineInsideAnInlineElement(string mode, int width)
	{
		string config = $"stanza_max_line_length = {width}\n";

		string source = Member(
			"<summary><list><item><b><i>one\n  \n  two</i></b></item></list></summary>"
		);

		MarkupFormatResult result = FormatFromConfiguration(source, config, mode);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);

		string single = source.Replace("\n  \n", "\n");

		Assert.Contains(
			"<b><i>one two</i></b>",
			FormatFromConfiguration(single, config, mode).Text
		);
	}

	[TestMethod]
	[DataRow("members")]
	[DataRow("cleanup")]
	public void AnInlinePhraseKeepsTheSpacesOfEachCodeSpan(string mode)
	{
		string source = Member(
			"<summary>Try   <b title='``'>a   <i>`x   y`   `z\t w`</i>   b</b>.</summary>"
		);

		string expected = Member(
			"<summary>Try <b title='``'>a <i>`x   y` `z\t w`</i> b</b>.</summary>"
		);

		MarkupFormatResult result = FormatFromConfiguration(source, string.Empty, mode);

		Assert.AreEqual(expected, result.Text);
		Assert.IsFalse(FormatFromConfiguration(result.Text, string.Empty, mode).HasEdits);
	}

	[TestMethod]
	[DataRow("members")]
	[DataRow("cleanup")]
	public void AnInheritedPreserveWithTrailingSpaceLeavesTheMemberAsWritten(string mode)
	{
		string source =
			"<root xml:space='preserve '>" + Member("<summary>A   B</summary>") + "</root>";

		MarkupFormatResult result = FormatFromConfiguration(source, string.Empty, mode);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);
	}

	[TestMethod]
	public void TheSeverityLinesDriveTheCleanUpsOfAFile()
	{
		string source = Member("<summary>alpha beta gamma</summary>");
		string period = "dotnet_diagnostic.ZA0911.severity = warning\n";

		Assert.Contains("gamma.", FormatFromConfiguration(source, period).Text);
		Assert.DoesNotContain("gamma.", FormatFromConfiguration(source, string.Empty).Text);
	}

	[TestMethod]
	public void TheSeverityLineDrivesTheCapitalOfAFile()
	{
		string source = Member("<summary>alpha beta gamma</summary>");
		string capital = "dotnet_diagnostic.ZA0910.severity = warning\n";

		Assert.Contains("Alpha", FormatFromConfiguration(source, capital).Text);
		Assert.DoesNotContain("Alpha", FormatFromConfiguration(source, string.Empty).Text);
	}

	[TestMethod]
	public void TheKeywordKeyListsTheWordsTheCapitalLeavesAlone()
	{
		string source = Member("<summary>true if found</summary>");
		string capital = "dotnet_diagnostic.ZA0910.severity = warning\n";

		Assert.Contains("True if", FormatFromConfiguration(source, capital).Text);

		Assert.Contains(
			"true if",
			FormatFromConfiguration(source, capital + "stanza_doc_langwords = null, true\n").Text
		);
	}

	[TestMethod]
	public void TheLowercaseWordsKeyListsTheWordsTheCapitalLeavesAlone()
	{
		string source = Member("<summary>npm restores git, and git: reads.</summary>");
		string capital = "dotnet_diagnostic.ZA0910.severity = warning\n";

		Assert.Contains("Npm restores", FormatFromConfiguration(source, capital).Text);

		Assert.Contains(
			"Npm restores",
			FormatFromConfiguration(source, capital + "stanza_doc_lowercase_words = none\n").Text
		);

		Assert.Contains(
			"Npm restores",
			FormatFromConfiguration(source, capital + "stanza_doc_lowercase_words = git\n").Text
		);

		Assert.Contains(
			"npm restores",

			FormatFromConfiguration(
				source,
				capital + "stanza_doc_lowercase_words = git, npm\n"
			).Text
		);

		// The key alone, with no capital rule enabled, changes nothing.
		Assert.Contains(
			"npm restores",
			FormatFromConfiguration(source, "stanza_doc_lowercase_words = git\n").Text
		);
	}

	[TestMethod]
	public void TheTextAfterAParagraphMarkerOpensAParagraphOfItsOwn()
	{
		string source = Member("<remarks>\n    <para>First.</para>\n    Second.\n  </remarks>");

		Assert.AreEqual(
			Member(
				"<remarks>\n  <para>\n  First.\n  </para>\n  <para>\n  Second.\n  </para>\n  </remarks>"
			),

			FormatFromConfiguration(source, string.Empty).Text
		);
	}

	[TestMethod]
	public void ARealBreakIsMarkedThoughABlankLineTrailsTheText()
	{
		string source = Member("<remarks>\n    First.\n\n    Second.\n\n  </remarks>");

		Assert.AreEqual(
			Member(
				"<remarks>\n  <para>\n  First.\n  </para>\n  <para>\n  Second.\n  </para>\n  </remarks>"
			),

			FormatFromConfiguration(source, string.Empty).Text
		);
	}

	[TestMethod]
	public void AnElementWithAnEndTagAndNoContentDoesNotStopTheReprint()
	{
		string text = FormatFromConfiguration(
			Member("<summary>alpha <c></c> beta</summary>\n  <param name=\"x\"></param>"),
			"dotnet_diagnostic.ZA0911.severity = warning\n"
		).Text;

		Assert.Contains("alpha <c></c> beta.", text);
		Assert.Contains("<param name=\"x\"></param>", text);
	}

	[TestMethod]
	public void ANonBreakingSpaceIsTextRatherThanWhitespace()
	{
		const char space = (char)0xA0;
		string source = Member($"<remarks>Use <b>a{space}b</b> now{space}</remarks>");

		string text = FormatFromConfiguration(
			source,
			"dotnet_diagnostic.ZA0911.severity = warning\n"
		).Text;

		Assert.Contains($"<b>a{space}b</b>", text);
		Assert.DoesNotContain("now.", text);
	}

	[TestMethod]
	public void TheCleanupValueAppliesTheCleanUpsOfTheStanzaLevel()
	{
		string source = Member("<summary>alpha <c></c> beta</summary>");
		string text = FormatFromConfiguration(source, string.Empty, "cleanup").Text;

		Assert.Contains("Alpha <c/> beta.", text);
		Assert.Contains("alpha <c></c> beta", FormatFromConfiguration(source, string.Empty).Text);
	}

	[TestMethod]
	public void ACleanUpSetToNoneStaysOffUnderTheCleanupValue()
	{
		string source = Member("<summary>alpha beta</summary>");

		string text = FormatFromConfiguration(
			source,
			"dotnet_diagnostic.ZA0911.severity = none\n",
			"cleanup"
		).Text;

		Assert.Contains("Alpha beta", text);
		Assert.DoesNotContain("beta.", text);
	}

	// The Stanza level names each clean-up, so in the build a bulk line reaches none of them.
	[TestMethod]
	[DataRow("dotnet_analyzer_diagnostic.severity = none\n")]
	[DataRow("dotnet_analyzer_diagnostic.category-Stanza.Layout.severity = none\n")]
	[DataRow(
		"dotnet_analyzer_diagnostic.category-Stanza.Layout.severity = bogus\ndotnet_analyzer_diagnostic.severity = none\n"
	)]
	[DataRow(
		"dotnet_analyzer_diagnostic.category-Stanza.Layout.severity = none\ndotnet_diagnostic.ZA0911.severity = warning\n"
	)]
	public void ABulkNoneLineLeavesTheCleanUpsOn(string lines)
	{
		string text = FormatFromConfiguration(
			Member("<summary>alpha beta</summary>"),
			lines,
			"cleanup"
		).Text;

		Assert.Contains("Alpha", text);
		Assert.Contains("beta.", text);
	}

	// ZA0911 ships off, so the line that asks for its shipped setting keeps it off, as it does in the build.
	[TestMethod]
	public void ADefaultSeverityKeepsACleanUpOff()
	{
		string text = FormatFromConfiguration(
			Member("<summary>alpha beta</summary>"),
			"dotnet_diagnostic.ZA0911.severity = default\n",
			"cleanup"
		).Text;

		Assert.Contains("Alpha", text);
		Assert.DoesNotContain("beta.", text);
	}

	// At the Stanza level a bulk key leaves the rule on, but its own default line restores the shipped state.
	[TestMethod]
	[DataRow("dotnet_diagnostic.ZA0909.severity = default\n", false)]
	[DataRow("dotnet_diagnostic.ZA0909.severity = none\n", false)]
	[DataRow("dotnet_diagnostic.ZA0909.severity = suggestion\n", true)]
	[DataRow("dotnet_analyzer_diagnostic.severity = none\n", true)]
	[DataRow("dotnet_analyzer_diagnostic.category-Stanza.Layout.severity = none\n", true)]
	[DataRow(
		"dotnet_analyzer_diagnostic.category-Stanza.Layout.severity = bogus\ndotnet_analyzer_diagnostic.severity = none\n",
		true
	)]
	public void TheSelfClosingTagCleanUpIsDecidedByItsOwnLine(string lines, bool selfClosing)
	{
		string text = FormatFromConfiguration(
			Member("<summary>alpha <c></c> beta.</summary>"),
			lines,
			"cleanup"
		).Text;

		Assert.AreEqual(selfClosing, text.Contains("Alpha <c/> beta.", StringComparison.Ordinal));

		Assert.AreEqual(
			!selfClosing,
			text.Contains("Alpha <c></c> beta.", StringComparison.Ordinal)
		);
	}

	[TestMethod]
	public void AnEnabledSpacedSlashWinsOverTheTightSlashOfTheCleanupValue()
	{
		string source = Member("<summary>Use <see cref=\"X\" /> now.</summary>");

		Assert.Contains(
			"<see cref=\"X\"/>",
			FormatFromConfiguration(source, string.Empty, "cleanup").Text
		);

		Assert.Contains(
			"<see cref=\"X\" />",

			FormatFromConfiguration(
				source,
				"dotnet_diagnostic.ZA0907.severity = warning\n",
				"cleanup"
			).Text
		);
	}

	[TestMethod]
	public void TheCleanupValueAppliesWhatTheStanzaLevelEnables()
	{
		// levels.txt names the level of each rule; a clean-up is a rule the reprint reads, and the Stanza level enables it unless it is opt-in.
		string[] expected =
		[
			.. File.ReadAllLines(
					RepositoryPaths.Below(
						"dotnet",
						"src",
						"Nickelony.Stanza.Analyzers.Package",
						"levels.txt"
					)
				)
				.Select(static line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
				.Where(static fields =>
					fields.Length >= 2 && IsCleanUp(fields[0]) && fields[1] != "opt-in"
				)
				.Select(static fields => fields[0])
				.Order(StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(
			expected,

			[
				.. DocCleanupTable
					.Entries.Select(static entry => entry.Id)
					.Order(StringComparer.Ordinal),
			]
		);

		static bool IsCleanUp(string id) =>
			!DocCleanupOptions.From(MarkupRuleSet.From([id])).IsNone;
	}

	private static MarkupFormatResult FormatFromConfiguration(
		string source,
		string severity,
		string reprint = "members"
	)
	{
		using TempDirectory directory = new();
		string path = directory.Write("sample.xml", source);

		_ = directory.Write(
			".editorconfig",

			MarkupFixtures.EditorConfig(
				$"[*.xml]\nstanza_markup_doc_reprint = {reprint}\n{severity}"
			)
		);

		MarkupConfiguration configuration = MarkupFixtures.CreateConfiguration(
			directory.Root,
			out _
		);

		MarkupProfile profile = configuration.FindProfile(path, null) ?? MarkupProfiles.Xml;

		return MarkupFormatter.Format(
			source,
			configuration.GetOptions(path, profile),
			configuration.ResolveReprintLayout(path)
		);
	}
}
