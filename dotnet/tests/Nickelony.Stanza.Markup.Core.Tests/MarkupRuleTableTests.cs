using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Markup.Core.Tests;

[TestClass]
public sealed class MarkupRuleTableTests
{
	private const string Separate = MarkupDiagnostics.SeparateMultiLineMarkupElementsId;
	private const string KeepTogether = MarkupDiagnostics.KeepMultiLineMarkupElementsTogetherId;
	private const string Cap = MarkupDiagnostics.CollapseExtraBlankLinesBetweenMarkupElementsId;
	private const string Marker = MarkupDiagnostics.SeparateMarkupCommentMarkerFromTextId;
	private const string SpacedSlash = MarkupDiagnostics.SeparateSlashOfSelfClosingMarkupElementId;
	private const string TightSlash = MarkupDiagnostics.KeepSlashOfSelfClosingMarkupElementTightId;

	[TestMethod]
	public void AFileThatSetsNothingGetsTheToolDefaults()
	{
		MarkupJudged judged = MarkupRuleTable.Resolve(MarkupRuleSet.None, MarkupRuleSet.None);

		Assert.IsTrue(judged.Measured.Contains(Separate));
		Assert.IsTrue(judged.Measured.Contains(Cap));
		Assert.IsTrue(judged.Measured.Contains(Marker));
		Assert.IsFalse(judged.Measured.Contains(KeepTogether));

		Assert.IsFalse(
			judged.Measured.Contains(SpacedSlash) || judged.Measured.Contains(TightSlash)
		);

		Assert.IsFalse(judged.GapOwners.Contains(KeepTogether));
	}

	[TestMethod]
	public void AToolDefaultSetToNoneStaysOff()
	{
		MarkupJudged judged = MarkupRuleTable.Resolve(
			MarkupRuleSet.None,
			MarkupRuleSet.From([Separate, Cap])
		);

		Assert.IsFalse(judged.Measured.Contains(Separate));
		Assert.IsFalse(judged.Measured.Contains(Cap));
		Assert.IsTrue(judged.Measured.Contains(Marker));
	}

	[TestMethod]
	public void AFileThatEnablesOnlyTheTightHalfHandsItTheGap()
	{
		MarkupJudged judged = MarkupRuleTable.Resolve(
			MarkupRuleSet.From([KeepTogether]),
			MarkupRuleSet.None
		);

		Assert.IsFalse(judged.Measured.Contains(Separate));
		Assert.IsTrue(judged.Measured.Contains(KeepTogether));
		Assert.IsTrue(judged.GapOwners.Contains(KeepTogether));
	}

	[TestMethod]
	[DataRow(Separate, KeepTogether)]
	[DataRow(SpacedSlash, TightSlash)]
	public void AFileThatEnablesBothHalvesGetsTheDefaultHalf(string defaultHalf, string other)
	{
		MarkupJudged judged = MarkupRuleTable.Resolve(
			MarkupRuleSet.From([defaultHalf, other]),
			MarkupRuleSet.None
		);

		Assert.IsTrue(judged.Measured.Contains(defaultHalf));
		Assert.IsFalse(judged.Measured.Contains(other));
		Assert.IsFalse(judged.GapOwners.Contains(other));
	}
}
