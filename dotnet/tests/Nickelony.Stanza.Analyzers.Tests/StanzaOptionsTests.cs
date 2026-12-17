using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests;

[TestClass]
public sealed class StanzaOptionsTests
{
	[TestMethod]
	[DataRow("99999999999999999999")]
	[DataRow("-4")]
	[DataRow("not a number")]
	public void ACountTheReaderCannotTakeLeavesTheDefault(string value)
	{
		int fallback = StanzaOptions.From(FixedConfigOptions.Empty).MaxLineLength;

		Dictionary<string, string> values = new() { ["stanza_max_line_length"] = value };

		Assert.AreEqual(
			fallback,
			StanzaOptions.From(new FixedConfigOptions(values)).MaxLineLength,
			$"The value '{value}' reached the width."
		);
	}

	[TestMethod]
	[DataRow("stanza_max_line_length", 1000)]
	[DataRow("stanza_doc_max_line_length", 1000)]
	[DataRow("max_line_length", 1000)]
	[DataRow("tab_width", 64)]
	[DataRow("stanza_doc_indent_size", 64)]
	[DataRow("stanza_doc_min_tail_words", 1000)]
	[DataRow("stanza_doc_min_line_words", 1000)]
	[DataRow("stanza_doc_max_overflow_columns", 1000)]
	[DataRow("stanza_named_argument_min_arguments", 1000)]
	[DataRow("stanza_max_loose_run_size", 1000)]
	[DataRow("stanza_max_blank_lines", 1000)]
	[DataRow("stanza_comment_banner_min_run", 1000)]
	[DataRow("stanza_min_lines_to_name_endif", 1000)]
	[DataRow("stanza_markup_max_blank_lines", 1000)]
	public void ACountAboveItsCapLeavesTheDefault(string key, int cap)
	{
		int fallback = ReadNumber(key, FixedConfigOptions.Empty);
		int atCap = ReadNumber(key, WithKey(key, $"{cap}"));
		int aboveCap = ReadNumber(key, WithKey(key, $"{cap + 1}"));

		Assert.AreEqual(cap, atCap, "The cap itself was refused.");
		Assert.AreEqual(fallback, aboveCap, "A value above the cap was read.");
	}

	[TestMethod]
	[DataRow(null, "0", "120", 0, 0)]
	[DataRow("80", "0", "120", 0, 80)]
	[DataRow("0", "120", "90", 120, 0)]
	[DataRow(null, null, null, 100, 100)]
	[DataRow(null, null, "120", 120, 120)]
	[DataRow(null, null, "off", 100, 100)]
	[DataRow(null, null, "wide", 100, 100)]
	[DataRow(null, "90", "120", 90, 90)]
	[DataRow(null, "wide", "120", 120, 120)]
	[DataRow(null, "wide", "off", 100, 100)]
	[DataRow("70", "90", "120", 90, 70)]
	[DataRow("wide", "90", "120", 90, 90)]
	[DataRow("wide", null, "120", 120, 120)]
	[DataRow("wide", "wide", "off", 100, 100)]
	public void TheWidthsFallBackThroughTheStandardKeyToOneHundred(
		string? docWidth,
		string? width,
		string? standardWidth,
		int expectedWidth,
		int expectedDocWidth
	)
	{
		Dictionary<string, string> values = [];

		if (docWidth is not null)
			values["stanza_doc_max_line_length"] = docWidth;

		if (width is not null)
			values["stanza_max_line_length"] = width;

		if (standardWidth is not null)
			values["max_line_length"] = standardWidth;

		var read = StanzaOptions.From(new FixedConfigOptions(values));

		Assert.AreEqual(expectedWidth, read.MaxLineLength, "the width of the code.");

		Assert.AreEqual(
			expectedDocWidth,
			read.DocLayout?.ContentWidth ?? 0,
			"the width of the comments."
		);
	}

