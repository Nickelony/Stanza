using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Configuration;

namespace Nickelony.Stanza.Markup.Tests;

/// <summary>
/// Holds the section matcher to Roslyn's own <see cref="AnalyzerConfigSet"/>, which decides what a
/// section reaches in the build.
/// </summary>
[TestClass]
public sealed class SectionGlobTests
{
	/// <summary>A directory that is never read: both sides match the path as text.</summary>
	private static readonly string s_root = Path.GetFullPath(
		Path.Combine(Path.GetTempPath(), "stanza-section-glob")
	);

	/// <summary>
	/// The forms the tool once read another way, and the edges of the translation, each written as
	/// a header holds it.
	/// </summary>
	private static readonly string[] s_globs =
	[
		"*.xml",
		"*.XML",
		"x.xml",
		"*",
		"**",
		"**.xml",
		"?.xml",
		"a?c.xml",
		"src/*.xml",
		"/src/*.xml",
		"/*.xml",
		"src/**/x.xml",
		"src/**",
		"**/x.xml",
		"**/*.xml",
		"**/{bin,obj}/**",
		"{a}.xml",
		"{}.xml",
		"{a,b}.xml",
		"{a,{b,c}}.xml",
		"*.{xml,config}",
		"{src,lib}/*.xml",
		"{a,b/c}.xml",
		"[ab].xml",
		"[!a].xml",
		"[^a].xml",
		"[a-c].xml",
		"a[!b]c.xml",
		"[]a].xml",
		"[a,b].xml",
		"{[}],x}.xml",
		"file{1..3}.xml",
		"file{-1..4}.xml",
		"file{3..1}.xml",
		"file{1..3}{1..3}.xml",
		"a{1..3}*.xml",
		"file{1..}.xml",
		"file{a..c}.xml",
		"file{1..99999999999}.xml",
		@"a\*.xml",
		@"a\[b].xml",
		@"src\x.xml",
		@"a\{b,c}.xml",
		"a,b.xml",
		"a}.xml",
		"{a.xml",
		"[a.xml",
		@"a\",
		@"[a\].xml",
	];

	private static readonly string[] s_paths =
	[
		"x.xml",
		"X.XML",
		"x.XML",
		"a.xml",
		"b.xml",
		"c.xml",
		"d.xml",
		"^.xml",
		"].xml",
		"}.xml",
		",.xml",
		"{a}.xml",
		".xml",
		"abc.xml",
		"a/c.xml",
		"a*.xml",
		"a[b].xml",
		"a,b.xml",
		"ab.xml",
		"ac.xml",
		"x.config",
		"src/x.xml",
		"src/a/x.xml",
		"src/a/b/x.xml",
		"srcx.xml",
		"lib/x.xml",
		"b/c.xml",
		"bin/x.xml",
		"p/obj/q/x.xml",
		"file1.xml",
		"file2.xml",
		"file3.xml",
		"file0.xml",
		"file4.xml",
		"file-1.xml",
		"file12.xml",
		"file13.xml",
		"file33.xml",
		"a12.xml",
		"a2b.xml",
		"a2.xml",
	];

	[TestMethod]
	public void EachSectionReachesTheFilesRoslynReaches()
	{
		List<string> disagreements = [];

		foreach (string glob in s_globs)
		{
			AnalyzerConfigSet roslyn = CreateRoslynSet(glob);

			foreach (string path in s_paths)
			{
				bool expected = roslyn
					.GetOptionsForSourcePath(Path.Combine(s_root, path))
					.AnalyzerOptions.ContainsKey("key");

				bool actual = SectionGlob.IsMatch(
					glob,
					path.Replace('/', Path.DirectorySeparatorChar)
				);

				if (expected != actual)
					disagreements.Add($"[{glob}] {path}: Roslyn {expected}, tool {actual}");
			}
		}

		Assert.IsEmpty(disagreements, string.Join("\n", disagreements));
	}

