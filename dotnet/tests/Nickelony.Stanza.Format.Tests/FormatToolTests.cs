using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Cli;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed class FormatToolTests
{
	[TestMethod]
	public void DistinctCompiledFilesThatDifferOnlyInCaseStopAWindowsRunBeforeAnyStep()
	{
		if (!OperatingSystem.IsWindows())
			ExpectedSkip.Skip("Windows compares source paths without case.");

		using TempDirectory directory = new();
		_ = CaseSensitiveDirectory.Create(directory, "src");

		_ = directory.Write("App.slnx", """<Solution><Project Path="App.csproj" /></Solution>""");

		_ = directory.Write(
			"App.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
			  <PropertyGroup>
			    <TargetFrameworks>net8.0;netstandard2.0</TargetFrameworks>
			    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
			  </PropertyGroup>
			  <ItemGroup>
			    <Compile Include="src/a.cs" Condition="'$(TargetFramework)' == 'net8.0'" />
			    <Compile Include="src/A.cs" Condition="'$(TargetFramework)' == 'netstandard2.0'" />
			  </ItemGroup>
			</Project>
			"""
		);

		_ = directory.Write("src/a.cs", "class Lower{ }");
		_ = directory.Write("src/A.cs", "class Upper{ }");

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(directory.Root, "--all");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("src/a.cs", error);
		Assert.Contains("src/A.cs", error);
		Assert.Contains("differ only in case", error);
		Assert.IsEmpty(output);
		Assert.AreEqual("class Lower{ }", directory.Read("src/a.cs"));
		Assert.AreEqual("class Upper{ }", directory.Read("src/A.cs"));
	}

	[TestMethod]
	public void AMultiLineErrorIsWrittenAsOneErrorLine()
	{
		using TempDirectory directory = new();

		(int exitCode, _, string error) = Run(directory.Root, "missing\ndirectory");

		Assert.AreEqual(2, exitCode);
		Assert.AreEqual("error: 'missing directory' does not exist.", error.TrimEnd());
	}

	[TestMethod]
	public void AControlCharacterInAnErrorIsWrittenAsItsCode()
	{
		using TempDirectory directory = new();

		(int exitCode, _, string error) = Run(directory.Root, "missing" + (char)0x1B + "directory");

		Assert.AreEqual(2, exitCode);
		Assert.AreEqual(@"error: 'missing\x1Bdirectory' does not exist.", error.TrimEnd());
	}

	[TestMethod]
	public void ACommandThatFailsEndsTheCheckWithoutPointingAtAWriteRun()
	{
		using TempDirectory directory = new(editorConfig: false);

		// dotnet restore cannot restore a missing project, so it fails rather than finding a change.
		_ = directory.Write(
			"App.slnx",
			"""<Solution><Project Path="Missing/Missing.csproj" /></Solution>"""
		);

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(directory.Root, "--check", "--layout", "none");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("error: Restore could not run", error);
		Assert.DoesNotContain("--all", error);
	}

	[TestMethod]
	public void ACheckThatFindsADiagnosticSaysToFixByHandWhatAWriteRunLeaves()
	{
		using TempDirectory directory = new();

		// CA1041 has no fix, so a write run leaves it and the next check fails on it again.
		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		_ = directory.Write(
			"A/Old.cs",

			"""
			namespace A;

			public static class Old
			{
				[System.Obsolete]
				public static int Value() => 1;
			}
			"""
		);

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(1, exitCode, error);

		Assert.Contains(
			"Run stanza-format --all --layout none App.slnx, then fix by hand each diagnostic it leaves",
			error
		);
	}

	[TestMethod]
	public void AFailedGitCheckNamesItsOwnFixRatherThanARunThatCannotMakeIt()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".gitattributes", "*.txt text eol=lf\n");
		_ = directory.Write("notes.txt", "notes\n");

		TestGit.Init(directory.Root);
		TestGit.Run(directory.Root, "add", ".");

		// A merge marker on a CRLF line under an LF pin fails both git checks and no other step.
		_ = directory.Write("notes.txt", "<<<<<<< ours\r\n");

		(int exitCode, _, string error) = Run(directory.Root, "--check", "--layout", "none");

		Assert.AreEqual(1, exitCode, error);

		Assert.Contains(
			"These steps would change a file or hold one to fix by hand:\n  - Line endings\n  - Merge markers\n",
			error
		);

		Assert.Contains("Convert each file under Line endings", error);
		Assert.Contains("Resolve the conflict in each file under Merge markers.", error);
		Assert.DoesNotContain("--all", error);
	}

	[TestMethod]
	public void AResetWithACheckIsAUsageErrorThatSaysHowToEnforceTheReset()
	{
		using TempDirectory directory = new(editorConfig: false);

		(int exitCode, string output, string error) = Run(directory.Root, "--reset", "--check");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("error: --reset cannot be combined with --check", error);
		Assert.Contains("'stanza-format --reset --all', then 'git diff --exit-code'", error);
		Assert.Contains("Run 'stanza-format --help' for the usage.", error);
		Assert.AreEqual(string.Empty, output);
	}

	[TestMethod]
	public void AManifestThatPinsAnOldCSharpierRefusesTheCSharpierLayout()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		_ = directory.Write(
			".config/dotnet-tools.json",

			"""
			{
			  "version": 1,
			  "tools": { "csharpier": { "version": "0.30.6", "commands": ["csharpier"] } }
			}
			"""
		);

		TestGit.Init(directory.Root);

		string[][] refused =
		[
			["--check"],
			["--layout", "csharpier"],
		];

		foreach (string[] args in refused)
		{
			(int exitCode, _, string error) = Run(directory.Root, args);

			Assert.AreEqual(2, exitCode, error);
			Assert.Contains("pins CSharpier 0.30.6", error);
			Assert.Contains("--layout whitespace", error);
		}

		(int whitespaceCode, _, string whitespaceError) = Run(
			directory.Root,
			"--check",
			"--layout",
			"whitespace"
		);

		Assert.AreEqual(0, whitespaceCode, whitespaceError);
	}

	[TestMethod]
	public void TheCSharpierLayoutWithoutCSharpierInTheManifestIsARunFailureNotAUsageError()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(directory.Root, "--check", "--layout", "csharpier");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("needs CSharpier in the tool manifest", error);
		Assert.DoesNotContain("--help", error);
	}

	[TestMethod]
	public void ARunOutsideAnyRepositoryIsRefusedWithGitsOwnMessage()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		(int exitCode, _, string error) = Run(directory.Root);

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("is not in a git repository: fatal:", error);
	}

	[TestMethod]
	public void ASolutionBelowTheRootReadsTheManifestNearestIt()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("sub/App.slnx", "<Solution />\n");

		_ = directory.Write(
			"sub/.config/dotnet-tools.json",

			"""
			{
			  "version": 1,
			  "isRoot": true,
			  "tools": { "csharpier": { "version": "0.30.6", "commands": ["csharpier"] } }
			}
			"""
		);

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(directory.Root, "--check", "sub/App.slnx");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("pins CSharpier 0.30.6", error);
	}

	[TestMethod]
	public void AManifestThatIsNotJsonIsReportedWithTheFileItIsIn()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", "{ \"tools\": ");

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(directory.Root, "--check");

		Assert.AreEqual(2, exitCode, error);
		Assert.StartsWith("error: the tool manifest '", error);
		Assert.Contains("dotnet-tools.json' is not valid JSON", error);
		Assert.DoesNotContain("JsonException", error);
	}

	[TestMethod]
	public void ADefaultRunNamesTheChangedSourcesItLeavesOutInsteadOfCountingZero()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("src/App.slnx", "<Solution />\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("Loose/L.cs", "class L;\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--layout",
			"none",
			"src"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.Contains("==> Format 0 changed file(s) of src/App.slnx, laid out by none", output);

		Assert.Contains(
			"Skipped 1 changed source(s) outside the solution's directory that no project compiles: Loose/L.cs.",
			output
		);

		Assert.Contains("No changed source, project or markup file to format.", output);
	}

	[TestMethod]
	public void ADefaultRunCountsAChangedSourceOutsideTheSolutionsDirectoryThatAProjectCompiles()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			"src/App.slnx",
			"""<Solution><Project Path="A/A.csproj" /></Solution>"""
		);

		_ = directory.Write("Loose/L.cs", "class L;\n");

		_ = directory.Write(
			"src/A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<TargetFramework>net8.0</TargetFramework>
					<EnableDefaultCompileItems>false</EnableDefaultCompileItems>
				</PropertyGroup>
				<ItemGroup>
					<Compile Include="../../Loose/L.cs" />
				</ItemGroup>
			</Project>
			"""
		);

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("Loose/L.cs", "class  L;\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--layout",
			"none",
			"src"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.Contains("==> Format 1 changed file(s) of src/App.slnx, laid out by none", output);
		Assert.DoesNotContain("Skipped", output);
	}

	[TestMethod]
	public void AWriteRunFixesTheFilesAndAFollowingCheckPasses()
	{
		using TempDirectory directory = new(editorConfig: false);

		// The IDE style rule that asks for a file-scoped namespace has a fix, which the style step writes.
		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		_ = directory.Write("A/C.cs", "namespace A\n{\n\tpublic static class C\n\t{\n\t}\n}\n");

		TestGit.Init(directory.Root);

		(int writeCode, string output, string writeError) = Run(directory.Root, "--layout", "none");

		Assert.AreEqual(0, writeCode, writeError);
		Assert.StartsWith("namespace A;", directory.Read("A/C.cs"));
		Assert.Contains("Pass 1 changed a file, so the step runs again.", output);
		Assert.Contains("Formatting finished. Review the changes and commit them.", output);

		(int checkCode, string checkOutput, string checkError) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, checkCode, checkError);
		Assert.Contains("The working tree is formatted.", checkOutput);
	}

	[TestMethod]
	public void AWholeRunAndItsCheckPassOnANamespaceThatDiffersFromItsProjectsDirectory()
	{
		using TempDirectory directory = new();

		// The fix of IDE0130 moves the file to the directory its namespace names,
		// which dotnet format cannot apply.
		_ = directory.Write(
			"App.slnx",
			"""<Solution><Project Path="App/App.csproj" /></Solution>"""
		);

		_ = directory.Write(
			"App/App.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		const string source = "namespace A;\n\npublic static class C\n{\n}\n";
		_ = directory.Write("App/C.cs", source);

		TestGit.Init(directory.Root);

		(int writeCode, string output, string writeError) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, writeCode, writeError);
		Assert.Contains("Formatting finished.", output);
		Assert.AreEqual(source, directory.Read("App/C.cs"));

		(int checkCode, _, string checkError) = Run(directory.Root, "--check", "--layout", "none");

		Assert.AreEqual(0, checkCode, checkError);
	}

	[TestMethod]
	public void AWriteRunThatDoesNotSettleSaysSoAndFailsAsTheNextCheckWould()
	{
		using TempDirectory directory = new(editorConfig: false);

		// IDE2001 moves an empty loop body below its header, and CSharpier joins it back.
		_ = directory.Write(
			".editorconfig",

			"root = true\n\n[*.cs]\n"
				+ "csharp_style_allow_embedded_statements_on_same_line_experimental = false:warning\n"
		);

		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		_ = directory.Write(
			"A/C.cs",

			"namespace A;\n\npublic static class C\n{\n\tpublic static void M()\n\t{\n"
				+ "\t\tfor (int i = 0; i < 1; i++) { }\n\t}\n}\n"
		);

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(directory.Root, "--all");

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("for (int i = 0; i < 1; i++) { }", directory.Read("A/C.cs"));
		Assert.DoesNotContain("Formatting finished.", output);

		// dotnet format writes the diagnostic to the error stream above the closing lines.
		Assert.Contains("IDE2001", error);

		Assert.Contains(
			"\nerror: the run did not settle, as a check of the files it formatted still finds work in these steps:\n"
				+ "  - IDE style rules\n"
				+ "Fix by hand each diagnostic the check printed, or set its severity below info;",

			error
		);
	}

	[TestMethod]
	public void AWholeRunAndItsCheckLeaveAProjectReferencedFromOutsideTheRepositoryAlone()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string library = "namespace Lib\n{\n\tpublic static class L\n\t{\n\t}\n}\n";

		// The style fix that asks for a file-scoped namespace would change a source of either repository.
		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write(
			"other/Lib/Lib.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		_ = directory.Write("other/Lib/L.cs", library);

		_ = directory.Write(
			"repo/App.slnx",
			"""<Solution><Project Path="A/A.csproj" /></Solution>"""
		);

		_ = directory.Write(
			"repo/A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
				<ItemGroup><ProjectReference Include="../../other/Lib/Lib.csproj" /></ItemGroup>
			</Project>
			"""
		);

		_ = directory.Write(
			"repo/A/C.cs",
			"namespace A\n{\n\tpublic static class C\n\t{\n\t}\n}\n"
		);

		string repository = Path.Combine(directory.Root, "repo");
		TestGit.Init(repository);

		(int checkCode, _, string checkError) = Run(repository, "--check", "--layout", "none");

		// dotnet format writes each diagnostic to the error stream.
		Assert.AreEqual(1, checkCode, checkError);
		Assert.Contains(Path.Combine("repo", "A", "C.cs"), checkError);
		Assert.DoesNotContain(Path.Combine("other", "Lib", "L.cs"), checkError);

		(int writeCode, _, string writeError) = Run(repository, "--all", "--layout", "none");

		Assert.AreEqual(0, writeCode, writeError);
		Assert.StartsWith("namespace A;", directory.Read("repo/A/C.cs"));
		Assert.AreEqual(library, directory.Read("other/Lib/L.cs"));
	}

	[TestMethod]
	public void ARunFromAnotherDirectoryOnASolutionInASubdirectoryStaysInsideTheRepository()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string library = "namespace Lib\n{\n\tpublic static class L\n\t{\n\t}\n}\n";

		// The style fix that asks for a file-scoped namespace would change a source of either repository.
		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write(
			"other/Lib/Lib.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		_ = directory.Write("other/Lib/L.cs", library);

		_ = directory.Write(
			"repo/build/App.slnx",
			"""<Solution><Project Path="../src/App/App.csproj" /></Solution>"""
		);

		_ = directory.Write(
			"repo/src/App/App.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
				<ItemGroup><ProjectReference Include="../../../other/Lib/Lib.csproj" /></ItemGroup>
			</Project>
			"""
		);

		// The namespace is the project's name, as a namespace that differs from it stops dotnet format.
		_ = directory.Write(
			"repo/src/App/C.cs",
			"namespace App\n{\n\tpublic static class C\n\t{\n\t}\n}\n"
		);

		_ = directory.Write("elsewhere/notes.txt", "A directory that is not the repository.\n");

		string repository = Path.Combine(directory.Root, "repo");
		string elsewhere = Path.Combine(directory.Root, "elsewhere");
		string solution = Path.Combine(repository, "build", "App.slnx");

		TestGit.Init(repository);

		(int checkCode, _, string checkError) = Run(
			elsewhere,
			"--check",
			"--layout",
			"none",
			solution
		);

		// dotnet format writes each diagnostic to the error stream.
		Assert.AreEqual(1, checkCode, checkError);
		Assert.Contains(Path.Combine(paths: ["repo", "src", "App", "C.cs"]), checkError);
		Assert.DoesNotContain(Path.Combine("other", "Lib", "L.cs"), checkError);

		(int writeCode, _, string writeError) = Run(
			elsewhere,
			"--all",
			"--layout",
			"none",
			solution
		);

		Assert.AreEqual(0, writeCode, writeError);
		Assert.StartsWith("namespace App;", directory.Read("repo/src/App/C.cs"));
		Assert.AreEqual(library, directory.Read("other/Lib/L.cs"));

		Assert.AreEqual(
			"A directory that is not the repository.\n",
			directory.Read("elsewhere/notes.txt")
		);
	}

	[TestMethod]
	public void SinceAndAllTogetherAreAUsageError()
	{
		using TempDirectory directory = new(editorConfig: false);

		(int exitCode, _, string error) = Run(directory.Root, "--since", "main", "--all");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("error: --since scopes a run to the changed files", error);
		Assert.Contains("Run 'stanza-format --help' for the usage.", error);
	}

	[TestMethod]
	public void ARunSinceARefOutsideAnyRepositoryIsRefusedWithGitsOwnMessage()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		(int exitCode, _, string error) = Run(directory.Root, "--check", "--since", "main");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("is not in a git repository: fatal:", error);
	}

	[TestMethod]
	public void ARunSinceARefThatNamesNoCommitIsRefusedBeforeAnyStepRuns()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--since",
			"origin/main",
			"--layout",
			"none"
		);

		Assert.AreEqual(2, exitCode, error);
		Assert.StartsWith("error: 'origin/main' names no commit in this repository.", error);
		Assert.DoesNotContain("==>", output);
	}

	[TestMethod]
	public void AWriteRunSinceARefFormatsTheFilesCommittedAfterItAndLeavesTheOthers()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, exitCode, error);

		Assert.Contains(
			"==> Format 2 file(s) changed since HEAD~1 of App.slnx, laid out by none",
			output
		);

		Assert.StartsWith("namespace A;", directory.Read("A/New file.cs"));
		Assert.StartsWith("namespace A;", directory.Read("A/Renamed café.cs"));
		Assert.StartsWith("namespace A\n", directory.Read("A/Old.cs"));
	}

	[TestMethod]
	public void ACheckSinceARefReadsOnlyTheFilesChangedAfterItAndNamesTheRunThatFixesThem()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(1, exitCode, error);

		Assert.Contains(
			"==> Check 2 file(s) changed since HEAD~1 of App.slnx, laid out by none",
			output
		);

		Assert.Contains("New file.cs", output);
		Assert.DoesNotContain("Old.cs", output);

		Assert.Contains(
			"Run stanza-format --since HEAD~1 --layout none, then fix by hand each diagnostic it leaves",
			error
		);

		(int writeCode, _, string writeError) = Run(
			directory.Root,
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, writeCode, writeError);

		(int againCode, string againOutput, string againError) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, againCode, againError);
		Assert.Contains("The working tree is formatted.", againOutput);

		// The old file is still unformatted, which a whole check finds.
		(int wholeCode, _, _) = Run(directory.Root, "--check", "--layout", "none");

		Assert.AreEqual(1, wholeCode);
	}

	[TestMethod]
	public void ACheckSinceARefWithNothingChangedFormatsNothingAndPasses()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.Contains("No changed source, project or markup file to format.", output);
	}

	[TestMethod]
	public void ACheckSinceARefReadsTheMergeMarkersOfTheChangedFilesOnly()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("old.txt", "<<<<<<< ours\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("new.txt", "<<<<<<< theirs\n");
		TestGit.CommitAll(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("    new.txt", output);
		Assert.DoesNotContain("old.txt", output);
	}

	[TestMethod]
	public void ACheckSinceARefLaysOutOnlyTheChangedFilesWhateverTheirNames()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("my solution/App.slnx", "<Solution />\n");
		_ = directory.Write("my solution/.config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("my solution/Old.cs", "class  Old{}\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("my solution/@New café.cs", "class  New{}\n");
		TestGit.CommitAll(directory.Root);

		(int checkCode, string checkOutput, string checkError) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD~1",
			"my solution"
		);

		Assert.AreEqual(1, checkCode, checkError);
		Assert.Contains("    my solution/@New café.cs", checkOutput);
		Assert.DoesNotContain("Old.cs", checkOutput);
		Assert.Contains("Run stanza-format --since HEAD~1 \"my solution\"", checkError);

		(int writeCode, _, string writeError) = Run(
			directory.Root,
			"--since",
			"HEAD~1",
			"my solution"
		);

		Assert.AreEqual(0, writeCode, writeError);
		Assert.AreEqual("class New { }", directory.Read("my solution/@New café.cs").Trim());
		Assert.AreEqual("class  Old{}", directory.Read("my solution/Old.cs").Trim());

		(int againCode, _, string againError) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD~1",
			"my solution"
		);

		Assert.AreEqual(0, againCode, againError);

		(int wholeCode, _, _) = Run(directory.Root, "--check", "my solution");

		Assert.AreEqual(1, wholeCode);
	}

	[TestMethod]
	public void ACheckSinceARefNamesAnUntrackedFileWithTheWrongLineEnding()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".gitattributes", "*.txt text eol=lf\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("new.txt", "notes\r\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--since",
			"HEAD",
			"--layout",
			"none"
		);

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("new.txt", output);
	}

	[TestMethod]
	public void AWholeCheckNamesAnUntrackedFileWithTheWrongLineEnding()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".gitattributes", "*.txt text eol=lf\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("new.txt", "notes\r\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none"
		);

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("new.txt", output);
	}

	[TestMethod]
	public void ASinceRunIsNotStoppedByAMergeMarkerInAFileItLeavesAlone()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory, markerFile: "elsewhere.txt");

		(int exitCode, _, string error) = Run(
			directory.Root,
			"--since",
			"HEAD~1",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, exitCode, error);
	}

	[TestMethod]
	public void ADefaultRunIsNotStoppedByAMergeMarkerInAFileItLeavesAlone()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory, markerFile: "elsewhere.txt");

		_ = directory.Write("A/New file.cs", directory.Read("A/New file.cs") + "// edited\n");

		(int exitCode, _, string error) = Run(directory.Root, "--layout", "none");

		Assert.AreEqual(0, exitCode, error);
	}

	[TestMethod]
	public void AWholeRunStopsOnAMergeMarkerAnywhereInTheRepository()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteSinceFixture(directory, markerFile: "elsewhere.txt");

		(int exitCode, string output, _) = Run(directory.Root, "--all", "--layout", "none");

		Assert.AreEqual(2, exitCode);
		Assert.Contains("    elsewhere.txt", output);
	}

	private static void WriteSinceFixture(TempDirectory directory, string? markerFile = null)
	{
		if (markerFile is not null)
			_ = directory.Write(markerFile, "<<<<<<< ours\n");

		// The IDE style rule that asks for a file-scoped namespace has a fix, so a file in the old style needs one.
		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		const string oldStyle = "namespace A\n{\n\tpublic static class C\n\t{\n\t}\n}\n";

		_ = directory.Write("A/Old.cs", oldStyle);
		_ = directory.Write("A/Born café.cs", oldStyle.Replace("class C", "class B"));

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		TestGit.Run(directory.Root, "mv", "A/Born café.cs", "A/Renamed café.cs");
		_ = directory.Write("A/New file.cs", oldStyle.Replace("class C", "class N"));

		TestGit.CommitAll(directory.Root);
	}

	[TestMethod]
	public void AMergeMarkerFailsAWriteRunWithTheFixOfTheMarkerStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("conflict.txt", "<<<<<<< ours\n");

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none"
		);

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("    conflict.txt", output);
		Assert.DoesNotContain("Formatting finished", output);

		Assert.AreEqual(
			"error: a step found a file to fix by hand:\n"
				+ "  - Merge markers\n"
				+ "Resolve the conflict in each file under Merge markers.\n",

			error
		);
	}

	[TestMethod]
	public void AMergeMarkerInAChangedFileNoStepFormatsFailsADefaultRun()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("notes.txt", "notes\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("notes.txt", "<<<<<<< ours\n");

		(int exitCode, string output, string error) = Run(directory.Root, "--layout", "none");

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("    notes.txt", output);
	}

	[TestMethod]
	public void AMergeMarkerStopsAWriteRunBeforeCSharpierFailsOnIt()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());

		_ = directory.Write(
			"Marked.cs",
			"<<<<<<< ours\nclass A { }\n=======\nclass B { }\n>>>>>>> theirs\n"
		);

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(directory.Root);

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("    Marked.cs", output);
		Assert.DoesNotContain("==> CSharpier", output);

		Assert.AreEqual(
			"error: a step found a file to fix by hand:\n"
				+ "  - Merge markers\n"
				+ "Resolve the conflict in each file under Merge markers.\n",

			error
		);
	}

	[TestMethod]
	public void AFileCSharpierCannotParseEndsTheCheckAsAFailureAndNotAsAChange()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("Bad.cs", "class  { \n");

		TestGit.Init(directory.Root);

		(int exitCode, _, string error) = Run(directory.Root, "--check");

		Assert.AreEqual(2, exitCode, error);

		Assert.StartsWith(
			"error: Source layout (CSharpier, blank lines aside) could not run, as CSharpier reported:",
			error
		);

		Assert.Contains("Bad.cs", error);
	}

	[TestMethod]
	public void ASolutionBelowTheRootRunsItsToolsFromItsDirectoryAndFormatsAFileNamedWithAnAtSign()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("sub/App.slnx", "<Solution />\n");
		_ = directory.Write("sub/.config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("sub/@r.cs", "class  R{}\n");
		_ = directory.Write("sub/A.cs", "class  A{}\n");

		TestGit.Init(directory.Root);

		(int checkCode, string checkOutput, string checkError) = Run(
			directory.Root,
			"--check",
			"sub"
		);

		Assert.AreEqual(1, checkCode, checkError);
		Assert.Contains("    sub/@r.cs", checkOutput);

		(int writeCode, _, string writeError) = Run(directory.Root, "sub");

		Assert.AreEqual(0, writeCode, writeError);
		Assert.AreEqual("class R { }", directory.Read("sub/@r.cs").Trim());
		Assert.AreEqual("class A { }", directory.Read("sub/A.cs").Trim());

		(int againCode, _, string againError) = Run(directory.Root, "--check", "sub");

		Assert.AreEqual(0, againCode, againError);
	}

	[TestMethod]
	public async Task ASourceLayoutCheckTalksToItsServerWithoutTheSystemProxy()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("A.cs", "class  A{}\n");

		TestGit.Init(directory.Root);

		// The check runs in a child, as a proxy variable of this process would reach every parallel test.
		// Nothing listens on the discard port, so a request that goes through the proxy fails.
		ProcessStartInfo start = new(DotnetHost.Executable)
		{
			WorkingDirectory = directory.Root,
			RedirectStandardError = true,
			RedirectStandardOutput = true,
			UseShellExecute = false,
		};

		foreach (
			string argument in (string[])
				[
					Path.Combine(AppContext.BaseDirectory, "Nickelony.Stanza.Format.dll"),
					"--check",
					"--layout",
					"csharpier",
				]
		)
		{
			start.ArgumentList.Add(argument);
		}

		foreach (string name in (string[])["HTTP_PROXY", "http_proxy", "ALL_PROXY", "all_proxy"])
			start.Environment[name] = "http://127.0.0.1:9";

		start.Environment["NO_PROXY"] = string.Empty;
		start.Environment["no_proxy"] = string.Empty;

		RunResult result = await ChildProcess.RunAsync(
			start,
			"stanza-format --check behind a proxy"
		);

		Assert.AreEqual(1, result.ExitCode, result.Error);
		Assert.Contains("    A.cs", result.Output);
	}

	[TestMethod]
	public void AnAllRunWithIncludesFormatsTheUnchangedFilesTheyNameFromTheWorkingDirectory()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteIncludeFixture(directory, "A/One.cs", "A/Sub/Two.cs", "A/-Three.cs", "A/Left.cs");

		(int exitCode, string output, string error) = Run(
			Path.Combine(directory.Root, "A"),
			"--all",
			"--layout",
			"none",
			"--include",
			"One.cs",
			"--include",
			"Sub",
			"--include=-Three.cs",
			".."
		);

		Assert.AreEqual(0, exitCode, error);

		Assert.Contains(
			"==> Format 3 file(s) under --include of App.slnx, laid out by none",
			output
		);

		Assert.Contains("Formatting finished.", output);

		Assert.StartsWith("namespace A;", directory.Read("A/One.cs"));
		Assert.StartsWith("namespace A;", directory.Read("A/Sub/Two.cs"));
		Assert.StartsWith("namespace A;", directory.Read("A/-Three.cs"));
		Assert.StartsWith("namespace A\n", directory.Read("A/Left.cs"));
		Assert.DoesNotContain("Left.cs", output);
	}

	[TestMethod]
	public void ADefaultRunWithAnIncludedDirectoryLeavesAChangedFileOutsideItAndSettlesOnItsOwnFiles()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteIncludeFixture(directory);

		_ = directory.Write("A/In/X.cs", BuildOldStyleSource("X"));
		_ = directory.Write("A/Out/Y.cs", BuildOldStyleSource("Y"));

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--layout",
			"none",
			"--include",
			"A/In"
		);

		// A settle check of every changed file would fail on Y.cs, which no pass formatted.
		Assert.AreEqual(0, exitCode, error);
		Assert.Contains("==> Format 1 changed file(s) under --include of App.slnx", output);
		Assert.Contains("Formatting finished.", output);
		Assert.StartsWith("namespace A;", directory.Read("A/In/X.cs"));
		Assert.StartsWith("namespace A\n", directory.Read("A/Out/Y.cs"));
		Assert.DoesNotContain("Y.cs", output);
	}

	[TestMethod]
	public void ACheckWithAnIncludeReadsItsFilesAloneAndNamesTheRunThatFixesThem()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteIncludeFixture(directory, "A/One.cs", "A/Left.cs");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"A/One.cs"
		);

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("==> Check 1 file(s) under --include of App.slnx", output);
		Assert.DoesNotContain("Left.cs", output + error);

		Assert.Contains(
			"Run stanza-format --all --include A/One.cs --layout none, then fix by hand each diagnostic it leaves",
			error
		);

		(int writeCode, _, string writeError) = Run(
			directory.Root,
			"--all",
			"--include",
			"A/One.cs",
			"--layout",
			"none"
		);

		Assert.AreEqual(0, writeCode, writeError);

		(int againCode, string againOutput, string againError) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"A/One.cs"
		);

		Assert.AreEqual(0, againCode, againError);
		Assert.Contains("The working tree is formatted.", againOutput);

		(int wholeCode, _, _) = Run(directory.Root, "--check", "--layout", "none");

		Assert.AreEqual(1, wholeCode);
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public void AScopedCheckKeepsTheSolutionsDiagnosticsForALinkedFile(bool twoProjects)
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			".editorconfig",
			"root = true\n[*.cs]\ndotnet_diagnostic.CA1822.severity = warning\n"
		);

		string second = twoProjects ? """<Project Path="B/B.csproj" />""" : string.Empty;

		_ = directory.Write(
			"src/App.slnx",
			$"""<Solution><Project Path="A/A.csproj" />{second}</Solution>"""
		);

		// The second project of one view reports what the first suppresses. A lone project needs SolutionDir to compile the file and report on it.
		string condition = twoProjects
			? string.Empty
			: "Condition=\"Exists('$(SolutionDir)App.slnx')\"";

		string suppression = twoProjects
			? "<NoWarn>CA1822</NoWarn>"
			: """<NoWarn Condition="!Exists('$(SolutionDir)App.slnx')">CA1822</NoWarn>""";

		foreach (string project in twoProjects ? (string[])["A", "B"] : ["A"])
		{
			_ = directory.Write(
				$"src/{project}/{project}.csproj",

				$"""
				<Project Sdk="Microsoft.NET.Sdk">
					<PropertyGroup>
						<TargetFramework>net8.0</TargetFramework>
						{(project == "A" ? suppression : string.Empty)}
					</PropertyGroup>
					<ItemGroup><Compile Include="../../Linked.cs" Link="Linked.cs" {condition} /></ItemGroup>
				</Project>
				"""
			);
		}

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write(
			"Linked.cs",
			"namespace Test;\npublic class Linked { public int Value() => 1; }\n"
		);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"src/App.slnx",
			"--layout",
			"none",
			"--check",
			"--since",
			"HEAD",
			"--include",
			"Linked.cs"
		);

		Assert.AreEqual(1, exitCode, output + error);
		Assert.Contains("CA1822", error);

		Assert.Contains(
			twoProjects
				? "dotnet format src/App.slnx analyzers"
				: "dotnet format src/A/A.csproj analyzers",

			output
		);
	}

	[TestMethod]
	public void AnIncludedSourceThatTwoViewsCompileGoesThroughEachOfThemAndNotTheSolution()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write(
			"App.slnx",
			"""<Solution><Project Path="A/A.csproj" /><Project Path="B/B.csproj" /></Solution>"""
		);

		// Each project defines a symbol of its own, so the source both link has two views.
		foreach (string project in (string[])["A", "B"])
		{
			_ = directory.Write(
				$"{project}/{project}.csproj",

				$"""
				<Project Sdk="Microsoft.NET.Sdk">
					<PropertyGroup>
						<TargetFramework>net8.0</TargetFramework>
						<DefineConstants>$(DefineConstants);WITH_{project}</DefineConstants>
					</PropertyGroup>
					<ItemGroup><Compile Include="../Shared/S.cs" Link="S.cs" /></ItemGroup>
				</Project>
				"""
			);
		}

		_ = directory.Write("Shared/S.cs", BuildOldStyleSource("S"));
		_ = directory.Write("A/Other.cs", BuildOldStyleSource("Other"));

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"--include",
			"Shared"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.StartsWith("namespace A;", directory.Read("Shared/S.cs"));
		Assert.StartsWith("namespace A\n", directory.Read("A/Other.cs"));
		Assert.Contains("dotnet format A/A.csproj style", output);
		Assert.Contains("dotnet format B/B.csproj style", output);
		Assert.DoesNotContain("dotnet format App.slnx", output);
		Assert.DoesNotContain("Other.cs", output);
	}

	[TestMethod]
	public void AnAllRunWithAnIncludedMarkupFileLaysOutThatFileAlone()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string unformatted = "<root><item   name=\"a\"/></root>\n";

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("docs/In.xml", unformatted);
		_ = directory.Write("docs/Out.xml", unformatted);

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--include",
			"docs/In.xml"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.AreNotEqual(unformatted, directory.Read("docs/In.xml"));
		Assert.AreEqual(unformatted, directory.Read("docs/Out.xml"));
		Assert.DoesNotContain("Out.xml", output);

		(int checkCode, _, string checkError) = Run(
			directory.Root,
			"--check",
			"--include",
			"docs/In.xml"
		);

		Assert.AreEqual(0, checkCode, checkError);
	}

	[TestMethod]
	public void AnIncludeScopesTheLineEndingsAndMergeMarkersOfACheckAndAWriteRun()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".gitattributes", "*.txt text eol=lf\n");
		_ = directory.Write("In/a.txt", "notes\n");
		_ = directory.Write("Out/b.txt", "notes\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("In/a.txt", "<<<<<<< ours\r\n");
		_ = directory.Write("Out/b.txt", "<<<<<<< ours\r\n");

		(int checkCode, string checkOutput, string checkError) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"In"
		);

		Assert.AreEqual(1, checkCode, checkError);

		Assert.Contains(
			"These steps would change a file or hold one to fix by hand:\n  - Line endings\n  - Merge markers\n",
			checkError
		);

		Assert.Contains("In/a.txt", checkOutput);
		Assert.DoesNotContain("Out/b.txt", checkOutput);

		(int writeCode, string writeOutput, _) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"--include",
			"In"
		);

		Assert.AreEqual(2, writeCode);
		Assert.Contains("    In/a.txt", writeOutput);
		Assert.DoesNotContain("Out/b.txt", writeOutput);

		(int cleanCode, string cleanOutput, string cleanError) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"--include",
			".gitattributes"
		);

		Assert.AreEqual(0, cleanCode, cleanError);

		Assert.Contains(
			"No source, project or markup file under --include to format.",
			cleanOutput
		);
	}

	[TestMethod]
	public void AnIncludedPathThatStartsWithADashIsReadAfterAnEqualsSignAndNeverAsAnOption()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("-notes.txt", "<<<<<<< ours\n");
		_ = directory.Write("other.txt", "<<<<<<< ours\n");

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include=-notes.txt"
		);

		Assert.AreEqual(1, exitCode, error);
		Assert.Contains("    -notes.txt", output);
		Assert.DoesNotContain("other.txt", output);

		(int usageCode, _, string usageError) = Run(directory.Root, "--include", "-notes.txt");

		Assert.AreEqual(2, usageCode);
		Assert.StartsWith("error: the --include option needs a value.", usageError);
	}

	[TestMethod]
	public void AnIncludeThatSelectsNoChangedFileFormatsNothingAndPasses()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("notes.txt", "notes\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("changed.txt", "<<<<<<< ours\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--layout",
			"none",
			"--include",
			"notes.txt"
		);

		Assert.AreEqual(0, exitCode, error);
		Assert.Contains("==> Format 0 changed file(s) under --include of App.slnx", output);
		Assert.Contains("No changed source, project or markup file to format.", output);
	}

	[TestMethod]
	public void AnIncludedPathThatDoesNotExistEndsTheRunBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);
		_ = directory.Write("App.slnx", "<Solution />\n");

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--include",
			"Missing.cs"
		);

		Assert.AreEqual(2, exitCode, error);
		Assert.AreEqual("error: the included path 'Missing.cs' does not exist.\n", error);
		Assert.DoesNotContain("==>", output);
	}

	[TestMethod]
	public void AnIncludedPathOutsideTheRepositoryEndsTheRunBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("repo/App.slnx", "<Solution />\n");
		_ = directory.Write("other/O.cs", "class O;\n");

		string repository = Path.Combine(directory.Root, "repo");
		TestGit.Init(repository);

		(int exitCode, string output, string error) = Run(
			repository,
			"--all",
			"--include",
			"../other"
		);

		Assert.AreEqual(2, exitCode, error);

		Assert.StartsWith(
			"error: the included path '../other' lies outside the git repository",
			error
		);

		Assert.DoesNotContain("==>", output);
	}

	[TestMethod]
	public void AnIncludedLinkedDirectoryOrAPathBelowItEndsTheRunBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write("real/a.txt", "<<<<<<< ours\n");

		if (
			!TempDirectory.TryCreateDirectoryLink(
				Path.Combine(directory.Root, "linked"),
				Path.Combine(directory.Root, "real")
			)
		)
		{
			Assert.Inconclusive(
				"This machine allows neither a symbolic link nor a junction for a directory."
			);
		}

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"linked"
		);

		Assert.AreEqual(2, exitCode, error);

		Assert.AreEqual(
			"error: the included path 'linked' is a link, which a run never follows. "
				+ "Name the directory it points to.\n",

			error
		);

		Assert.DoesNotContain("==>", output);

		(int belowCode, string belowOutput, string belowError) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"linked/a.txt"
		);

		Assert.AreEqual(2, belowCode, belowError);

		Assert.AreEqual(
			"error: the included path 'linked/a.txt' lies below the link 'linked', which a run never follows. "
				+ "Name the directory it points to.\n",

			belowError
		);

		Assert.DoesNotContain("==>", belowOutput);

		// The directory the link points to is read as any other.
		(int realCode, string realOutput, _) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"--include",
			"real"
		);

		Assert.AreEqual(1, realCode);
		Assert.Contains("    real/a.txt", realOutput);
	}

	[TestMethod]
	public void AnIncludedLinkedFileEndsTheRunBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		string target = directory.Write("real.txt", "notes\n");

		if (
			!TempDirectory.TryCreateLink(
				Path.Combine(directory.Root, "linked.txt"),
				target,
				directory: false
			)
		)
		{
			Assert.Inconclusive(
				"This machine does not allow a symbolic link to be created without elevation."
			);
		}

		TestGit.Init(directory.Root);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"--include",
			"linked.txt"
		);

		Assert.AreEqual(2, exitCode, error);

		Assert.AreEqual(
			"error: the included path 'linked.txt' is a link, which a run never follows. "
				+ "Name the file it points to.\n",

			error
		);

		Assert.DoesNotContain("==>", output);
	}

	[TestMethod]
	public void ARefusedExcludeStopsTheRunBeforeAnyWrite()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteIncludeFixture(directory, "A/One.cs");

		(int code, string output, string error) = Run(
			directory.Root,
			"--all",
			"--exclude",
			"*.xml",
			"--exclude",
			"A/[broken.cs"
		);

		Assert.AreEqual(2, code, error);
		Assert.Contains("the exclude pattern 'A/[broken.cs' is refused", error);
		Assert.DoesNotContain("==>", output);
		Assert.AreEqual(BuildOldStyleSource("One"), directory.Read("A/One.cs"));
	}

	[TestMethod]
	public void ACheckAndAResetKeepAnIgnoredCompiledSourceAndLeaveOutExcludedSources()
	{
		using TempDirectory directory = new(editorConfig: false);
		WriteIncludeFixture(directory, "A/Sub/Two.cs", "A/-Three.cs");

		_ = directory.Write(".gitignore", "Ignored.cs\nmarker.txt\n");
		_ = directory.Write("A/Ignored.cs", BuildOldStyleSource("Ignored"));
		_ = directory.Write("marker.txt", "<<<<<<< ours\n");

		string working = Path.Combine(directory.Root, "A");

		string[] arguments =
		[
			"--exclude",
			@".\sub\**",
			"--exclude=-*.cs",
			"--layout",
			"none",
			"..",
		];

		(int check, string output, string error) = Run(working, ["--check", .. arguments]);

		Assert.AreEqual(1, check, error);
		Assert.Contains("Ignored.cs", output + error);
		Assert.DoesNotContain("Two.cs", output + error);
		Assert.DoesNotContain("Three.cs", output + error);
		Assert.DoesNotContain("marker.txt", output + error);

		Assert.Contains(
			"""stanza-format --all --exclude ".\sub\**" --exclude="-*.cs" --layout none ..""",
			error
		);

		(int write, string report, string problems) = Run(
			working,
			["--all", "--reset", .. arguments]
		);

		Assert.AreEqual(0, write, problems);
		Assert.Contains("Reset blank lines", report);
		Assert.Contains("Formatting finished.", report);
		Assert.DoesNotContain("Two.cs", report + problems);
		Assert.DoesNotContain("Three.cs", report + problems);
		Assert.StartsWith("namespace A;", directory.Read("A/Ignored.cs"));
		Assert.AreEqual(BuildOldStyleSource("Two"), directory.Read("A/Sub/Two.cs"));
		Assert.AreEqual(BuildOldStyleSource("Three"), directory.Read("A/-Three.cs"));
	}

	[TestMethod]
	public void ExcludesNarrowTheChangedFilesAndTheIncludesEvenForTheGitChecks()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".gitattributes", "*.txt text eol=lf\n");
		_ = directory.Write("src/unchanged.txt", "<<<<<<< ours\n");
		_ = directory.Write("src/changed.txt", "clean\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("src/changed.txt", "<<<<<<< ours\r\n");
		_ = directory.Write("src/cache/deep/hidden.txt", "<<<<<<< ours\r\n");
		_ = directory.Write("elsewhere.txt", "<<<<<<< ours\r\n");

		string[] arguments =
		[
			"--include",
			"src",
			"--include",
			"src/changed.txt",
			"--exclude",
			"cache",
			"--layout",
			"none",
		];

		(int check, string output, string error) = Run(
			directory.Root,
			["--since", "HEAD", "--check", .. arguments]
		);

		Assert.AreEqual(1, check, error);
		Assert.Contains("    src/changed.txt", output);
		Assert.Contains("Line endings", error);
		Assert.Contains("Merge markers", error);
		Assert.DoesNotContain("unchanged.txt", output);
		Assert.DoesNotContain("hidden.txt", output);
		Assert.DoesNotContain("elsewhere.txt", output);

		(int write, string report, string problems) = Run(
			directory.Root,
			["--exclude", "**/ch[ae]nged.txt", .. arguments]
		);

		Assert.AreEqual(0, write, problems);
		Assert.Contains("No changed source", report);
		Assert.DoesNotContain("Merge markers", report);
	}

	[TestMethod]
	[DataRow("--all")]
	[DataRow("--check")]
	public void ExcludingEveryFileRunsNoStep(string mode)
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("marker.txt", "<<<<<<< ours\n");
		_ = directory.Write("data.xml", "<root><a/></root>");

		TestGit.Init(directory.Root);

		(int code, string output, string error) = Run(directory.Root, mode, "--exclude", "**");

		Assert.AreEqual(0, code, error);
		Assert.Contains("No source, project or markup file left", output);
		Assert.DoesNotContain("Local tools", output);
		Assert.DoesNotContain("Merge markers", output);
		Assert.AreEqual("<root><a/></root>", directory.Read("data.xml"));
	}

	[TestMethod]
	[DataRow("$Generated.xml")]
	[DataRow("`Generated.xml")]
	[DataRow("a\"b.xml")]
	[DataRow("a'b.xml")]
	[DataRow("%name%.xml")]
	public void ACheckNeverSuggestsACopyableCommandThatCouldExpandItsFilters(string value)
	{
		FormatOptions options = new(All: false, Check: true, Path: ".", Layout: null)
		{
			Excludes = [value],
		};

		Assert.AreEqual(
			"the same command with --all in place of --check",
			FormatTool.BuildWriteCommand(options)
		);

		Assert.AreEqual(
			"the same command without --check",
			FormatTool.BuildWriteCommand(options with { Since = "main" })
		);

		Assert.AreEqual(
			"the same command without --check",

			FormatTool.BuildWriteCommand(
				options with
				{
					All = true,
					Excludes = [],
					Includes = [value],
				}
			)
		);

		Assert.AreEqual(
			"the same command with --all in place of --check",
			FormatTool.BuildWriteCommand(options with { Excludes = [], Path = value })
		);
	}

	[TestMethod]
	public void AnExcludeRejectsASolutionThroughADirectoryLinkBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);
		const string source = "<root><A/><B/></root>";

		_ = directory.Write("app/App.slnx", "<Solution />\n");
		_ = directory.Write("app/.config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("app/skip.xml", source);
		_ = directory.Write("app/other.xml", source);

		TestGit.Init(directory.Root);

		string link = Path.Combine(directory.Root, "alias");

		if (!TempDirectory.TryCreateDirectoryLink(link, Path.Combine(directory.Root, "app")))
		{
			Assert.Inconclusive(
				"This machine allows neither a symbolic link nor a junction for a directory."
			);
		}

		try
		{
			foreach (
				(string pattern, string solution) in new[]
				{
					("app/skip.xml", "alias"),
					("app/**", "alias/App.slnx"),
				}
			)
			{
				(int exit, string output, string error) = Run(
					directory.Root,
					"--all",
					"--exclude",
					pattern,
					solution
				);

				Assert.AreEqual(2, exit, error);
				Assert.Contains("goes through the link 'alias'", error);
				Assert.DoesNotContain("==>", output);
				Assert.AreEqual(source, directory.Read("app/skip.xml"));
				Assert.AreEqual(source, directory.Read("app/other.xml"));
			}
		}
		finally
		{
			Directory.Delete(link);
		}
	}

	[TestMethod]
	public void AnExcludeProtectsFilesThatRestoreCreatesAfterTheScan()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("A/Keep.cs", "namespace A;\n\npublic class Keep { }\n");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
			  <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			  <Target Name="WriteFiles" BeforeTargets="_GenerateRestoreGraphProjectEntry">
			    <MakeDir Directories="nested" />
			    <WriteLinesToFile File="Generated.xml" Overwrite="true" Lines="&lt;root&gt;&lt;A/&gt;&lt;B/&gt;&lt;/root&gt;" />
			    <WriteLinesToFile File="nested/Generated.cs" Overwrite="true" Lines="public class Generated{}" />
			  </Target>
			</Project>
			"""
		);

		TestGit.Init(directory.Root);

		(int exit, string output, string error) = Run(
			directory.Root,
			"--all",
			"--exclude",
			"Generated.xml",
			"--exclude",
			"A/nested/**"
		);

		Assert.AreEqual(0, exit, error);
		Assert.Contains("==> CSharpier again", output);
		Assert.Contains("Formatting finished.", output);
		Assert.AreEqual("<root><A/><B/></root>", directory.Read("A/Generated.xml").Trim());
		Assert.AreEqual("public class Generated{}", directory.Read("A/nested/Generated.cs").Trim());
	}

	[TestMethod]
	public void AWholeRunAndItsCheckSkipLinkedSourcesAndLayoutFilesEvenWhereGitIgnoresThem()
	{
		using TempDirectory directory = new();
		using TempDirectory sibling = new();

		const string xml = "<root><A/><B/></root>";

		_ = directory.Write("App.slnx", """<Solution><Project Path="App.csproj" /></Solution>""");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());

		_ = directory.Write(
			".editorconfig",
			"root=true\n[*.cs]\ndotnet_diagnostic.CA1822.severity=warning\n"
		);

		_ = directory.Write(
			"App.csproj",
			"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>"""
		);

		_ = directory.Write(
			"Local.cs",
			"namespace App;\npublic class Local{public int Value=>1;}\n"
		);

		_ = directory.Write("Local.xml", xml);

		const string source = "namespace App.Shared;\npublic class Other{public int Value=>2;}\n";

		_ = sibling.Write("Other.cs", source);
		_ = sibling.Write("Other.xml", xml);

		TestGit.Init(directory.Root);
		_ = directory.Write(".git/info/exclude", "Shared/\n");

		string link = Path.Combine(directory.Root, "Shared");

		if (!TempDirectory.TryCreateDirectoryLink(link, sibling.Root))
		{
			Assert.Inconclusive(
				"This machine allows neither a symbolic link nor a junction for a directory."
			);
		}

		try
		{
			(int check, string details, string error) = Run(directory.Root, "--check");

			Assert.AreEqual(1, check, error);
			Assert.Contains("Local.cs", error);
			Assert.Contains("Local.xml", details);
			Assert.DoesNotContain("Other.cs", details + error);
			Assert.DoesNotContain("Other.xml", details + error);

			(int write, string report, string problems) = Run(directory.Root, "--all");

			Assert.AreEqual(0, write, report + problems);
			Assert.Contains("static int Value", directory.Read("Local.cs"));
			Assert.AreNotEqual(xml, directory.Read("Local.xml"));
			Assert.AreEqual(source, sibling.Read("Other.cs"));
			Assert.AreEqual(xml, sibling.Read("Other.xml"));
		}
		finally
		{
			Directory.Delete(link);
		}
	}

	[TestMethod]
	public void AWholeRunAndItsCheckSkipASymbolicFileLink()
	{
		using TempDirectory directory = new();
		using TempDirectory sibling = new();

		const string xml = "<root><A/><B/></root>";

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("Local.xml", xml);

		string target = sibling.Write("Other.xml", xml);
		TestGit.Init(directory.Root);

		if (
			!TempDirectory.TryCreateLink(
				Path.Combine(directory.Root, "Link.xml"),
				target,
				directory: false
			)
		)
		{
			Assert.Inconclusive(
				"This machine does not allow a symbolic link to be created without elevation."
			);
		}

		(int check, string details, string error) = Run(directory.Root, "--check");

		Assert.AreEqual(1, check, error);
		Assert.Contains("Local.xml", details);
		Assert.DoesNotContain("Link.xml", details + error);

		(int write, _, string problems) = Run(directory.Root, "--all");

		Assert.AreEqual(0, write, problems);
		Assert.AreNotEqual(xml, directory.Read("Local.xml"));
		Assert.AreEqual(xml, sibling.Read("Other.xml"));
	}

	[TestMethod]
	[DataRow("--exclude", "missing.xyz")]
	[DataRow("--include", ".")]
	public void AScopedRunKeepsCSharpierOverridesAndLeavesUnsupportedFilesAlone(
		string filter,
		string path
	)
	{
		using TempDirectory directory = new(editorConfig: false);

		const string source = "<root><A/><B/></root>";

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());

		_ = directory.Write(
			".csharpierrc.json",
			"""{"overrides":[{"files":"*.custom","formatter":"xml"}]}"""
		);

		_ = directory.Write("abc.custom", source);
		_ = directory.Write("skip.custom", source);
		_ = directory.Write("notes.txt", source);

		TestGit.Init(directory.Root);

		(int check, string details, string error) = Run(directory.Root, "--check", filter, path);

		Assert.AreEqual(1, check, error);
		Assert.Contains("    abc.custom", details);
		Assert.Contains("    skip.custom", details);
		Assert.DoesNotContain("unsupported file type", details + error);

		(int write, string report, string problems) = Run(
			directory.Root,
			"--all",
			filter,
			path,
			"--exclude",
			"skip.custom"
		);

		Assert.AreEqual(0, write, problems);
		Assert.Contains("Formatting finished.", report);
		Assert.DoesNotContain("unsupported file type", report + problems);
		Assert.AreNotEqual(source, directory.Read("abc.custom"));
		Assert.AreEqual(source, directory.Read("skip.custom"));
		Assert.AreEqual(source, directory.Read("notes.txt"));

		(int again, _, string finalError) = Run(
			directory.Root,
			"--check",
			"--exclude",
			"skip.custom"
		);

		Assert.AreEqual(0, again, finalError);
	}

	[TestMethod]
	public void AnExcludeThatMatchesNothingStillChecksASolutionWithNoSupportedExtension()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			"App.sln",
			"Microsoft Visual Studio Solution File, Format Version 12.00\n# Visual Studio Version 17\nGlobal\nEndGlobal\n"
		);

		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());

		TestGit.Init(directory.Root);

		foreach (string mode in new[] { "--check", "--all" })
		{
			(int code, string output, string error) = Run(
				directory.Root,
				mode,
				"--exclude",
				"missing.xyz"
			);

			Assert.AreEqual(1, code, error);
			Assert.Contains("CSharpier checked no file", output);
			Assert.DoesNotContain("unsupported file type", output + error);

			(int empty, string report, string problems) = Run(
				directory.Root,
				mode,
				"--exclude",
				"**"
			);

			Assert.AreEqual(0, empty, problems);
			Assert.Contains("No source, project or markup file left", report);
			Assert.DoesNotContain("Local tools", report);
		}
	}

	[TestMethod]
	public void AnExcludeThatMatchesNothingKeepsCSharpiersEmptyScanWarning()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write(".csharpierignore", "*.slnx\n");

		TestGit.Init(directory.Root);

		(int check, string output, string error) = Run(
			directory.Root,
			"--check",
			"--exclude",
			"missing.xyz"
		);

		Assert.AreEqual(1, check, error);
		Assert.Contains("CSharpier checked no file", output);
	}

	[TestMethod]
	public void AnExcludeKeepsFilesCSharpierScansEvenWhenGitIgnoresThemLocally()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string source = "<root><A/><B/></root>";

		_ = directory.Write("App.slnx", "<Solution />\n");
		_ = directory.Write(".config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("hidden.xml", source);
		_ = directory.Write("skip.xml", source);

		TestGit.Init(directory.Root);
		_ = directory.Write(".git/info/exclude", "hidden.xml\n");

		(int check, string output, string error) = Run(
			directory.Root,
			"--check",
			"--exclude",
			"missing.xyz"
		);

		Assert.AreEqual(1, check, error);
		Assert.Contains("    hidden.xml", output);

		(int write, string report, string problems) = Run(
			directory.Root,
			"--all",
			"--exclude",
			"skip.xml"
		);

		Assert.AreEqual(0, write, problems);
		Assert.Contains("Formatting finished.", report);
		Assert.AreNotEqual(source, directory.Read("hidden.xml"));
		Assert.AreEqual(source, directory.Read("skip.xml"));
	}

	[TestMethod]
	public void ExcludingAProjectAndMarkupLeavesThemOutOfBothCSharpierPasses()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string source = "<root><a/></root>";
		const string project = "<Project><ItemGroup><Item Include=\"a\"/></ItemGroup></Project>";

		_ = directory.Write(
			"app/App.slnx",
			"""<Solution><Project Path="A/A.csproj" /></Solution>"""
		);

		_ = directory.Write(
			"app/A/A.csproj",
			"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>"""
		);

		_ = directory.Write("app/A/C.cs", "namespace A;\n\npublic class C { }\n");
		_ = directory.Write("app/.config/dotnet-tools.json", ReadRepositoryManifest());
		_ = directory.Write("app/@keep[1].xml", source);
		_ = directory.Write("app/Skip.csproj", project);
		_ = directory.Write("app/deep/Skip.xml", source);
		_ = directory.Write("outside.xml", source);

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		string[] arguments = ["--exclude", "app/**/skip.{csproj,xml}", "app"];

		(int code, string output, string error) = Run(directory.Root, ["--all", .. arguments]);

		Assert.AreEqual(0, code, error);
		Assert.Contains("./@keep[1].xml", output);
		Assert.Contains("==> CSharpier again", output);
		Assert.Contains("==> Source layout (CSharpier, blank lines aside)", output);
		Assert.DoesNotContain("Skip.csproj", output);
		Assert.DoesNotContain("Skip.xml", output);
		Assert.AreNotEqual(source, directory.Read("app/@keep[1].xml"));
		Assert.AreEqual(source, directory.Read("outside.xml"));
		Assert.AreEqual(source, directory.Read("app/deep/Skip.xml"));
		Assert.AreEqual(project, directory.Read("app/Skip.csproj"));

		(int check, _, string problems) = Run(directory.Root, ["--check", .. arguments]);
		Assert.AreEqual(0, check, problems);
	}

	/// <summary>
	/// A project in <c>A</c> whose style rule asks for a file-scoped namespace, and the sources
	/// it commits.
	/// </summary>
	private static void WriteIncludeFixture(TempDirectory directory, params string[] sources)
	{
		_ = directory.Write(
			".editorconfig",
			"root = true\n\n[*.cs]\ncsharp_style_namespace_declarations = file_scoped:suggestion\n"
		);

		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		foreach (string source in sources)
		{
			_ = directory.Write(
				source,
				BuildOldStyleSource(Path.GetFileNameWithoutExtension(source).TrimStart('-'))
			);
		}

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);
	}

	private static string BuildOldStyleSource(string type) =>
		$"namespace A\n{{\n\tpublic static class {type}\n\t{{\n\t}}\n}}\n";

	private static string ReadRepositoryManifest() =>
		File.ReadAllText(RepositoryPaths.Below("dotnet", ".config", "dotnet-tools.json"));

	private static RunResult Run(string workingDirectory, params string[] args)
	{
		using StringWriter output = new();
		using StringWriter error = new();

		int exitCode = FormatTool.Run(
			args,
			output,
			error,
			workingDirectory,
			cancellationToken: CancellationToken.None
		);

		return new(exitCode, output.ToString(), error.ToString().ReplaceLineEndings("\n"));
	}
}