	[TestMethod]
	[DataRow("0", null, 0, 1)]
	[DataRow(null, "0", 1, 0)]
	[DataRow("4", "bad", 4, 1)]
	[DataRow("bad", "3", 1, 3)]
	public void CodeAndMarkupCapsHaveIndependentDefaults(
		string? code,
		string? markup,
		int expectedCode,
		int expectedMarkup
	)
	{
		Dictionary<string, string> values = [];

		if (code is not null)
			values["stanza_max_blank_lines"] = code;

		if (markup is not null)
			values["stanza_markup_max_blank_lines"] = markup;

		var options = StanzaOptions.From(new FixedConfigOptions(values));

		Assert.AreEqual(expectedCode, options.MaxBlankLines);
		Assert.AreEqual(expectedMarkup, options.Markup.MaxBlankLines);
	}

	[TestMethod]
	[DataRow(" nOnE ", "")]
	[DataRow(" * ", "*")]
	[DataRow("None, db", "None,db")]
	public void ReceiverRootsKeepNamesButReadNoneAloneInAnyCase(string value, string expected)
	{
		Assert.AreEqual(
			expected,
			ReadRoots("stanza_receiver_roots", value, static options => options.ReceiverRoots)
		);
	}

	[TestMethod]
	public void ATabWidthComesFromTabWidthThenIndentSizeThenFour()
	{
		var neither = StanzaOptions.From(FixedConfigOptions.Empty);

		var indentSize = StanzaOptions.From(
			new FixedConfigOptions(new Dictionary<string, string> { ["indent_size"] = "5" })
		);

		var both = StanzaOptions.From(
			new FixedConfigOptions(
				new Dictionary<string, string> { ["tab_width"] = "3", ["indent_size"] = "5" }
			)
		);

		Assert.AreEqual(4, neither.TabColumns);
		Assert.AreEqual(5, indentSize.TabColumns);
		Assert.AreEqual(3, both.TabColumns);
	}

	[TestMethod]
	[DataRow(null, "Assert,Expect,Should", DisplayName = "an absent key")]
	[DataRow("", "Assert,Expect,Should", DisplayName = "an empty value")]
	[DataRow(" , ,", "Assert,Expect,Should", DisplayName = "a value of separators only")]
	[DataRow("none", "", DisplayName = "none")]
	[DataRow(" none ", "", DisplayName = "none with spaces around it")]
	[DataRow("none # no roots", "", DisplayName = "none before a comment")]
	[DataRow("None", "", DisplayName = "None in another case")]
	[DataRow("none,", "none", DisplayName = "none with a separator")]
	[DataRow("none, Verify", "Verify,none", DisplayName = "none beside another name")]
	[DataRow("Verify, Check", "Check,Verify", DisplayName = "a list")]
	public void OnlyTheWordNoneListsNoAssertionRoots(string? value, string expected)
	{
		Assert.AreEqual(
			expected,
			ReadRoots("stanza_assertion_roots", value, static options => options.AssertionRoots)
		);
	}

	[TestMethod]
	[DataRow(null, "", DisplayName = "an absent key")]
	[DataRow("", "", DisplayName = "an empty value")]
	[DataRow(" , ,", "", DisplayName = "a value of separators only")]
	[DataRow("none", "", DisplayName = "none")]
	[DataRow(" none ", "", DisplayName = "none with spaces around it")]
	[DataRow("None", "", DisplayName = "None in another case")]
	[DataRow("none, Guard", "Guard,none", DisplayName = "none beside another name")]
	[DataRow("Guard, Check", "Check,Guard", DisplayName = "a list")]
	public void OnlyTheWordNoneListsNoGuardRoots(string? value, string expected)
	{
		Assert.AreEqual(
			expected,
			ReadRoots("stanza_guard_roots", value, static options => options.GuardRoots)
		);
	}

	private static string ReadRoots(
		string key,
		string? value,
		Func<StanzaOptions, ImmutableHashSet<string>> select
	)
	{
		Dictionary<string, string> values = value is null ? [] : new() { [key] = value };
		ImmutableHashSet<string> roots = select(StanzaOptions.From(new FixedConfigOptions(values)));

		return string.Join(",", roots.OrderBy(static root => root, StringComparer.Ordinal));
	}

	private static FixedConfigOptions WithKey(string key, string value) =>
		new(new Dictionary<string, string> { [key] = value });

