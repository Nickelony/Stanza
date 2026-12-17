using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Formatting;
using Nickelony.Stanza.Tests.Shared;

using static Nickelony.Stanza.Markup.Tests.MarkupFormatFixtures;

namespace Nickelony.Stanza.Markup.Tests;

[TestClass]
public sealed class MarkupReprintTests
{
	[TestMethod]
	public void AMemberBodyIsWrittenToTheWidth()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\n  <summary>alpha beta gamma</summary>\n</member>"
		);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <summary>\n  alpha beta\n  gamma\n  </summary>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	[DataRow("Name   | Purpose\n  --- | ---\n  id | Identifier")]
	[DataRow("The   names:\n\n  | Name | Purpose\n  :-- | --:\n  <c>a</c> | b")]
	public void AMarkdownTableIsCopiedAndTheElementsBesideItAreLaidOut(string table)
	{
		string kept = $"  <remarks>\n  {table}\n  </remarks>\n";

		MarkupFormatResult result = FormatReprint(
			$"<member name=\"X\">\n  <summary>alpha | beta\n  gamma   | delta</summary>\n{kept}</member>",
			contentWidth: 60
		);

		string expected =
			$"<member name=\"X\">\n  <summary>alpha | beta gamma | delta</summary>\n{kept}</member>";

		Assert.AreEqual(expected, result.Text);
		Assert.AreEqual(expected, FormatReprint(expected, contentWidth: 60).Text);
	}

	// The body begins where the start tag closes, so it takes the ending of that line, not of the line the tag opens on.
	[TestMethod]
	public void ABodyTakesTheLineEndingOfTheLineItStartsOn()
	{
		MarkupFormatResult result = FormatReprint(
			"<member\nname=\"X\">\r\n  <summary>alpha beta gamma</summary>\r\n</member>"
		);

		Assert.AreEqual(
			"<member\nname=\"X\">\r\n  <summary>\r\n  alpha beta\r\n  gamma\r\n  </summary>\r\n</member>",
			result.Text
		);
	}

	// The first break of the body is the one that ends its start tag's line, so a body that mixes endings takes that one.
	[TestMethod]
	public void ABodyThatMixesLineEndingsIsWrittenWithItsFirstBreak()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\r\n  <summary>alpha beta gamma</summary>\n</member>"
		);

		Assert.AreEqual(
			"<member name=\"X\">\r\n  <summary>\r\n  alpha beta\r\n  gamma\r\n  </summary>\r\n</member>",
			result.Text
		);
	}

	// CSharpier puts the bracket of a long start tag on the next line, and drops the space a reprint would leave before it.
	[TestMethod]
	public void AStartTagBrokenBeforeItsBracketClosesWithoutASpace()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\n  <param name=\"a\"\n    >alpha beta gamma</param>\n</member>"
		);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <param name=\"a\">\n  alpha beta\n  gamma\n  </param>\n</member>"
			),

			result.Text
		);
	}

	// A reader turns each line break inside an attribute value into a space, so the reprint writes one space for each.
	[TestMethod]
	[DataRow("\"", "\n")]
	[DataRow("\"", "\r\n")]
	[DataRow("'", "\n")]
	[DataRow("'", "\r\n")]
	public void AReprintKeepsTheValueOfAnAttributeThatSpansLines(string quote, string lineEnding)
	{
		string[] bodies =
		[
			"<summary t=Qa\n\nbQ>alpha beta gamma</summary>",
			"<summary t=Qa\n  \nbQ>alpha beta gamma</summary>",
			"<summary>alpha <see t=Qa\n\nbQ/> beta gamma</summary>",
			"<summary>alpha <see t=Qa \n\n bQ/> beta gamma</summary>",
		];

		foreach (string body in bodies)
		{
			string source = Member(body.Replace("Q", quote, StringComparison.Ordinal))
				.Replace("\n", lineEnding, StringComparison.Ordinal);

			MarkupFormatResult first = FormatReprint(source);

			Assert.IsTrue(first.HasEdits, $"{body}: the body was not reprinted.");

			Assert.AreEqual(
				ReadAttribute(source),
				ReadAttribute(first.Text),
				$"{body}: the attribute value changed."
			);

			Assert.IsFalse(
				FormatReprint(first.Text).HasEdits,
				$"{body}: the second pass rewrote the body."
			);
		}
	}

	private static string? ReadAttribute(string source)
	{
		using var reader = XmlReader.Create(new StringReader(source));

		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element && reader.GetAttribute("t") is { } value)
				return value;
		}

		return null;
	}

	[TestMethod]
	public void TheDocumentationBodyOfTheZA2902ExampleIsReprinted()
	{
		string before =
			"<doc>\n  <members>\n    <member name=\"M:Sample.Type.Example\">\n      <summary>\n"
			+ "      Binds the options from the configuration section and validates every value before "
			+ "the host starts, reporting failures early enough to keep the service from running with "
			+ "invalid settings.\n      </summary>\n    </member>\n  </members>\n</doc>";

		string after =
			"<doc>\n  <members>\n    <member name=\"M:Sample.Type.Example\">\n      <summary>\n"
			+ "      Binds the options from the configuration section and validates every value\n"
			+ "      before the host starts, reporting failures early enough to keep the service from running with\n"
			+ "      invalid settings.\n      </summary>\n    </member>\n  </members>\n</doc>";

		MarkupFormatResult result = FormatReprint(
			before,
			contentWidth: MarkupOptionReader.DefaultMaxLineLength
		);

		Assert.AreEqual(LineFeed(after), result.Text);
	}

	[TestMethod]
	public void AMemberBodyIsIndentedWithTabsWhereTheLayoutAsksForThem()
	{
		const string body = "<remarks>\n  <para>Binds the options.</para>\n  </remarks>";

		MarkupFormatResult result = FormatReprint(
			source: Member(body),
			contentWidth: 60,
			indentSize: 4,
			indentWithTabs: true
		);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <remarks>\n  \t<para>\n  \t\tBinds the options.\n"
					+ "  \t</para>\n  </remarks>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void EverythingOutsideTheTwoTagsOfAMemberIsKept()
	{
		string source =
			"<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n"
			+ "<doc>\r\n  <members>\r\n    <member name=\"X\">\r\n"
			+ "      <summary>alpha beta gamma</summary>\r\n"
			+ "    </member>\r\n\r\n    <member name=\"Y\">\r\n"
			+ "      <summary>alpha beta gamma</summary>\r\n"
			+ "    </member>\r\n  </members>\r\n</doc>\r\n";

		string body = "\r\n      <summary>\r\n      alpha beta gamma\r\n      </summary>\r\n    ";

		MarkupFormatResult result = FormatReprint(source, contentWidth: 40);

		Assert.AreEqual(
			source.Replace(
				"\r\n      <summary>alpha beta gamma</summary>\r\n    ",
				body,
				StringComparison.Ordinal
			),

			result.Text
		);
	}

	[TestMethod]
	[DataRow("<code xml:space='preserve'>a\n  \n  b</code>")]
	[DataRow("<code><x xml:space='preserve'>a  b</x></code>")]
	[DataRow("<remarks><include/><x xml:space='preserve'>a  b</x></remarks>")]
	public void AKeptElementThatCannotBeReprintedLeavesTheMemberAsWritten(string kept)
	{
		string source = Member($"<summary>alpha beta gamma</summary>\n  {kept}");
		MarkupFormatResult result = FormatReprint(source);

		Assert.IsNull(result.Failure);

		Assert.AreEqual(
			XElement.Parse(source, LoadOptions.PreserveWhitespace).Value,
			XElement.Parse(result.Text, LoadOptions.PreserveWhitespace).Value
		);

		Assert.AreEqual(source, result.Text);
	}

	[TestMethod]
	[DataRow("<code>a\n  \n  b</code>")]
	[DataRow("<code>a\n \n  b</code>")]
	[DataRow("<code>a\r\n  b</code>")]
	public void AKeptElementRetainsItsWhitespaceBesideReprintedProse(string kept)
	{
		string source = Member($"<summary>alpha beta gamma</summary>\n  {kept}");
		string fixedSource = Member($"<summary>\n  alpha beta\n  gamma\n  </summary>\n  {kept}");

		Assert.AreEqual(fixedSource, FormatReprint(source).Text);
		Assert.IsFalse(FormatReprint(fixedSource).HasEdits);
	}

	[TestMethod]
	public void AKeptElementWithinTheDepthBoundKeepsItsBlankLines()
	{
		string tags = string.Concat(Enumerable.Repeat("<e>", DocWalk.MaxElementDepth - 2));
		string ends = string.Concat(Enumerable.Repeat("</e>", DocWalk.MaxElementDepth - 2));
		string kept = $"<code>{tags}a\n\n   \n  b{ends}</code>";
		string source = Member($"<summary>alpha beta gamma</summary>\n  {kept}");

		Assert.AreEqual(
			Member($"<summary>\n  alpha beta\n  gamma\n  </summary>\n  {kept}"),
			FormatReprint(source).Text
		);

		string tooDeep = Member(
			$"<summary>alpha beta gamma</summary>\n  <remarks>{kept}</remarks>"
		);

		Assert.AreEqual(tooDeep, FormatReprint(tooDeep).Text);
	}

	[TestMethod]
	[DataRow(
		"<Grid.Resources><member>\n  <summary>alpha beta gamma</summary>\n</member></Grid.Resources>"
	)]
	[DataRow("<member>\n  <summary>alpha beta gamma</summary>\n  <Grid.Resources/>\n</member>")]
	[DataRow(
		"<member>\n  <summary>alpha beta gamma</summary>\n  <code><Grid.Resources/></code>\n</member>"
	)]
	public void APropertyElementStopsReprintingOnlyWhereThePolicySkipsIt(string body)
	{
		string source = $"<Grid>{body}</Grid>";
		MarkupOptions options = new(XmlPolicy with { SkipsPropertyElements = true });

		MarkupFormatResult result = MarkupFormatter.Format(
			source,
			options,
			DocLayoutFixtures.ReprintLayout(12)
		);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);
		Assert.IsTrue(FormatReprint(source).HasEdits);
	}

	[TestMethod]
	[DataRow("<code>{0}<x xml:space='preserve'/></code>")]
	[DataRow("<include>{0}<x xml:space='preserve'/></include>")]
	[DataRow("<d:inheritdoc xmlns:d='urn:d'>{0}<x xml:space='preserve'/></d:inheritdoc>")]
	[DataRow("<remarks>{0}<code/><x xml:space='preserve'/></remarks>")]
	[DataRow("<code>{0}<Grid.Resources/></code>")]
	public void ADeclinedMemberNeverReprintsInsideAKeptChild(string template)
	{
		const string inner = "<member>\n    <summary>alpha   beta gamma</summary>\n  </member>";

		string kept = template.Replace("{0}", inner, StringComparison.Ordinal);
		string source = Member(kept);

		MarkupOptions options = new(OptionValues.XamlProfile.Value);

		MarkupFormatResult result = MarkupFormatter.Format(
			source,
			options,
			DocLayoutFixtures.ReprintLayout(12)
		);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);
	}

	[TestMethod]
	public void AKeptChildPastTheDepthLimitLeavesAnOrdinarySiblingFreeToReprint()
	{
		const string inner = "<member>\n    <summary>alpha   beta gamma</summary>\n  </member>";

		string tags = string.Concat(Enumerable.Repeat("<e>", DocWalk.MaxElementDepth));
		string ends = string.Concat(Enumerable.Repeat("</e>", DocWalk.MaxElementDepth));

		string kept =
			$"<code>{inner}{tags}x{ends}</code>\n  <remarks>{inner}{tags}<include/>{ends}</remarks>";

		string source = Member($"{kept}\n  {inner}");

		const string written =
			"<member>\n    <summary>\n    alpha beta\n    gamma\n    </summary>\n  </member>";

		string fixedSource = Member($"{kept}\n  {written}");
		MarkupFormatResult result = FormatReprint(source);

		Assert.IsTrue(result.HasEdits);
		Assert.AreEqual(fixedSource, result.Text);
		Assert.IsFalse(FormatReprint(result.Text).HasEdits);
	}

	[TestMethod]
	public void AnElementThirtyTwoLevelsBelowTheMemberIsLeftAlone()
	{
		string source = Nested(DocWalk.MaxElementDepth);
		Assert.AreEqual(source, FormatReprint(source, contentWidth: 400).Text);
	}

	[TestMethod]
	public void AnElementThirtyOneLevelsBelowTheMemberIsWritten()
	{
		string source = Nested(DocWalk.MaxElementDepth - 1);

		// Unknown elements are read as prose, so the reprint runs the tags onto one line,
		// spacing every tag except the first two opening tags and the last closing tag.
		string expected =
			"<member name=\"X\">\n<e><e>"
			+ string.Concat(Enumerable.Repeat(" <e>", 29))
			+ " one two three"
			+ string.Concat(Enumerable.Repeat(" </e>", 30))
			+ "</e>\n</member>";

		Assert.AreEqual(expected, FormatReprint(source, contentWidth: 400).Text);
	}

	// A scan back to the start of the line for each element makes this input take tens of seconds.
	[TestMethod]
	[DoNotParallelize]
	public void ManyKeptElementsOnOneLineAreReadInLinearTime()
	{
		string body = string.Concat(Enumerable.Repeat("<code>a</code> ", 80_000));
		var clock = Stopwatch.StartNew();

		FormatReprint(Member(body));

		Assert.IsLessThan(10, clock.Elapsed.TotalSeconds, "the read took too long.");
	}

	// The walk judges a member inside a member it leaves as written, so copying each body out before judging it
	// would allocate the square of the depth: four times the depth allocated fourteen times the bytes.
	// A nest on one line is left as written, and one on many lines is reprinted from the first member within the depth bound.
	[TestMethod]
	[DoNotParallelize]
	[DataRow("")]
	[DataRow("\n")]
	public void NestedMembersAreReadInLinearSpace(string lineBreak)
	{
		string source = NestedMembers(250, lineBreak);
		MarkupFormatResult result = FormatReprint(source, contentWidth: 400);

		Assert.HasCount(lineBreak.Length == 0 ? 0 : 1, result.Edits);

		long small = MeasureReprint(source);
		long large = MeasureReprint(NestedMembers(1000, lineBreak));

		Assert.IsLessThan(small * 6, large, $"{small:N0} bytes grew to {large:N0}.");
	}

	private static string NestedMembers(int levels, string lineBreak)
	{
		string open = string.Concat(Enumerable.Repeat("<member name=\"X\">" + lineBreak, levels));
		string close = string.Concat(Enumerable.Repeat(lineBreak + "</member>", levels));

		return open + "<summary>alpha beta gamma</summary>" + close;
	}

	// A collection during a run adds to its bytes, so the lowest of a few runs after a warm-up stands for the run.
	private static long MeasureReprint(string source)
	{
		long lowest = long.MaxValue;

		FormatReprint(source, contentWidth: 400);

		for (int run = 0; run < 3; run++)
		{
			long before = GC.GetAllocatedBytesForCurrentThread();

			FormatReprint(source, contentWidth: 400);
			lowest = Math.Min(lowest, GC.GetAllocatedBytesForCurrentThread() - before);
		}

		return lowest;
	}

	// Each tag stands on its own line and the text sits flush, so a rewrite can only come from the layout.
	private static string Nested(int levels)
	{
		string open = string.Join("\n", Enumerable.Repeat("<e>", levels));
		string close = string.Join("\n", Enumerable.Repeat("</e>", levels));

		return $"<member name=\"X\">\n{open}\none two three\n{close}\n</member>";
	}

	[TestMethod]
	[DynamicData(
		nameof(GetBodiesThatAreLeftAlone),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public void ABodyTheEngineCannotReadIsLeftAlone(string name, string source)
	{
		MarkupFormatResult result = FormatReprint(source);
		Assert.AreEqual(LineFeed(source), result.Text, $"{name}: the body was rewritten.");
	}

	public static IEnumerable<object[]> GetBodiesThatAreLeftAlone()
	{
		const string words = "one two three four five six seven eight nine ten eleven twelve";

		return
		[
			["a character reference", Member($"<summary>{words} &amp; more</summary>")],
			["a CDATA section", Member($"<summary><![CDATA[{words}]]></summary>")],
			["a comment", Member($"<summary><!-- note -->{words}</summary>")],

			[
				"a preserved element",

				Member(
					$"<remarks>\n    <custom xml:space=\"preserve\">{words}</custom>\n  </remarks>"
				),
			],

			["an opaque element", Member($"<remarks>\n    <code>{words}</code>\n  </remarks>")],
			["an include", Member("<include file=\"a.xml\"/>")],
			["an inheritdoc", Member("<inheritdoc cref=\"Y\"/>")],
			["a processing instruction", Member($"<summary>{words}<?pi data?></summary>")],

			[
				"an inline element holding a list",

				Member(
					$"<summary><c><list type=\"bullet\"><item><description>{words}</description></item></list></c></summary>"
				),
			],

			[
				"an inline element of the body holding two paragraphs",
				Member($"<c><para>{words}</para><para>{words}</para></c>"),
			],

			[
				"a para holding a list",

				Member(
					$"<remarks>\n    <para>{words}<list type=\"bullet\"><item><description>{words}</description></item></list></para>\n  </remarks>"
				),
			],

			[
				"a blank line inside a nested element",

				Member(
					$"<remarks>\n    <para>{words}<c>{words}\n\n    {words}</c></para>\n  </remarks>"
				),
			],

			[
				"a body that shares the opening line",
				"<member name=\"X\"><summary>one two</summary></member>",
			],

			["an empty body", "<member name=\"X\">\n</member>"],
		];
	}

	// A pointer to content elsewhere stands as written, and the elements beside it are laid out.
	[TestMethod]
	public void AnIncludeAndAnInheritdocStayAsWrittenBesideALaidOutElement()
	{
		const string words =
			"alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho";

		const string pointers =
			"<include   file=\"a.xml\"   path=\"x\"/>\n  <inheritdoc  cref=\"Y\"/>";

		const string laidOut =
			"<summary>\n  alpha beta gamma delta epsilon zeta eta theta iota kappa\n  lambda mu nu xi omicron pi rho\n  </summary>";

		MarkupFormatResult result = FormatReprint(
			Member($"<summary>{words}</summary>\n  {pointers}"),
			contentWidth: 60
		);

		Assert.AreEqual(
			LineFeed($"<member name=\"X\">\n  {laidOut}\n  {pointers}\n</member>"),
			result.Text
		);
	}

	// The element that holds a sample stands as written to its last line, and the elements beside it are laid out.
	[TestMethod]
	public void AnElementThatHoldsACodeBlockStaysAsWrittenBesideALaidOutElement()
	{
		const string words =
			"alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho";

		const string remarks =
			"<remarks>Binds   the  options.\n    <code>\n      var a = 1;\n        var   b = 2;\n    </code>\n  </remarks>";

		const string laidOut =
			"<summary>\n  alpha beta gamma delta epsilon zeta eta theta iota kappa\n  lambda mu nu xi omicron pi rho\n  </summary>";

		MarkupFormatResult result = FormatReprint(
			Member($"<summary>{words}</summary>\n  {remarks}"),
			contentWidth: 60
		);

		Assert.AreEqual(
			LineFeed($"<member name=\"X\">\n  {laidOut}\n  {remarks}\n</member>"),
			result.Text
		);

		Assert.IsFalse(
			FormatReprint(result.Text, contentWidth: 60).HasEdits,
			"the written body is not stable."
		);
	}

	// A line of the element that stands left of the member's own indentation cannot be written back, so the body stays.
	[TestMethod]
	public void AnElementWhoseLineStandsLeftOfTheBodyIndentationLeavesTheBody()
	{
		string source = Member(
			"<summary>alpha beta gamma</summary>\n  <remarks>\n<code>\nvar a = 1;\n</code>\n  </remarks>"
		);

		Assert.AreEqual(LineFeed(source), FormatReprint(source, contentWidth: 60).Text);
	}

	[TestMethod]
	public void TheGapRuleDefersInsideAWrittenMember()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\n  <summary>alpha beta gamma</summary>\n"
				+ "  <returns>delta epsilon zeta</returns>\n</member>"
		);

		Assert.Contains("  </summary>\n  <returns>\n", result.Text);
		Assert.DoesNotContain("\n\n  <returns>", result.Text);
	}

	[TestMethod]
	public void AnAlreadyWrittenBodyIsNoEdit()
	{
		MarkupFormatResult first = FormatReprint(
			"<member name=\"X\">\n  <summary>alpha beta gamma</summary>\n</member>"
		);

		Assert.IsTrue(first.HasEdits);

		MarkupFormatResult second = FormatReprint(first.Text);

		Assert.IsFalse(second.HasEdits);
		Assert.AreEqual(first.Text, second.Text);
	}

	[TestMethod]
	public void AParagraphTheAuthorMarkedIsKept()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\n  <remarks>\n  <para>alpha beta gamma</para>\n"
				+ "  <para>delta epsilon</para>\n  </remarks>\n</member>"
		);

		Assert.Contains("  <remarks>\n  <para>\n", result.Text);
		Assert.Contains("  </para>\n  <para>\n", result.Text);
		Assert.Contains("  </para>\n  </remarks>\n", result.Text);
	}

	[TestMethod]
	public void AMemberBodyHoldingAListIsWritten()
	{
		const string body =
			"<list type=\"bullet\">\n    <item><description>One.</description></item>\n  </list>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <list type=\"bullet\">\n"
					+ "  <item><description>One.</description></item>\n  </list>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void AnEmptyListIsLaidOut()
	{
		MarkupFormatResult result = FormatReprint(
			Member("<list type=\"bullet\"></list>"),
			contentWidth: 60
		);

		Assert.AreEqual(
			LineFeed("<member name=\"X\">\n  <list type=\"bullet\">\n  </list>\n</member>"),
			result.Text
		);
	}

	// A code span is one word of the fill, so it moves whole and keeps the spaces inside it at every width.
	[TestMethod]
	public void ACodeSpanIsFilledAsOneWord()
	{
		string source = Member(
			"<summary>Returns the value of `options.Section  ?? fallback` when the section is missing.</summary>"
		);

		foreach (int width in new[] { 20, 30, 40, 60 })
		{
			Assert.Contains(
				"`options.Section  ?? fallback`",
				FormatReprint(source, contentWidth: width).Text,
				$"The fill split the code span at width {width}."
			);
		}
	}

	// A blank line ends the paragraph, so a span still open there is no span, and the paragraphs stay apart.
	[TestMethod]
	public void ABacktickSpanEndsAtABlankLine()
	{
		string text = FormatReprint(
			Member("<remarks>alpha `beta\n\n  gamma` delta</remarks>"),
			contentWidth: 60
		).Text;

		Assert.AreEqual(2, text.Split("<para>").Length - 1, text);
	}

	// A backtick with no closing one is an ordinary character, so the words after it still wrap one at a time.
	[TestMethod]
	public void AnUnclosedBacktickIsAnOrdinaryCharacter()
	{
		string text = FormatReprint(
			Member("<summary>alpha don`t beta gamma delta epsilon zeta</summary>"),
			contentWidth: 16
		).Text;

		Assert.DoesNotContain("don`t beta gamma delta", text);
	}

	// A lone mark keeps the space the author wrote and stays on the line of the word before it, whether or not it stands in code.
	[TestMethod]
	[DataRow("Is a ? b : c, or <c>a ? b : c</c> or `a ? b : c`.")]
	[DataRow("The marks #, ?, and % and (* and ?) and [ U+0000 ] and ( see above ) stay.")]
	[DataRow("Returns the value .")]
	public void ALoneMarkKeepsItsSpacing(string content)
	{
		string text = FormatReprint(
			Member("<summary>" + content + "</summary>"),
			contentWidth: 200
		).Text;

		Assert.AreEqual(Member("<summary>" + content + "</summary>"), text);
	}

	// Each word is ten ideographs, so three of them are 32 code units and 62 display columns, past a width of 50.
	[TestMethod]
	public void AWideCharacterCountsTwoColumnsAgainstTheWidth()
	{
		string word = string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x6771), 10));
		string words = string.Join(" ", word, word, word);

		string text = FormatReprint(
			Member("<summary>" + words + "</summary>"),
			contentWidth: 50
		).Text;

		string[] lines =
		[
			.. text.Split('\n').Where(line => line.Contains(word, StringComparison.Ordinal)),
		];

		Assert.IsGreaterThan(1, lines.Length, "Three words of 62 columns fit no line of 50.");

		Assert.IsTrue(
			lines.All(line => TextColumns.GetColumns(line.Trim(), tabColumns: 4) <= 50),
			"A line is wider than the width in columns."
		);
	}

	// An opening mark that stands alone binds to the element after it, as it does to a word, so no line ends on the mark.
	[TestMethod]
	public void NoLineEndsOnALoneOpeningMarkBeforeAnElement()
	{
		for (int width = 12; width <= 60; width++)
		{
			string text = FormatReprint(
				Member("<summary>bbbbbbbbbbbbbbbbbbbb ( <see cref=\"M\"/> ) and then</summary>"),
				contentWidth: width
			).Text;

			foreach (string line in text.Split('\n'))
			{
				Assert.IsFalse(
					line.TrimEnd().EndsWith(" (", StringComparison.Ordinal),
					$"Width {width} ends a line on an opening mark: {line}"
				);
			}
		}
	}

	[TestMethod]
	public void ALoneMarkIsNeverLeftAloneOnALineAtANarrowWidth()
	{
		string text = FormatReprint(
			Member(
				"<summary>The marks #, ?, and % and (* and ?) and [ U+0000 ] and ( see above ) stay.</summary>"
			),

			contentWidth: 12
		).Text;

		foreach (string line in text.Split('\n'))
		{
			string trimmed = line.Trim();

			Assert.IsFalse(
				trimmed.StartsWith('?') || trimmed.StartsWith(']') || trimmed.StartsWith(')'),
				$"A line opens with a closing mark: {trimmed}"
			);

			Assert.IsFalse(
				trimmed.EndsWith(" [", StringComparison.Ordinal)
					|| trimmed.EndsWith(" (", StringComparison.Ordinal),

				$"A line ends on an opening mark: {trimmed}"
			);
		}
	}

	// The words of a code element are filled as text, so their spaces collapse, and a backtick span keeps its own.
	[TestMethod]
	public void TheSpacesInsideACodeElementCollapseToOneAndThoseOfASpanAreKept()
	{
		string text = FormatReprint(
			Member("<summary>Pads <c>x  =  1</c> as `x  =  1` does.</summary>"),
			contentWidth: 80
		).Text;

		Assert.AreEqual(Member("<summary>Pads <c>x = 1</c> as `x  =  1` does.</summary>"), text);
	}

	// An item too long to fold reads its text as a paragraph, so an element keeps the words and marks it touches,
	// and the fold is measured from the same atoms, so a second format at any width changes nothing.
	[TestMethod]
	public void AnItemTooLongToFoldKeepsItsTextAndSettles()
	{
		const string body =
			"<list type=\"bullet\">\n    <item><description>Returns what the caller passed to <c>Create</c>, "
			+ "or nothing (<see cref=\"C\"/>), as <see cref=\"Foo\"/>s.</description></item>\n"
			+ "    <item><description><b>Note: </b> the cache is shared.</description></item>\n  </list>";

		for (int width = 20; width <= 120; width++)
		{
			MarkupFormatResult result = FormatReprint(Member(body), contentWidth: width);

			string text = string.Join(
				" ",
				result.Text.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries)
			);

			Assert.Contains("<c>Create</c>,", text, $"width {width}");
			Assert.Contains("(<see cref=\"C\"/>)", text, $"width {width}");
			Assert.Contains("<see cref=\"Foo\"/>s.", text, $"width {width}");
			Assert.Contains("<b>Note: </b> the", text, $"width {width}");

			Assert.IsFalse(
				FormatReprint(result.Text, contentWidth: width).HasEdits,
				$"width {width}: a second format changed the list."
			);
		}
	}

	[TestMethod]
	public void ANestedListIsWrittenOneLevelIn()
	{
		const string body =
			"<list type=\"bullet\">\n    <item>\n      <description>Two.</description>\n"
			+ "      <list type=\"bullet\"><item>Deep.</item></list>\n    </item>\n  </list>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60, indentSize: 2);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <list type=\"bullet\">\n    <item>\n"
					+ "      <description>Two.</description>\n      <list type=\"bullet\">\n"
					+ "        <item>Deep.</item>\n      </list>\n    </item>\n  </list>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void APlainParagraphBesideAListStaysBare()
	{
		const string body =
			"<summary>\n    Binds the options.\n    <list type=\"bullet\">\n"
			+ "      <item><description>One.</description></item>\n    </list>\n  </summary>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <summary>\n  Binds the options.\n"
					+ "  <list type=\"bullet\">\n  <item><description>One.</description></item>\n"
					+ "  </list>\n  </summary>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void AListBetweenTwoParagraphsIsWrittenBetweenThem()
	{
		const string body =
			"<remarks>\n    The first thought.\n    <list type=\"bullet\">\n"
			+ "      <item>One.</item>\n    </list>\n    The second thought.\n  </remarks>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <remarks>\n  <para>\n  The first thought.\n  </para>\n"
					+ "  <list type=\"bullet\">\n  <item>One.</item>\n  </list>\n  <para>\n"
					+ "  The second thought.\n  </para>\n  </remarks>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void ATableInsideAnElementIsWritten()
	{
		const string body =
			"<summary>\n    Binds the options.\n    <table>\n"
			+ "      <listheader><term>Name</term></listheader>\n"
			+ "      <item><description>Value</description></item>\n    </table>\n  </summary>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <summary>\n  Binds the options.\n  <table>\n"
					+ "  <listheader><term>Name</term></listheader>\n"
					+ "  <item><description>Value</description></item>\n  </table>\n"
					+ "  </summary>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void ACleanElementBesideAListHoldingOneIsWritten()
	{
		const string body =
			"<summary>Alpha beta gamma.</summary>\n  <remarks>\n    <list type=\"bullet\">\n"
			+ "      <item>One.</item>\n    </list>\n  </remarks>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <summary>Alpha beta gamma.</summary>\n  <remarks>\n"
					+ "  <list type=\"bullet\">\n  <item>One.</item>\n  </list>\n"
					+ "  </remarks>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void ANestedListInsideAnElementIsWrittenOneLevelIn()
	{
		const string body =
			"<summary>\n    Alpha.\n    <list type=\"bullet\">\n      <item>\n"
			+ "        <description>Two.</description>\n"
			+ "        <list type=\"bullet\"><item>Deep.</item></list>\n"
			+ "      </item>\n    </list>\n  </summary>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60, indentSize: 2);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <summary>\n    Alpha.\n    <list type=\"bullet\">\n"
					+ "      <item>\n        <description>Two.</description>\n"
					+ "        <list type=\"bullet\">\n          <item>Deep.</item>\n"
					+ "        </list>\n      </item>\n    </list>\n  </summary>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void AMemberBodyHoldingATableIsWritten()
	{
		const string body =
			"<table>\n    <listheader><term>Name</term></listheader>\n"
			+ "    <item><description>Value</description></item>\n  </table>";

		MarkupFormatResult result = FormatReprint(Member(body), contentWidth: 60);

		Assert.AreEqual(
			LineFeed(
				"<member name=\"X\">\n  <table>\n  <listheader><term>Name</term></listheader>\n"
					+ "  <item><description>Value</description></item>\n  </table>\n</member>"
			),

			result.Text
		);
	}

	[TestMethod]
	public void AListHoldingCodeIsLeftAlone()
	{
		string source = Member(
			"<list type=\"bullet\">\n  <item><code>var value = Call(1, 2);</code></item>\n  </list>"
		);

		Assert.AreEqual(LineFeed(source), FormatReprint(source, contentWidth: 60).Text);
	}

	[TestMethod]
	public void TheReprintReportsUnderItsOwnCode()
	{
		MarkupFormatResult result = FormatReprint(
			"<member name=\"X\">\n  <summary>alpha beta gamma</summary>\n</member>"
		);

		Assert.HasCount(1, result.Edits);
		Assert.AreEqual(MarkupDiagnostics.ReprintDocumentationMemberBodyId, result.Edits[0].Id);
		Assert.AreEqual(MarkupDiagnostics.ReprintBodyMessage, result.Edits[0].Message);
	}

	[TestMethod]
	[DataRow("<summary><para xmlns:x='urn:a'>First.\n\nSecond <x:c>value</x:c>.</para></summary>")]
	[DataRow("<para xmlns='urn:a'>First.\n\nSecond <c>value</c>.</para>")]
	[DataRow("<para xmlns \n = 'urn:a'>First.\n\nSecond.</para>")]
	[DataRow("<para xmlns:x='urn:a'>First.<x:para>Second.</x:para></para>")]
	[DataRow("<para xmlns:x='urn:a'>First.\n\nSecond <c x:key='value'/>.</para>")]
	[DataRow("<para xml:lang='de'>Eins.\n\nZwei.</para>")]
	[DataRow("<summary><para><para xml:lang='de'>Eins.</para></para></summary>")]
	[DataRow("<para><para class='note'>Note.</para></para>")]
	[DataRow("<para><x:para xmlns:x='urn:a'>Note.</x:para></para>")]
	public void AParagraphThatWouldLoseAnAttributeOrBindingIsLeftAlone(string body)
	{
		string source = Member(body);
		MarkupFormatResult result = FormatReprint(source, contentWidth: 80);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);
		Assert.IsEmpty(result.Edits);
	}

	[TestMethod]
	[DataRow("<summary xmlns:x='urn:a'><para>", true)]
	[DataRow("<summary xmlns:x='urn:b'><para xmlns:x='urn:a'>", false)]
	public void ASplitKeepsTheNamespaceOfTheElementAfterTheBreak(string opening, bool splits)
	{
		string source = Member(opening + "First.\n\nSecond <x:c>value</x:c>.</para></summary>");
		MarkupFormatResult result = FormatReprint(source, contentWidth: 80);

		Assert.IsNull(result.Failure);

		Assert.AreEqual(
			"value",
			XElement.Parse(result.Text).Descendants(XName.Get("c", "urn:a")).Single().Value
		);

		Assert.AreEqual(splits, result.HasEdits);
		Assert.IsEmpty(FormatReprint(result.Text, contentWidth: 80).Edits);
	}

	[TestMethod]
	public void AParagraphKeepsANamespaceDeclaredByTheDocumentType()
	{
		const string source =
			"<!DOCTYPE member [<!ATTLIST x:para xmlns:y CDATA 'urn:a'>]>\n"
			+ "<member xmlns:x='urn:p' xmlns:y='urn:b'>\n"
			+ "  <x:para>First.\n\nSecond <y:c>value</y:c>.</x:para>\n</member>";

		MarkupFormatResult result = FormatReprint(source, contentWidth: 80);

		Assert.IsNull(result.Failure);
		Assert.AreEqual(source, result.Text);
	}

	[TestMethod]
	public void AReprintThatWouldExceedTheDocumentLimitIsRefused()
	{
		string source = Member("<summary>First.\n\nSecond.</summary>");

		MarkupFormatResult result = MarkupFormatter.Format(
			source,
			options: new MarkupOptions(XmlPolicy),
			reprintLayout: DocLayoutFixtures.ReprintLayout(80, 2, false),
			maxDocumentCharacters: source.Length
		);

		Assert.IsTrue(result.IsDefect);
		Assert.IsNotNull(result.Failure);
		Assert.IsEmpty(result.Edits);
		Assert.AreEqual(source, result.Text);
	}

	[TestMethod]
	public void AParagraphNestedInAParagraphKeepsItsOwnTag()
	{
		MarkupFormatResult result = FormatReprint(
			Member("<remarks><para>Alpha.<para lang=\"en\">Beta.</para></para></remarks>"),
			contentWidth: 80
		);

		Assert.AreEqual(
			Member(
				"<remarks>\n  <para>\n  Alpha.\n  </para>\n  <para lang=\"en\">\n  Beta.\n  </para>\n  </remarks>"
			),

			result.Text
		);
	}
}
