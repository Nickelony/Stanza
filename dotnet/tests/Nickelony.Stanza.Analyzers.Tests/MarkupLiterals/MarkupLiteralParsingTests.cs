using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.MarkupLiterals;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Core.Xml;

namespace Nickelony.Stanza.Analyzers.Tests.MarkupLiterals;

[TestClass]
public sealed class MarkupLiteralParsingTests
{
	private static MarkupOptions Scope(bool containersOnly = false) =>
		new(new MarkupPolicy(containersOnly));

	private static MarkupOptions Budget(int maxBlankLines) => new(default, maxBlankLines);

	// Roslyn counts a line separator as a line break inside a value line, so the file line runs ahead of the value line there.
	[TestMethod]
	public void EachValueLineMapsToTheFileLineItStartsOn()
	{
		var lines = new MarkupValueLines("a\r\nb\u2028c\nd");

		Assert.AreEqual(0, lines.GetFileLineIndex(0));
		Assert.AreEqual(1, lines.GetFileLineIndex(1));
		Assert.AreEqual(3, lines.GetFileLineIndex(2));
		Assert.AreEqual(3, lines.GetFileLineIndex(5));

		Assert.AreEqual(
			(2, 5),
			lines.GetFileLineAndOffset(lineIndex: 1, offsetInLine: 3, indentationLength: 4)
		);
	}

	public static IEnumerable<object[]> ValueTexts { get; } =
	[
		[""],
		["a"],
		["a\r\nb\u2028c\nd"],
		["\u0085\u2028\u2029"],
		["ab\u2028\u2028cd\u2029\r\n\u0085ef\r"],
		["a\n\nb\r\n\r\nc"],
		["x\u2028\ny\u2029\r\nz\u0085"],
	];

	// A walk from the line start for every offset, as a reference the class must match.
	private static (int FileLineIndex, int FileLineOffset) MapByWalking(
		string text,
		int lineIndex,
		int offsetInLine,
		int indentationLength
	)
	{
		var lines = new List<(int FileLine, int Start)> { (0, 0) };
		int line = 0;

		for (int offset = 0; offset < text.Length; offset++)
		{
			if (text[offset] is '\r' or '\n')
			{
				if (text[offset] == '\r' && offset + 1 < text.Length && text[offset + 1] == '\n')
					offset++;

				line++;
				lines.Add((line, offset + 1));
			}
			else if (StanzaText.IsExtraLineBreak(text[offset]))
			{
				line++;
			}
		}

		(int fileLine, int start) =
			lineIndex < lines.Count ? lines[lineIndex] : (line, text.Length);

		int fileLineOffset = indentationLength;

		for (int offset = 0; offset < offsetInLine && start + offset < text.Length; offset++)
		{
			if (StanzaText.IsExtraLineBreak(text[start + offset]))
			{
				fileLine++;
				fileLineOffset = indentationLength;

				continue;
			}

			fileLineOffset++;
		}

		return (fileLine, fileLineOffset);
	}

	[TestMethod]
	[DynamicData(nameof(ValueTexts))]
	public void EveryLineAndOffsetMapsAsTheWalkFromTheLineStartDoes(string text)
	{
		var lines = new MarkupValueLines(text);

		for (int lineIndex = 0; lineIndex <= text.Length + 2; lineIndex++)
		{
			for (int offset = -1; offset <= text.Length + 2; offset++)
			{
				AssertMapsAsTheWalkDoes(text, lines, lineIndex, offset, indentation: 0);
				AssertMapsAsTheWalkDoes(text, lines, lineIndex, offset, indentation: 3);
			}
		}
	}

	private static void AssertMapsAsTheWalkDoes(
		string text,
		MarkupValueLines lines,
		int lineIndex,
		int offset,
		int indentation
	)
	{
		(int, int) expected = MapByWalking(
			text,
			lineIndex,
			offsetInLine: offset,
			indentationLength: indentation
		);

		(int, int) actual = lines.GetFileLineAndOffset(
			lineIndex,
			offsetInLine: offset,
			indentationLength: indentation
		);

		if (expected != actual)
		{
			Assert.Fail(
				$"line {lineIndex}, offset {offset}, indentation {indentation}: {expected} became {actual}."
			);
		}
	}

	[TestMethod]
	[DoNotParallelize]
	public void ManyOffsetsOfOneLineAreMappedInUnderTwoSeconds()
	{
		// A walk from the line start for every offset takes about a second and a half for twenty thousand offsets
		// and grows with their square, so these forty thousand take it about six, far past the limit.
		string text = new string('a', 200_000) + "\u2028" + new string('b', 300_000);

		LinearCost.AssertWalkEndsWithin(
			milliseconds: 2_000,
			text,

			_ =>
			{
				var lines = new MarkupValueLines(text);
				long column = 0;

				for (int offset = 0; offset < 40_000; offset++)
				{
					column += lines
						.GetFileLineAndOffset(
							lineIndex: 0,
							offsetInLine: offset * 10,
							indentationLength: 4
						)
						.FileLineOffset;
				}

				Assert.IsGreaterThan(0, column);
			}
		);
	}

	[TestMethod]
	public void AGapBesideAWrappedLeafKeepsItsBlankLineUnderContainers()
	{
		const string wrapped = "<root>\n  <child\n    prop=\"1\" />\n\n  <child />\n</root>\n";
		const string singleLine = "<root>\n  <child />\n\n  <child />\n</root>\n";

		Assert.IsEmpty(
			MarkupLiteralAnalysis.ReadRemovals(
				text: wrapped,
				markup: Scope(containersOnly: true),
				judged: default,
				id: MarkupDiagnostics.KeepSingleLineMarkupElementsTogetherId,
				cancellationToken: CancellationToken.None
			)
		);

		Assert.HasCount(
			1,

			MarkupLiteralAnalysis.ReadRemovals(
				text: singleLine,
				markup: Scope(containersOnly: true),
				judged: default,
				id: MarkupDiagnostics.KeepSingleLineMarkupElementsTogetherId,
				cancellationToken: CancellationToken.None
			)
		);
	}

	[TestMethod]
	public void TheCapOwnsARunAboveTheBudgetAndTheTightRuleTheRest()
	{
		const string markup = "<root>\n  <a>1</a>\n\n\n  <b>2</b>\n</root>\n";

		Assert.HasCount(
			1,
			Removals(markup, 1, MarkupDiagnostics.CollapseExtraBlankLinesBetweenMarkupElementsId)
		);

		Assert.IsEmpty(
			Removals(markup, 1, MarkupDiagnostics.KeepSingleLineMarkupElementsTogetherId)
		);

		Assert.HasCount(
			1,
			Removals(markup, 2, MarkupDiagnostics.KeepSingleLineMarkupElementsTogetherId)
		);

		Assert.IsEmpty(
			Removals(markup, 2, MarkupDiagnostics.CollapseExtraBlankLinesBetweenMarkupElementsId)
		);
	}

	private static ImmutableArray<MarkupRemoval> Removals(string text, int maxBlankLines, string id)
	{
		return MarkupLiteralAnalysis.ReadRemovals(
			text,
			markup: Budget(maxBlankLines),
			judged: default,
			id,
			cancellationToken: CancellationToken.None
		);
	}
}
