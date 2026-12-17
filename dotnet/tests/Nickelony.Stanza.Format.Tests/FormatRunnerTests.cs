using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Format.Running;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed class FormatRunnerTests
{
	[TestMethod]
	public void AFilteredScanKeepsDiagnosticsAndFileNamesThatMentionNotes()
	{
		using StringWriter output = new();

		FormatRunner.WriteScanReport(
			output,

			"note: Readme.md: skipped.\r\nnote: draft (1): is disabled.\n"
				+ "warning: note: here\nnote: file.xml(1,1): error ZA2901: bad.\nerror: bad"
		);

		Assert.AreEqual(
			"warning: note: here\nnote: file.xml(1,1): error ZA2901: bad.\nerror: bad\n",
			output.ToString().ReplaceLineEndings("\n")
		);
	}

	[TestMethod]
	public void AnEditToTheLastByteOfALargeFileRepeatsTheStepWithoutChangingTheFileLength()
	{
		using TempDirectory directory = new(editorConfig: false);
		string prefix = "// " + new string('x', 96 * 1024);

		_ = directory.Write("watched.cs", prefix + "a");
		_ = directory.Write("next.cs", prefix + "b");

		_ = directory.Write(
			"edit.proj",

			"""
			<Project>
				<Target Name="Edit">
					<Copy SourceFiles="next.cs" DestinationFiles="watched.cs" />
				</Target>
			</Project>
			"""
		);

		FormatStep step = BuildStep(
			title: "Edit",
			kind: FormatStepKind.Commands,
			command: ["msbuild", "edit.proj", "-t:Edit", "-nologo"],
			watched: ["watched.cs"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		Assert.IsEmpty(Run(root: directory.Root, output, error, steps: [step], check: false));
		Assert.Contains("Pass 1 changed a file", output.ToString());
		Assert.DoesNotContain("Pass 2", output.ToString());
	}

	[TestMethod]
	public void MovingAZeroByteBetweenWatchedFilesRepeatsTheStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("left.cs", "// left\0");
		_ = directory.Write("right.cs", "// right");
		_ = directory.Write("next-left.cs", "// left");
		_ = directory.Write("next-right.cs", "\0// right");

		_ = directory.Write(
			"move.proj",

			"""
			<Project>
				<Target Name="Move">
					<Copy SourceFiles="next-left.cs;next-right.cs" DestinationFiles="left.cs;right.cs" />
				</Target>
			</Project>
			"""
		);

		FormatStep step = BuildStep(
			title: "Move",
			kind: FormatStepKind.Commands,
			command: ["msbuild", "move.proj", "-t:Move", "-nologo"],
			watched: ["left.cs", "right.cs"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		Assert.IsEmpty(Run(root: directory.Root, output, error, steps: [step], check: false));
		Assert.Contains("Pass 1 changed a file", output.ToString());
		Assert.DoesNotContain("Pass 2", output.ToString());
	}

	[TestMethod]
	public void CreatingAnEmptyWatchedFileRepeatsTheStepButChangingItsNeighborDoesNot()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			"create.proj",

			"""
			<Project>
				<Target Name="Create">
					<Touch Files="empty.cs" AlwaysCreate="true" />
					<WriteLinesToFile File="neighbor.cs" Lines="more" Overwrite="false" />
				</Target>
			</Project>
			"""
		);

		FormatStep step = BuildStep(
			title: "Create",
			kind: FormatStepKind.Commands,
			command: ["msbuild", "create.proj", "-t:Create", "-nologo"],
			watched: ["empty.cs"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		Assert.IsEmpty(Run(root: directory.Root, output, error, steps: [step], check: false));

		Assert.HasCount(
			2,
			directory.Read("neighbor.cs").Split('\n', StringSplitOptions.RemoveEmptyEntries)
		);
	}

	[TestMethod]
	public void AStepThatKeepsChangingAFileRunsThreeTimesAndSaysTheLastOneStillChangedIt()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("watched.txt", "start\n");

		_ = directory.Write(
			"grow.proj",

			"""
			<Project>
				<Target Name="Grow">
					<WriteLinesToFile File="watched.txt" Lines="more" Overwrite="false" />
				</Target>
			</Project>
			"""
		);

		FormatStep grow = BuildStep(
			title: "Grow",
			kind: FormatStepKind.Commands,
			command: ["msbuild", "grow.proj", "-t:Grow", "-nologo"],
			watched: ["watched.txt"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [grow],
			check: false
		);

		string text = output.ToString();

		Assert.IsEmpty(failed);
		Assert.Contains("Pass 1 changed a file, so the step runs again.", text);
		Assert.Contains("Pass 2 changed a file, so the step runs again.", text);
		Assert.Contains("Pass 3 still changed a file, so a second run of stanza-format", text);
		Assert.DoesNotContain("Pass 4", text);

		Assert.HasCount(
			4,
			directory.Read("watched.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries)
		);
	}

	[TestMethod]
	public void AWriteRunStopsAtTheFirstStepThatFailsAndACheckGoesOn()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("conflict.txt", "<<<<<<< ours\n");

		TestGit.Init(directory.Root);

		FormatStep markers = BuildStep("Merge markers", FormatStepKind.Markers);
		FormatStep later = BuildStep("Later", FormatStepKind.Commands, command: ["--version"]);

		using StringWriter writeOutput = new();
		using StringWriter writeError = new();

		ImmutableArray<FormatStep> stopped = Run(
			root: directory.Root,
			output: writeOutput,
			error: writeError,
			steps: [markers, later],
			check: false
		);

		Assert.AreSequenceEqual([markers], stopped);
		Assert.Contains("    conflict.txt", writeOutput.ToString());
		Assert.DoesNotContain("==> Later", writeOutput.ToString());

		using StringWriter checkOutput = new();
		using StringWriter checkError = new();

		ImmutableArray<FormatStep> reported = Run(
			root: directory.Root,
			output: checkOutput,
			error: checkError,
			steps: [markers, later],
			check: true
		);

		Assert.AreSequenceEqual([markers], reported);
		Assert.Contains("==> Later", checkOutput.ToString());
	}

	[TestMethod]
	public void TheErrorStreamOfACommandReachesTheErrorWriterAndTheRunEnds()
	{
		using TempDirectory directory = new(editorConfig: false);

		FormatStep missing = BuildStep(
			"Missing",
			FormatStepKind.Commands,
			["stanza-no-such-command"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		FormatRunException exception = Assert.ThrowsExactly<FormatRunException>(() =>
			_ = Run(root: directory.Root, output, error, steps: [missing], check: false)
		);

		Assert.StartsWith(
			"Missing could not run, as the command exited with code",
			exception.Message
		);

		Assert.Contains("Could not execute because the specified command", error.ToString());
		Assert.DoesNotContain("Could not execute", output.ToString());
	}

	[TestMethod]
	public void ASourceTheCheckListedEndsTheRunWhenNoManifestLetsTheServerStart()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("A.cs", "class  A{}\n");

		// The check lists A.cs and exits with the change code, and no tool manifest lets the server command start.
		_ = directory.Write(
			"Check.cs",

			"""
			System.Console.WriteLine("./A.cs: error: Was not formatted.");
			System.Console.WriteLine("Checked 1 files in 1ms.");
			return 1;
			"""
		);

		FormatStep layout = BuildStep(
			"Source layout",
			FormatStepKind.SourceLayout,
			command: ["run", "Check.cs"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		FormatRunException exception = Assert.ThrowsExactly<FormatRunException>(() =>
			_ = Run(
				root: directory.Root,
				output,
				error,
				steps: [layout with { ChangeExitCodes = [1] }],
				check: true
			)
		);

		Assert.StartsWith("The CSharpier server exited with code ", exception.Message);
		Assert.Contains(" before it started.", exception.Message);
	}

	[TestMethod]
	public void AMarkupFindingFailsTheCheckAndTheLaterStepsStillRun()
	{
		using TempDirectory directory = new(editorConfig: false);

		// The markup check exits with 2 for a warning under --strict, and the check reports it as a finding.
		_ = directory.Write(
			"Check.cs",

			"""
			System.Console.WriteLine("a.xml: warning: a key it does not read");
			return 2;
			"""
		);

		FormatStep markup = BuildStep(
			"Markup files",
			FormatStepKind.Markup,
			command: ["run", "Check.cs"]
		) with
		{
			ChangeExitCodes = [1, 2],
		};

		FormatStep later = BuildStep("Later", FormatStepKind.Commands, command: ["--version"]);

		using StringWriter output = new();
		using StringWriter error = new();

		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [markup, later],
			check: true
		);

		Assert.AreSequenceEqual([markup], failed);
		Assert.Contains("a.xml: warning: a key it does not read", output.ToString());
		Assert.Contains("==> Later", output.ToString());
	}

	[TestMethod]
	public void ACheckStepReportsEveryCommandThatWouldChangeAFile()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("One.cs", "System.Console.WriteLine(\"first batch\");\nreturn 2;\n");
		_ = directory.Write("Two.cs", "System.Console.WriteLine(\"second batch\");\nreturn 2;\n");

		FormatStep diagnostics = new(
			Title: "Analyzers",
			Kind: FormatStepKind.Diagnostics,

			Commands:
			[
				["run", "One.cs"],
				["run", "Two.cs"],
			],

			Watched: [],
			ChangeExitCodes: [2],
			WorkingDirectory: "."
		);

		using StringWriter output = new();
		using StringWriter error = new();

		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [diagnostics],
			check: true
		);

		Assert.AreSequenceEqual([diagnostics], failed);
		Assert.Contains("first batch", output.ToString());
		Assert.Contains("second batch", output.ToString());
	}

	[TestMethod]
	public void ASourceLayoutCheckReadsTheReportOfEachBatchOfFiles()
	{
		using TempDirectory directory = new(editorConfig: false);

		// Each batch prints the file it found and its own summary, and exits with the change code.
		// A forward slash separates on both systems, where Linux reads a backslash as part of a name.
		_ = directory.Write(
			"One.cs",
			"System.Console.WriteLine(\"./One.props: error: Was not formatted.\");\nSystem.Console.WriteLine(\"Checked 1 files in 1ms.\");\nreturn 1;\n"
		);

		_ = directory.Write(
			"Two.cs",
			"System.Console.WriteLine(\"./Two.props: error: Was not formatted.\");\nSystem.Console.WriteLine(\"Checked 2 files in 1ms.\");\nreturn 1;\n"
		);

		_ = directory.Write("One.props", "<Project />\n");
		_ = directory.Write("Two.props", "<Project />\n");

		FormatStep layout = new(
			Title: "Source layout",
			Kind: FormatStepKind.SourceLayout,

			Commands:
			[
				["run", "One.cs"],
				["run", "Two.cs"],
			],

			Watched: [],
			ChangeExitCodes: [1],
			WorkingDirectory: "."
		);

		using StringWriter output = new();
		using StringWriter error = new();

		// A project file is compared exactly, so both are drift.
		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [layout],
			check: true
		);

		Assert.AreSequenceEqual([layout], failed);
		Assert.Contains("    One.props", output.ToString());
		Assert.Contains("    Two.props", output.ToString());
		Assert.DoesNotContain("checked no file", output.ToString());
	}

	[TestMethod]
	public void AScopedSourceLayoutCheckOfFilesCSharpierIgnoresPassesAndAWholeOneDoesNot()
	{
		using TempDirectory directory = new(editorConfig: false);

		// CSharpier checks no file it ignores, and says so with a summary and the exit code 0.
		_ = directory.Write(
			"Check.cs",
			"System.Console.WriteLine(\"Checked 0 files in 1ms.\");\nreturn 0;\n"
		);

		FormatStep whole = new(
			Title: "Source layout",
			Kind: FormatStepKind.SourceLayout,

			Commands:
			[
				["run", "Check.cs"],
			],

			Watched: [],
			ChangeExitCodes: [1],
			WorkingDirectory: "."
		);

		FormatStep scoped = whole with { Scope = ["Ignored.cs"] };

		using StringWriter output = new();
		using StringWriter error = new();

		Assert.IsEmpty(Run(root: directory.Root, output, error, steps: [scoped], check: true));

		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [whole],
			check: true
		);

		Assert.AreSequenceEqual([whole], failed);
		Assert.Contains("CSharpier checked no file (exit code 0).", output.ToString());
	}

	[TestMethod]
	public void ASourceLayoutCheckFormatsEverySourceThroughOneServer()
	{
		using TempDirectory directory = new(editorConfig: false);

		// The server joins each pair of line breaks, so Blank.cs differs from its layout in blank lines alone.
		_ = directory.Write("Blank.cs", "class A\n{\n\n\tint X;\n}\n");
		_ = directory.Write("Wrong.cs", "class B { wrong }\n");
		_ = directory.Write("Other.props", "<Project />\n");
		_ = directory.Write("Server.cs", FakeCSharpierServer.Program);

		FormatStep layout = BuildSourceLayoutStep(
			directory,
			["Blank.cs", "Wrong.cs", "Other.props"]
		);

		using StringWriter output = new();
		using StringWriter error = new();

		ImmutableArray<FormatStep> failed = Run(
			root: directory.Root,
			output,
			error,
			steps: [layout],
			check: true
		);

		Assert.AreSequenceEqual([layout], failed);
		Assert.Contains("    Wrong.cs", output.ToString());
		Assert.Contains("    Other.props", output.ToString());
		Assert.DoesNotContain("Blank.cs", output.ToString());

		// The server starts once, whatever the number of sources.
		Assert.AreEqual("started\n", directory.Read("started.txt").Replace("\r\n", "\n"));
	}

	[TestMethod]
	public void ASourceLayoutCheckThatNeedsNoSourceStartsNoServer()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("Other.props", "<Project />\n");
		_ = directory.Write("Server.cs", FakeCSharpierServer.Program);

		FormatStep layout = BuildSourceLayoutStep(directory, ["Other.props"]);

		using StringWriter output = new();
		using StringWriter error = new();

		Assert.AreSequenceEqual(
			[layout],
			Run(root: directory.Root, output, error, steps: [layout], check: true)
		);

		Assert.IsFalse(File.Exists(Path.Combine(directory.Root, "started.txt")));
	}

	[TestMethod]
	public void ASourceTheServerCannotFormatIsARunFailureThatSaysWhy()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("Broken.cs", "class BROKEN {\n");
		_ = directory.Write("Server.cs", FakeCSharpierServer.Program);

		FormatStep layout = BuildSourceLayoutStep(directory, ["Broken.cs"]);

		using StringWriter output = new();
		using StringWriter error = new();

		FormatRunException exception = Assert.ThrowsExactly<FormatRunException>(() =>
			_ = Run(root: directory.Root, output, error, steps: [layout], check: true)
		);

		Assert.Contains("CSharpier could not format", exception.Message);
		Assert.Contains("Broken.cs", exception.Message);
		Assert.EndsWith("(Failed): Syntax error.", exception.Message);
	}

	[TestMethod]
	public void AServerThatNeverAnswersIsARunFailureThatSaysSoAndNotACancellation()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("Wrong.cs", "class B { wrong }\n");
		_ = directory.Write("Server.cs", FakeCSharpierServer.StallingProgram);

		FormatStep layout = BuildSourceLayoutStep(directory, ["Wrong.cs"]) with
		{
			ServerTimeout = TimeSpan.FromSeconds(1),
		};

		using StringWriter output = new();
		using StringWriter error = new();

		FormatRunException exception = Assert.ThrowsExactly<FormatRunException>(() =>
			_ = Run(root: directory.Root, output, error, steps: [layout], check: true)
		);

		Assert.Contains("did not answer", exception.Message);
		Assert.Contains("Wrong.cs", exception.Message);
		Assert.Contains("within 1 second", exception.Message);
	}

	[TestMethod]
	public void AServerThatExitsBeforeItStartsIsARunFailureThatSaysSo()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("Wrong.cs", "class B { wrong }\n");

		_ = directory.Write(
			"Server.cs",
			"System.Console.WriteLine(\"No such tool.\");\nreturn 3;\n"
		);

		FormatStep layout = BuildSourceLayoutStep(directory, ["Wrong.cs"]);

		using StringWriter output = new();
		using StringWriter error = new();

		FormatRunException exception = Assert.ThrowsExactly<FormatRunException>(() =>
			_ = Run(root: directory.Root, output, error, steps: [layout], check: true)
		);

		Assert.StartsWith(
			"The CSharpier server exited with code 3 before it started.",
			exception.Message
		);

		Assert.Contains("No such tool.", exception.Message);
	}

	private static ImmutableArray<FormatStep> Run(
		string root,
		StringWriter output,
		StringWriter error,
		ImmutableArray<FormatStep> steps,
		bool check
	)
	{
		FormatRunner runner = new(root, output, error, cancellationToken: CancellationToken.None);
		return runner.Run(steps, check);
	}

	/// <summary>A source layout check of the files, served by <c>Server.cs</c>.</summary>
	private static FormatStep BuildSourceLayoutStep(
		TempDirectory directory,
		ImmutableArray<string> unformatted
	)
	{
		string lines = string.Concat(
			unformatted.Select(static path =>
				$"System.Console.WriteLine(@\".{Path.DirectorySeparatorChar}{path}: error: Was not formatted.\");\n"
			)
		);

		_ = directory.Write(
			"Check.cs",
			lines + "System.Console.WriteLine(\"Checked 3 files in 1ms.\");\nreturn 1;\n"
		);

		return new FormatStep(
			Title: "Source layout",
			Kind: FormatStepKind.SourceLayout,

			Commands:
			[
				["run", "Check.cs"],
			],

			Watched: [],
			ChangeExitCodes: [1],
			WorkingDirectory: "."
		)
		{
			Server = ["run", "Server.cs"],
		};
	}

	private static FormatStep BuildStep(
		string title,
		FormatStepKind kind,
		ImmutableArray<string> command = default,
		ImmutableArray<string> watched = default
	)
	{
		return new FormatStep(
			Title: title,
			Kind: kind,
			Commands: command.IsDefaultOrEmpty ? [] : [command],
			Watched: watched.IsDefault ? [] : watched,
			ChangeExitCodes: [],
			WorkingDirectory: "."
		);
	}
}