	private static int ReadNumber(string key, FixedConfigOptions options)
	{
		var read = StanzaOptions.From(options);

		return key switch
		{
			"stanza_max_line_length" => read.MaxLineLength,
			"max_line_length" => read.MaxLineLength,
			"tab_width" => read.TabColumns,
			"stanza_named_argument_min_arguments" => read.NamedArgumentMinArguments,
			"stanza_max_loose_run_size" => read.MaxLooseRunSize,
			"stanza_max_blank_lines" => read.MaxBlankLines,
			"stanza_comment_banner_min_run" => read.MinBannerRun,
			"stanza_min_lines_to_name_endif" => read.MinLinesToNameEndif,
			"stanza_markup_max_blank_lines" => read.Markup.MaxBlankLines,
			"stanza_doc_max_line_length" => read.DocLayout?.ContentWidth ?? 0,
			"stanza_doc_indent_size" => read.DocLayout!.Value.IndentSize,
			"stanza_doc_min_tail_words" => read.DocLayout!.Value.MinTailWords,
			"stanza_doc_min_line_words" => read.DocLayout!.Value.MinLineWords,
			"stanza_doc_max_overflow_columns" => read.DocLayout!.Value.MaxOverflowColumns,
			_ => throw new AssertFailedException($"No reader for {key}."),
		};
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("root", false)]
	[DataRow("path", true)]
	[DataRow("PATH", true)]
	[DataRow("unknown", false)]
	public void ReceiverComparisonUsesRootUnlessPathIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_receiver_comparison"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).ComparesReceiverPaths
		);
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("merge", false)]
	[DataRow("split", true)]
	[DataRow("SPLIT", true)]
	[DataRow("mixed", false)]
	[DataRow("unknown", false)]
	public void AssignmentTargetsMergeUnlessSplitIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_assignment_targets"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).SplitsAssignmentTargets
		);
	}

	[TestMethod]
	[DataRow(null, true)]
	[DataRow("split", true)]
	[DataRow("merge", false)]
	[DataRow("MERGE", false)]
	[DataRow("unknown", true)]
	public void DeclarationTypingSplitsUnlessMergeIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_declaration_typing"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).SplitsDeclarationTyping
		);
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("merge", false)]
	[DataRow("split", true)]
	[DataRow("SPLIT", true)]
	[DataRow("unknown", false)]
	public void LocalFunctionModifiersMergeUnlessSplitIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_local_function_modifiers"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).SplitsLocalFunctionModifiers
		);
	}

	[TestMethod]
	[DataRow(null, true)]
	[DataRow("padded", true)]
	[DataRow("PADDED", true)]
	[DataRow("tight", false)]
	[DataRow("TIGHT", false)]
	[DataRow("unknown", true)]
	public void RegionsArePaddedUnlessTightIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_region_padding"] = value;

		Assert.AreEqual(expected, StanzaOptions.From(new FixedConfigOptions(values)).PadsRegions);
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("tight", false)]
	[DataRow("padded", true)]
	[DataRow("PADDED", true)]
	[DataRow("unknown", false)]
	public void ConditionalBlocksAreTightUnlessPaddedIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_conditional_block_padding"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).PadsConditionalBlocks
		);
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("tight", false)]
	[DataRow("padded", true)]
	[DataRow("PADDED", true)]
	[DataRow("unknown", false)]
	public void SuppressionBlocksAreTightUnlessPaddedIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_suppression_block_padding"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).PadsSuppressionBlocks
		);
	}

	[TestMethod]
	[DataRow(null, true)]
	[DataRow("all", true)]
	[DataRow("blocks", false)]
	[DataRow("BLOCKS", false)]
	[DataRow("unknown", true)]
	public void CommentedSiblingsReachTheListsUnlessBlocksIsSelected(string? value, bool expected)
	{
		var values = new Dictionary<string, string>();

		if (value is not null)
			values["stanza_commented_sibling_scope"] = value;

		Assert.AreEqual(
			expected,
			StanzaOptions.From(new FixedConfigOptions(values)).SeparatesCommentedListElements
		);
	}
}
