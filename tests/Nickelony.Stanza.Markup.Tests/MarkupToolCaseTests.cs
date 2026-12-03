using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Paths;
using Nickelony.Stanza.Tests.Shared;

using static Nickelony.Stanza.Markup.Tests.MarkupFixtures;
using static Nickelony.Stanza.Tests.Shared.MarkupFormatFixtures;

namespace Nickelony.Stanza.Markup.Tests;

[TestClass]
public sealed class MarkupToolCaseTests
{
	[TestMethod]
	public void ANameTakesTheCaseItsDirectoryListsUnlessTwoNamesShareItsLetters()
	{
		MarkupListedNames names = new(["A.xml", "a.xml", "Only.xml"]);

		Assert.AreEqual("A.xml", names.ToListedName("A.xml"));
		Assert.AreEqual("a.xml", names.ToListedName("a.xml"));
		Assert.AreEqual("Only.xml", names.ToListedName("ONLY.XML"));

		// The name matches two listed names in another case, so it keeps its own spelling and names neither.
		Assert.AreEqual("A.XML", names.ToListedName("A.XML"));
		Assert.AreEqual("missing.xml", names.ToListedName("missing.xml"));
	}

	[TestMethod]
	public void TwoSpellingsOfAFileThatDifferInCaseGiveOnePathWhereTheDirectoryIgnoresCase()
	{
		using TempDirectory directory = new();

		string file = directory.Write("Real/Sample.xml", string.Empty);
		string other = Path.Combine(directory.Root, "REAL", "sample.XML");

		if (!File.Exists(other))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no file."
			);
		}

		MarkupRealPaths realPaths = new();
		string real = realPaths.GetRealPath(file);

		Assert.AreEqual(real, realPaths.GetRealPath(other));
		Assert.EndsWith(Path.Combine("Real", "Sample.xml"), real);
	}

	[TestMethod]
	[DataRow("a directory", new[] { "cased" })]
	[DataRow("each path", new[] { "cased/A.xml", "cased/a.xml" })]
	[DataRow("a glob", new[] { "cased/*.xml" })]
	public void TwoFilesWhoseNamesDifferInCaseAloneAreBothChecked(string named, string[] arguments)
	{
		using TempDirectory directory = new();
		CreateCaseSensitiveDirectory(directory, "cased");

		RunResult result = Run(directory, ["check", .. arguments]);

		Assert.AreEqual(1, result.ExitCode, named);
		Assert.Contains("cased/A.xml", result.Output, named);
		Assert.Contains("cased/a.xml", result.Output, named);
		Assert.Contains("2 file(s) need formatting.", result.Output, named);
	}

	[TestMethod]
	public void TwoFilesWhoseNamesDifferInCaseAloneAreBothFormatted()
	{
		using TempDirectory directory = new();
		CreateCaseSensitiveDirectory(directory, "cased");

		RunResult result = Run(directory, "format", "cased");

		Assert.AreEqual(0, result.ExitCode);
		Assert.AreEqual(LineFeed(Formatted), directory.Read("cased/A.xml"));

		Assert.AreEqual(
			LineFeed(Formatted).Replace("two", "three", StringComparison.Ordinal),
			directory.Read("cased/a.xml")
		);
	}

	[TestMethod]
	public void AnEditorConfigThatTwoSpellingsOfItsDirectoryReachWarnsOnce()
	{
		using TempDirectory directory = new();

		_ = directory.Write("sub/.editorconfig", "[*.xml]\nnot a pair\n");
		_ = directory.Write("sub/a.xml", LineFeed(Formatted));
		_ = directory.Write("sub/b.xml", LineFeed(Formatted));

		if (!File.Exists(Path.Combine(directory.Root, "SUB", "b.xml")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no file."
			);
		}

		RunResult result = Run(directory, "check", "sub/a.xml", "SUB/b.xml");
		string report = result.Output + result.Error;

		Assert.AreEqual(1, report.Split("is not a key with a value").Length - 1, report);
	}

	[TestMethod]
	public void AMissingPathThatTwoArgumentsSpellInAnotherCaseIsReportedOnce()
	{
		using TempDirectory directory = new();
		_ = directory.Write("sub/a.xml", LineFeed(Formatted));

		if (!Directory.Exists(Path.Combine(directory.Root, "SUB")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the two spellings name two paths."
			);
		}

		RunResult result = Run(directory, "check", "sub/missing.xml", "SUB/MISSING.xml");
		string report = result.Output + result.Error;

		Assert.AreEqual(1, report.Split("does not exist").Length - 1, report);
	}

	// Writes A.xml and a.xml, each needing a format, to a directory that tells names apart by case.
	private static void CreateCaseSensitiveDirectory(TempDirectory directory, string name)
	{
		_ = CaseSensitiveDirectory.Create(directory, name);

		_ = directory.Write($"{name}/A.xml", LineFeed(Source));

		_ = directory.Write(
			$"{name}/a.xml",
			LineFeed(Source).Replace("two", "three", StringComparison.Ordinal)
		);
	}
}
