using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Paths;
using Nickelony.Stanza.Tests.Shared;

using static Nickelony.Stanza.Markup.Tests.MarkupFixtures;
using static Nickelony.Stanza.Markup.Tests.MarkupFormatFixtures;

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
	[DataRow("generated/auto.xml", "Generated/**", false)]
	[DataRow("Generated/auto.xml", "Generated/Auto.xml", false)]
	[DataRow("generated", "Generated/**", false)]
	[DataRow("generated/*.xml", "Generated/**", false)]
	[DataRow("generated/auto.xml", "Generated/Auto.xml", true)]
	[DataRow("generated", "Generated/**", true)]
	public void ADisabledFileKeepsItsSettingsWhenTheArgumentChangesCase(
		string argument,
		string glob,
		bool linked
	)
	{
		using TempDirectory directory = new();

		string name = linked ? "Target/Auto.xml" : "Generated/Auto.xml";
		string path = directory.Write(name, LineFeed(Source));

		_ = directory.Write(
			".editorconfig",
			MarkupFixtures.EditorConfig($"[{glob}]\nstanza_markup_enabled = false\n")
		);

		if (
			linked
			&& !TempDirectory.TryCreateDirectoryLink(
				Path.Combine(directory.Root, "Generated"),
				Path.GetDirectoryName(path)!
			)
		)
		{
			Assert.Inconclusive("This machine cannot create a linked directory.");
		}

		if (!File.Exists(Path.Combine(directory.Root, "generated", "auto.xml")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no file."
			);
		}

		RunResult result = Run(directory, "format", argument);

		Assert.AreEqual(0, result.ExitCode, result.Error);
		Assert.AreEqual(LineFeed(Source), directory.Read(name));

		if (argument.EndsWith("auto.xml", StringComparison.Ordinal))
			Assert.Contains($"{argument}: is disabled by its .editorconfig", result.Error);
	}

	[TestMethod]
	public void AProfileAndItsRulesFollowTheListedCaseEvenThroughADirectoryArgument()
	{
		using TempDirectory directory = new();
		_ = directory.Write("Docs/Help.extra", Member("<summary>First.\n\nSecond.</summary>"));

		_ = directory.Write(
			".editorconfig",

			MarkupFixtures.EditorConfig(
				"[Docs/Help.extra]\nstanza_markup_profile = xml\nstanza_markup_doc_reprint = members\n"
			)
		);

		if (!Directory.Exists(Path.Combine(directory.Root, "docs")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no directory."
			);
		}

		RunResult result = Run(directory, "check", "docs");

		Assert.AreEqual(1, result.ExitCode, result.Error);
		Assert.Contains("docs/Help.extra", result.Output);

		RunResult forced = Run(directory, "check", "--profile", "xml", "docs");

		Assert.AreEqual(0, forced.ExitCode, forced.Error);
		Assert.Contains("holds no file", forced.Error);
	}

	[TestMethod]
	public void FormattingByAnotherCaseKeepsTheListedNameForTheNextRun()
	{
		using TempDirectory directory = new();

		_ = directory.Write("Book.extra", LineFeed(Source));

		_ = directory.Write(
			".editorconfig",
			MarkupFixtures.EditorConfig("[Book.extra]\nstanza_markup_profile = xml\n")
		);

		if (!File.Exists(Path.Combine(directory.Root, "book.EXTRA")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no file."
			);
		}

		RunResult result = Run(directory, "format", "book.EXTRA");

		Assert.AreEqual(0, result.ExitCode, result.Error);
		Assert.Contains("formatted book.EXTRA", result.Output);
		Assert.AreEqual(LineFeed(Formatted), directory.Read("Book.extra"));

		RunResult check = Run(directory, "check", "--strict", ".");

		Assert.AreEqual(0, check.ExitCode, check.Error);
	}

	[TestMethod]
	public void ASectionInAnotherCaseDoesNotDisableTheListedFile()
	{
		using TempDirectory directory = new();

		_ = directory.Write("Generated/Auto.xml", LineFeed(Source));

		_ = directory.Write(
			".editorconfig",
			MarkupFixtures.EditorConfig("[generated/**]\nstanza_markup_enabled = false\n")
		);

		if (!File.Exists(Path.Combine(directory.Root, "generated", "Auto.xml")))
		{
			ExpectedSkip.Skip(
				"This volume tells names apart by case, so the other spelling names no file."
			);
		}

		RunResult result = Run(directory, "check", "generated/Auto.xml");

		Assert.AreEqual(1, result.ExitCode, result.Error);
		Assert.Contains("generated/Auto.xml", result.Output);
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
