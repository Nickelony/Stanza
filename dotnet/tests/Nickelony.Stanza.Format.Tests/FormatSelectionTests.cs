using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Cli;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed class FormatSelectionTests
{
	[TestMethod]
	[DataRow("n.extra", "N.extra", "n.extra")]
	[DataRow("docs/a.extra", "Docs/a.extra", "docs")]
	public void AnIncludeKeepsOnlyTheFileOrDirectoryItNames(
		string kept,
		string other,
		string include
	)
	{
		using TempDirectory directory = new();
		_ = CaseSensitiveDirectory.Create(directory, "cased");
		_ = directory.Write("App.slnx", "<Solution />");
		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("cased/" + kept, "<root/>");
		_ = directory.Write("cased/" + other, "<<<<<<< conflict\n");

		foreach (string[] mode in new string[][] { ["--all"], ["--since", "HEAD"] })
		{
			RunResult run = Run(directory, [.. mode, "--include", "cased/" + include]);

			Assert.AreEqual(0, run.ExitCode, run.Error + run.Output);
			Assert.Contains("1 file(s)", run.Output);
			Assert.DoesNotContain(other, run.Output);
		}

		RunResult both = Run(
			directory,
			"--all",
			"--include",
			"cased/" + kept,
			"--include",
			"cased/" + other
		);

		Assert.Contains("2 file(s)", both.Output);
		Assert.Contains(other, both.Output);
	}

	[TestMethod]
	[DataRow("n.extra", "N.extra")]
	[DataRow("docs/item.extra", "Docs/item.extra")]
	public void AnIncludeSelectsOnlyOneNameOfAHardLinkedFile(string kept, string other)
	{
		using TempDirectory directory = new();
		_ = CaseSensitiveDirectory.Create(directory, "cased");
		_ = directory.Write("App.slnx", "<Solution />");
		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		string first = directory.Write("cased/" + kept, "<<<<<<< conflict\n");

		string second = Path.Combine(
			directory.Root,
			"cased",
			other.Replace('/', Path.DirectorySeparatorChar)
		);

		_ = Directory.CreateDirectory(Path.GetDirectoryName(second)!);

		if (!TempDirectory.TryCreateHardLink(second, first))
			ExpectedSkip.Skip("No hard link could be created.");

		foreach (string[] mode in new string[][] { ["--all"], ["--since", "HEAD"] })
		{
			RunResult run = Run(directory, [.. mode, "--include", "cased/" + kept]);

			Assert.Contains("1 file(s)", run.Output);
			Assert.Contains("cased/" + kept, run.Output);
			Assert.DoesNotContain("cased/" + other, run.Output);
		}

		RunResult both = Run(directory, "--all", "--include", "cased");
		Assert.Contains("2 file(s)", both.Output);
	}

	[TestMethod]
	public void AnIncludeUnderASiblingThatDiffersFromTheRepositoryRootOnlyInCaseIsOutside()
	{
		using TempDirectory directory = new();

		string parent = CaseSensitiveDirectory.Create(directory, "cased");
		string root = Path.Combine(parent, "ROOT");

		_ = directory.Write("cased/ROOT/App.slnx", "<Solution />");

		// The fixture clears the read-only objects in its own .git directory.
		TestGit.Run(
			root,
			"init",
			"--quiet",
			"--separate-git-dir",
			Path.Combine(directory.Root, ".git")
		);

		TestGit.CommitAll(root);

		_ = directory.Write("cased/ROOT/copy.extra", "<inside/>");
		_ = directory.Write("cased/root/copy.extra", "<outside/>");

		foreach (string[] mode in new string[][] { ["--all"], ["--since", "HEAD"] })
		{
			using StringWriter output = new();
			using StringWriter error = new();

			int code = FormatTool.Run(
				args: [.. mode, "--include", "../root/copy.extra"],
				output,
				error,
				workingDirectory: root
			);

			Assert.AreEqual(2, code, output.ToString());
			Assert.Contains("lies outside the git repository", error.ToString());
			Assert.IsEmpty(output.ToString());
			Assert.AreEqual("<inside/>", directory.Read("cased/ROOT/copy.extra"));
			Assert.AreEqual("<outside/>", directory.Read("cased/root/copy.extra"));
		}
	}

	[TestMethod]
	public void AnIncludeCannotRedirectACommandToAnIgnoredFileBesideTheSolution()
	{
		if (!OperatingSystem.IsWindows())
		{
			ExpectedSkip.Skip(
				"Only Windows needs a case check before a command changes directories."
			);
		}

		using TempDirectory directory = new();
		_ = CaseSensitiveDirectory.Create(directory, "cased");

		const string solution = "cased/App/App.slnx";

		_ = directory.Write(solution, "<Solution />");
		_ = directory.Write("cased/App/.gitignore", "copy.extra\n");

		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);

		_ = directory.Write("cased/App/copy.extra", "<ignored/>");
		_ = directory.Write("cased/app/copy.extra", "<selected/>");

		foreach (string[] mode in new string[][] { ["--all"], ["--since", "HEAD"] })
		{
			RunResult run = Run(
				directory,
				[.. mode, "--include", "cased/app/copy.extra", solution]
			);

			Assert.AreEqual(2, run.ExitCode, run.Error);
			Assert.IsEmpty(run.Output);
			Assert.Contains("cased/app/copy.extra", run.Error);
			Assert.Contains("cased/App", run.Error);
			Assert.AreEqual("<ignored/>", directory.Read("cased/App/copy.extra"));
			Assert.AreEqual("<selected/>", directory.Read("cased/app/copy.extra"));
		}
	}

	[TestMethod]
	public void AnotherSpellingOfOneDirectoryStillSelectsItsFiles()
	{
		using TempDirectory directory = new();

		_ = directory.Write("App/App.slnx", "<Solution />");
		_ = directory.Write("App/docs/item.extra", "<root/>");
		_ = directory.Write("App/docs/excluded.extra", "<<<<<<< conflict\n");

		if (!File.Exists(Path.Combine(directory.Root, "app/App.slnx")))
			ExpectedSkip.Skip("The directory distinguishes names by case.");

		TestGit.Init(directory.Root);

		RunResult run = Run(
			directory,
			"--all",
			"--include",
			"APP/DOCS",
			"--exclude",
			"**/excluded.extra",
			"app/App.slnx"
		);

		Assert.AreEqual(0, run.ExitCode, run.Error);
		Assert.Contains("1 file(s)", run.Output);

		string alias = Path.Combine(
			"..",
			Path.GetFileName(directory.Root).ToUpperInvariant(),
			"APP/DOCS/ITEM.extra"
		);

		RunResult file = Run(directory, "--all", "--include", alias, "App/App.slnx");

		Assert.AreEqual(0, file.ExitCode, file.Error);
		Assert.Contains("1 file(s)", file.Output);
	}

	[TestMethod]
	[DataRow("Foo.cs", "FOO.cs", "foo.cs")]
	[DataRow("FOO.cs", "foo.cs", "Foo.cs")]
	[DataRow("link/file.cs", "Link/file.cs", "Link/file.cs")]
	public void AFilteredRunChecksTheRemainingSourcesWhateverTheirOrder(
		string first,
		string second,
		string third
	)
	{
		if (!OperatingSystem.IsWindows())
			ExpectedSkip.Skip("Only Windows checks the identities of compiled sources.");

		using TempDirectory directory = new();
		string cased = CaseSensitiveDirectory.Create(directory, "cased");

		if (first == "link/file.cs")
		{
			_ = directory.Write("target/file.cs", "class Other { }");

			if (
				!TempDirectory.TryCreateDirectoryLink(
					Path.Combine(cased, "link"),
					Path.Combine(directory.Root, "target")
				)
			)
			{
				ExpectedSkip.Skip("No directory link could be created.");
			}

			_ = directory.Write("cased/Link/file.cs", "class Real { }");
		}
		else
		{
			_ = directory.Write("cased/FOO.cs", "class Upper { }");
			_ = directory.Write("cased/foo.cs", "class Lower { }");
		}

		WriteProject(directory, first, second, third);

		RunResult run = Run(directory, "--all", "--exclude", "unrelated/**");

		Assert.AreEqual(2, run.ExitCode, run.Error + run.Output);
		Assert.Contains("differ only in case", run.Error);
		Assert.Contains(second, run.Error);
		Assert.IsEmpty(run.Output);
	}

	[TestMethod]
	public void AMissingSpellingCannotHideRepeatedReferencesToTheOnlyExistingFile()
	{
		using TempDirectory directory = new();
		_ = CaseSensitiveDirectory.Create(directory, "cased");
		_ = directory.Write("cased/FOO.cs", "class Upper { }\n");
		WriteProject(directory, first: "Foo.cs", second: "FOO.cs", third: "FOO.cs");

		RunResult run = Run(directory, "--check", "--exclude", "unrelated/**");

		Assert.Contains("--include ./cased/FOO.cs", run.Output);
		Assert.DoesNotContain("--include ./cased/Foo.cs", run.Output);
		Assert.DoesNotContain("differ only in case", run.Error);
	}

	private static void WriteProject(
		TempDirectory directory,
		string first,
		string second,
		string third
	)
	{
		_ = directory.Write("App.slnx", """<Solution><Project Path="App.csproj" /></Solution>""");

		_ = directory.Write(
			"App.csproj",

			$"""
			<Project Sdk="Microsoft.NET.Sdk">
			  <PropertyGroup>
			    <TargetFramework>net8.0</TargetFramework>
			    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
			  </PropertyGroup>
			  <ItemGroup>
			    <Compile Include="cased/{first}" />
			    <Compile Include="cased/{second}" />
			    <Compile Include="cased/{third}" />
			  </ItemGroup>
			</Project>
			"""
		);

		TestGit.Init(directory.Root);
	}

	private static RunResult Run(TempDirectory directory, params string[] args)
	{
		using StringWriter output = new();
		using StringWriter error = new();

		int code = FormatTool.Run(
			args: ["--layout", "none", .. args],
			output,
			error,
			workingDirectory: directory.Root
		);

		return new(code, output.ToString(), error.ToString());
	}
}