	// A header the tool refuses is one Roslyn reads as no glob, so the section reaches no file in either.
	[TestMethod]
	[DataRow("a,b.xml", "a ',' stands outside any braces")]
	[DataRow("a}.xml", "a '}' stands outside any braces")]
	[DataRow("{a.xml", "a '{' is not closed")]
	[DataRow("[a.xml", "the character class is not closed")]
	[DataRow(@"a\", "a backslash at the end of the header escapes nothing")]
	[DataRow(
		"file{1..99999999999}.xml",
		"the range '{1..99999999999}' has a bound that is not a 32-bit whole number"
	)]
	public void AHeaderRoslynDoesNotReadIsRefusedWithItsReason(string glob, string reason)
	{
		Assert.IsFalse(SectionGlob.TryValidate(glob, out string? refusal));
		Assert.AreEqual(reason, refusal);
	}

	// Roslyn caps neither the length nor the nesting, and the tool caps only the nesting its recursion pays for.
	[TestMethod]
	public void ALongHeaderMatchesAndOnlyADeepNestingIsRefused()
	{
		string name = new('a', 1_100);

		Assert.IsTrue(SectionGlob.IsMatch(name, name));

		Assert.IsTrue(
			CreateRoslynSet(name)
				.GetOptionsForSourcePath(Path.Combine(s_root, name))
				.AnalyzerOptions.ContainsKey("key")
		);

		int depth = SectionGlob.MaxNesting;

		Assert.IsTrue(
			SectionGlob.IsMatch(new string('{', depth) + "a" + new string('}', depth), "a")
		);

		Assert.IsFalse(
			SectionGlob.TryValidate(
				new string('{', depth + 1) + "a" + new string('}', depth + 1),
				out string? refusal
			)
		);

		Assert.AreEqual($"it nests braces more than {depth} deep", refusal);
	}

	// Roslyn writes these as a regex .NET cannot parse, so it fails to read the whole file; the tool refuses the header alone.
	[TestMethod]
	[DataRow("[]")]
	[DataRow("[!]")]
	[DataRow("{[]}.xml")]
	[DataRow("[z-a].xml")]
	[DataRow(@"[\p].xml")]
	public void AHeaderWhoseRegexRoslynCannotParseIsRefused(string glob)
	{
		Assert.IsFalse(SectionGlob.TryValidate(glob, out _));
		Assert.Throws<ArgumentException>(() => CreateRoslynSet(glob));
	}

	// The matcher keeps no memo of a timeout, so each section that holds the header can remember its own.
	[TestMethod]
	public void AHeaderThatRunsOutOfTimeSaysSo()
	{
		string glob = string.Concat(Enumerable.Repeat("*a", 120)) + "b";

		Assert.IsFalse(SectionGlob.IsMatch(glob, new string('a', 400), out bool timedOut));
		Assert.IsTrue(timedOut);
	}

	// The linear engine refuses about 200 literals, so a longer header takes the backtracking engine and still matches as Roslyn does.
	[TestMethod]
	public void AHeaderTooLargeForTheLinearEngineStillMatchesAsRoslynDoes()
	{
		string names = string.Join(
			",",
			Enumerable.Range(0, 60).Select(static index => $"name{index}")
		);

		string glob = $"src/**/{{{names}}}.xml";

		AnalyzerConfigSet roslyn = CreateRoslynSet(glob);

		foreach (
			string path in new[]
			{
				"src/a/name59.xml",
				"src/name59.xml",
				"src/a/name60.xml",
				"SRC/a/name1.xml",
			}
		)
		{
			bool expected = roslyn
				.GetOptionsForSourcePath(Path.Combine(s_root, path))
				.AnalyzerOptions.ContainsKey("key");

			Assert.AreEqual(
				expected,
				SectionGlob.IsMatch(glob, path.Replace('/', Path.DirectorySeparatorChar)),
				path
			);
		}

		Assert.IsTrue(SectionGlob.IsMatch(glob, Path.Combine("src", "a", "name59.xml")));
	}

	// A hostile header that would make a backtracking engine retry each star still matches at once.
	[TestMethod]
	[DoNotParallelize]
	public void AHeaderOfManyStarsMatchesALongNameInLinearTime()
	{
		var stopwatch = Stopwatch.StartNew();

		Assert.IsFalse(
			SectionGlob.IsMatch(
				string.Concat(Enumerable.Repeat("*a", 40)) + "b",
				new string('a', 5_000)
			)
		);

		Assert.IsLessThan(2_000, stopwatch.ElapsedMilliseconds, "the match took too long.");
	}

	private static AnalyzerConfigSet CreateRoslynSet(string glob)
	{
		var config = AnalyzerConfig.Parse(
			$"root = true\n[{glob}]\nkey = set\n",
			Path.Combine(s_root, ".editorconfig")
		);

		return AnalyzerConfigSet.Create(ImmutableArray.Create(config));
	}
}
