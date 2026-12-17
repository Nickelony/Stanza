using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Markup.Core.Tests;

[TestClass]
public sealed class DocMarkdownTests
{
	[TestMethod]
	[DataRow("Name | Purpose\n--- | ---\nid | Identifier")]
	[DataRow("Name | Purpose\n--- | ---")]
	[DataRow("Name|Purpose\n-|-")]
	[DataRow("Name | Purpose | Default\n:--- | :---: | ---:")]
	[DataRow("| Name | Purpose |\n| --- | --- |")]
	[DataRow("| Name | Purpose\n--- | ---")]
	[DataRow("Name | Purpose |\n|---|---")]
	[DataRow("Name | Purpose |  \n--- | ---")]
	[DataRow("Name |\n--- |")]
	[DataRow("Name | Purpose\r\n--- | ---\r\n")]
	[DataRow("\n\t  Name | Purpose  \n\t  --- | ---  \n")]
	[DataRow("The modes:\nName | Purpose\n--- | ---\nmore text")]
	[DataRow("`a \\| b` | Purpose\n--- | ---")]
	[DataRow("a \\| b \\|\n--- |")]
	[DataRow("a \\\\| b\n--- | ---")]
	[DataRow("Name | Purpose\nid | Identifier\n--- | ---")]
	public void AHeaderOverARowOfHyphensIsATable(string text) =>
		Assert.IsTrue(HoldsLineStructure(text));

	[TestMethod]
	[DataRow("Use a | b to combine\nthe c | d flags")]
	[DataRow("a | b\n---")]
	[DataRow("Name\n---")]
	[DataRow("a | b\n--- | --- | ---")]
	[DataRow("a | b | c\n--- | ---")]
	[DataRow("a \\| b\n--- | ---")]
	[DataRow("a | b\n\n--- | ---")]
	[DataRow("--- | ---\na | b")]
	[DataRow("a | b --- | ---")]
	[DataRow("a | b\n--- \\| ---")]
	[DataRow("a | b\n--- | -- -")]
	[DataRow("a | b\n:: | ---")]
	[DataRow("a | b\n | ")]
	[DataRow("\n|")]
	[DataRow("\n--- |")]
	[DataRow("a || b\nc || d")]
	public void ProseWithAPipeIsNoTable(string text) => Assert.IsFalse(HoldsLineStructure(text));

	[TestMethod]
	[DataRow("| one\n| two")]
	[DataRow("- one\n- two")]
	[DataRow("- \n- ")]
	[DataRow("1. one\n20) two")]
	[DataRow("text\n```")]
	[DataRow("~~~")]
	public void AListAFenceAndTwoLinesThatOpenWithAPipeHoldStructure(string text) =>
		Assert.IsTrue(HoldsLineStructure(text));

	[TestMethod]
	public void AnElementCountsAsTheTextOfItsCell()
	{
		// Each text after the first stands behind an element.
		Assert.IsTrue(HoldsLineStructure("\n", " | Purpose\n--- | ---\n"));
		Assert.IsTrue(HoldsLineStructure("Name | ", "\n--- | ---\n"));
		Assert.IsFalse(HoldsLineStructure("Name ", "\n--- | ---\n"));
		Assert.IsFalse(HoldsLineStructure("Name | Purpose\n--- | ", "\n"));
		Assert.IsFalse(HoldsLineStructure("Name | Purpose\n", "--- | ---\n"));

		// The body opens with an element, so its first text does too.
		Assert.IsTrue(
			DocMarkdown.HoldsLineStructure([" | Purpose\n--- | ---"], opensWithText: false)
		);

		Assert.IsFalse(DocMarkdown.HoldsLineStructure(["| Purpose\n--- |"], opensWithText: false));
	}

	[TestMethod]
	[DataRow("---", "|", true)]
	[DataRow(":--", "|", true)]
	[DataRow("---|---", null, true)]
	[DataRow(":--|--:", "text", true)]
	[DataRow("-", "text", true)]
	[DataRow("--", "text", false)]
	[DataRow("---", null, false)]
	[DataRow("||", "text", false)]
	[DataRow("a-b", "|", false)]
	public void AWordOpensALineOfMarkdownOnlyAsAMarkOrADelimiterRow(
		string word,
		string? next,
		bool expected
	)
	{
		Assert.AreEqual(expected, DocMarkdown.OpensALine(word, next));
	}

	[TestMethod]
	public void NoFillWritesATable()
	{
		const string text =
			"Name | Purpose --- | --- id | Identifier :--|--: and more ---|--- text";

		foreach (int width in Enumerable.Range(1, text.Length))
		{
			List<DocAtom> atoms = [];
			DocFill.AddWords(atoms, text, attached: false);

			List<string> lines = DocFill.LayOut(
				atoms,
				DocLayoutFixtures.ReprintLayout(contentWidth: width)
			);

			Assert.AreEqual(text, string.Join(" ", lines));
			Assert.IsFalse(HoldsLineStructure(string.Join("\n", lines)), $"width {width}");
		}
	}

	private static bool HoldsLineStructure(params string[] texts) =>
		DocMarkdown.HoldsLineStructure(texts, opensWithText: true);
}
