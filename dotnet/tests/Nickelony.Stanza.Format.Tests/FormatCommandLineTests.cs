using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Cli;
using Nickelony.Stanza.Format.Planning;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed class FormatCommandLineTests
{
	[TestMethod]
	public void ARunWithNoArgumentFormatsTheChangedFilesOfTheWorkingDirectory()
	{
		FormatCommandLine line = Parse([]);

		Assert.AreEqual(
			new FormatOptions(All: false, Check: false, Path: ".", Layout: null),
			line.Options
		);
	}

	[TestMethod]
	public void APositionalArgumentIsThePath()
	{
		FormatCommandLine line = Parse(["--all", "src/App.slnx"]);

		Assert.IsTrue(line.Options.All);
		Assert.AreEqual("src/App.slnx", line.Options.Path);
	}

	[TestMethod]
	public void ASecondPathIsRefused()
	{
		Assert.AreEqual(
			"only one path can be formatted, and 'a' was named before 'b'.",
			ReadError(["a", "b"])
		);
	}

	[TestMethod]
	public void AnEmptyPathIsRefused() => Assert.AreEqual("the path is empty.", ReadError([""]));

	[TestMethod]
	public void ABareDashIsRefused() => Assert.AreEqual("unknown option '-'.", ReadError(["-"]));

	[TestMethod]
	public void TheEndOfTheOptionsLetsAPathStartWithADash() =>
		Assert.AreEqual("-app", Parse(["--", "-app"]).Options.Path);

	[TestMethod]
	[DataRow("csharpier", "CSharpier")]
	[DataRow("Whitespace", "Whitespace")]
	[DataRow("NONE", "None")]
	public void ALayoutIsReadWhateverItsCase(string value, string layout)
	{
		Assert.AreEqual(layout, Parse(["--layout", value]).Options.Layout.ToString());
		Assert.AreEqual(layout, Parse([$"--layout={value}"]).Options.Layout.ToString());
	}

	[TestMethod]
	public void AnUnknownLayoutNamesTheKnownOnes()
	{
		Assert.AreEqual(
			"unknown layout 'prettier'. Known layouts: csharpier, whitespace, none.",
			ReadError(["--layout", "prettier"])
		);
	}

	[TestMethod]
	[DataRow("--layout")]
	[DataRow("--layout=")]
	public void AnEmptyLayoutIsAMissingValue(string option) =>
		Assert.AreEqual("the --layout option needs a value.", ReadError([option]));

	[TestMethod]
	public void AnOptionIsNeverTakenAsTheLayout() =>
		Assert.AreEqual("the --layout option needs a value.", ReadError(["--layout", "--all"]));

	[TestMethod]
	public void ARefIsReadAfterSinceWhetherOrNotAnEqualsSignJoinsThem()
	{
		Assert.AreEqual("origin/main", Parse(["--since", "origin/main"]).Options.Since);
		Assert.AreEqual("origin/main", Parse(["--since=origin/main", "--check"]).Options.Since);
		Assert.IsNull(Parse([]).Options.Since);
	}

	[TestMethod]
	[DataRow("--since")]
	[DataRow("--since=")]
	public void AnEmptySinceIsAMissingValue(string option) =>
		Assert.AreEqual("the --since option needs a value.", ReadError([option]));

	[TestMethod]
	public void AnOptionIsNeverTakenAsTheRef() =>
		Assert.AreEqual("the --since option needs a value.", ReadError(["--since", "--check"]));

	[TestMethod]
	public void ARefThatStartsWithADashIsRefusedSoGitCannotReadItAsAnOption()
	{
		Assert.AreEqual(
			"the ref '-x' starts with a dash, which git would read as an option.",
			ReadError(["--since=-x"])
		);
	}

	[TestMethod]
	public void SinceAndAllAreRefusedTogetherWhicheverComesFirst()
	{
		const string expected =
			"--since scopes a run to the changed files, so it cannot be combined with --all.";

		Assert.AreEqual(expected, ReadError(["--since", "main", "--all"]));
		Assert.AreEqual(expected, ReadError(["--all", "--since", "main"]));
	}

	[TestMethod]
	public void ResetAndCheckAreRefusedTogetherWhicheverComesFirst()
	{
		const string expected =
			"--reset cannot be combined with --check, as a check would have to reset and format a copy of the projects. "
			+ "To enforce the reset, run 'stanza-format --reset --all', then 'git diff --exit-code'.";

		Assert.AreEqual(expected, ReadError(["--reset", "--check"]));
		Assert.AreEqual(expected, ReadError(["--check", "--since", "main", "--reset"]));
	}

	[TestMethod]
	public void SinceScopesACheckToo()
	{
		FormatOptions options = Parse(["--check", "--since", "main"]).Options;

		Assert.IsTrue(options.Check);
		Assert.AreEqual("main", options.Since);
	}

	[TestMethod]
	[DataRow("--since", "origin/main", "origin/dev")]
	[DataRow("--layout", "csharpier", "whitespace")]
	public void ARepeatedValueOptionIsAnErrorWhateverItsSpelling(
		string option,
		string first,
		string second
	)
	{
		Assert.AreEqual(
			$"the {option} option was given more than once.",
			ReadError([option, first, $"{option}={second}"])
		);

		Assert.AreEqual(
			$"the {option} option was given more than once.",
			ReadError([$"{option}={first}", option, second])
		);
	}

	[TestMethod]
	public void EachIncludeIsKeptInOrderWhetherOrNotAnEqualsSignJoinsIt()
	{
		Assert.AreSequenceEqual(
			["src", "-dash.cs", "src"],

			Parse([
				"--include",
				"src",
				"--include=-dash.cs",
				"--all",
				"--include=src",
			]).Options.Includes
		);

		Assert.IsEmpty(Parse([]).Options.Includes);
	}

	[TestMethod]
	[DataRow("--include")]
	[DataRow("--include=")]
	public void AnEmptyIncludeIsAMissingValue(string option) =>
		Assert.AreEqual("the --include option needs a value.", ReadError([option]));

	[TestMethod]
	public void AnOptionIsNeverTakenAsAnInclude() =>
		Assert.AreEqual("the --include option needs a value.", ReadError(["--include", "--all"]));

	[TestMethod]
	public void AnIncludeLeavesThePathToTheSolution()
	{
		FormatOptions options = Parse(["--include", "src/A.cs", "App.slnx"]).Options;

		Assert.AreEqual("App.slnx", options.Path);
		Assert.AreSequenceEqual(["src/A.cs"], options.Includes);
	}

	[TestMethod]
	public void ExcludesCanRepeatAlongsideIncludesAndTheSolutionPath()
	{
		FormatOptions options = Parse([
			"--exclude",
			"**/obj/**",
			"--include",
			"src",
			"--exclude=-*.cs",
			"App.slnx",
		]).Options;

		Assert.AreEqual("App.slnx", options.Path);
		Assert.AreSequenceEqual(["src"], options.Includes);
		Assert.AreSequenceEqual(["**/obj/**", "-*.cs"], options.Excludes);
	}

	[TestMethod]
	public void AnExcludeNeedsAValueAndNeverTakesAnOption()
	{
		const string expected = "the --exclude option needs a value.";

		Assert.AreEqual(expected, ReadError(["--exclude"]));
		Assert.AreEqual(expected, ReadError(["--exclude="]));
		Assert.AreEqual(expected, ReadError(["--exclude", "--all"]));
	}

	[TestMethod]
	public void AnUnknownOptionIsRefused() =>
		Assert.AreEqual("unknown option '--solution'.", ReadError(["--solution", "a.slnx"]));

	private static FormatCommandLine Parse(string[] args)
	{
		Assert.IsTrue(
			FormatCommandLine.TryParse(args, out FormatCommandLine? line, out string? error),
			error
		);

		return line;
	}

	private static string? ReadError(string[] args)
	{
		Assert.IsFalse(FormatCommandLine.TryParse(args, out _, out string? error));
		return error;
	}
}
