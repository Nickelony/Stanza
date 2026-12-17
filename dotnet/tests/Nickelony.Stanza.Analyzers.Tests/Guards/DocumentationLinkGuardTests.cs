using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Guards that every link in the Markdown resolves to a file and a heading.</summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class DocumentationLinkGuardTests
{
	private const string RepositoryUrl = "https://github.com/Nickelony/Stanza/";
	private const string BlobUrl = RepositoryUrl + "blob/main/";

	// The repository has no wiki: a page lives in docs/ and is read on GitHub.
	private const string WikiUrl = RepositoryUrl + "wiki";

	[TestMethod]
	public void EveryLinkInTheMarkdownResolvesToAFileAndAnAnchor()
	{
		string root = RepositoryPaths.Root();
		string site = RuleDocumentationGuardTests.ReadSiteUrl();

		Dictionary<string, HashSet<string>> anchors = new(StringComparer.Ordinal);
		List<string> violations = [];
		int links = 0;

		foreach (string file in MarkdownScan.Files(root, skipped: []))
		{
			(int count, List<string> unresolved) = FindUnresolvedLinks(root, file, site, anchors);

			links += count;
			violations.AddRange(unresolved);
		}

		Assert.IsGreaterThan(0, links, "No link was read, so none was resolved.");

		GuardAssert.None(violations, "Links that do not resolve to a file and a heading");
	}

	[TestMethod]
	public void APackageReadmeHoldsNoRelativeLink()
	{
		// A package readme shows on NuGet, npm and PyPI, where a relative link breaks; an anchor in the page still works.
		(string File, int Number, string Target)[] links = PackageReadmeLinks();

		Assert.IsGreaterThan(0, links.Length, "No link was read, so none was checked.");

		string[] violations =
		[
			.. from link in links
			where !IsAbsoluteOrAnchor(link.Target)
			select $"{link.File}:{link.Number}  {link.Target}",
		];

		GuardAssert.None(violations, "Package readme links that are relative");
	}

	[TestMethod]
	public void APackageReadmeLinksARuleWhereItsReaderOpensIt()
	{
		string site = RuleDocumentationGuardTests.ReadSiteUrl();

		string[] violations =
		[
			.. from link in PackageReadmeLinks()
			let problem = CheckReadmeRuleLink(link.Target, site)
			where problem is not null
			select $"{link.File}:{link.Number}  {link.Target}  ({problem})",
		];

		GuardAssert.None(violations, "Package readme links that open a rule away from its reader");
	}

	[TestMethod]
	[DataRow(
		"https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/Z.md",
		"configurator"
	)]
	[DataRow(
		"https://github.com/Nickelony/Stanza/blob/main/docs/markup/rules/Z.md",
		"configurator"
	)]
	[DataRow("https://example.test/js/#sel=separate-await-runs", "GitHub")]
	[DataRow("https://example.test/py/#sel=ZA3006", "GitHub")]
	[DataRow("https://example.test/js/#separate-await-runs=n&sel=separate-await-runs", "GitHub")]
	[DataRow("https://example.test/#sel=ZA0004", null)]
	[DataRow("https://example.test/js/", null)]
	[DataRow("https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/x.md", null)]
	public void APackageReadmeRuleLinkIsCheckedAgainstItsReader(string target, string? address)
	{
		string? problem = CheckReadmeRuleLink(target, "https://example.test/");

		if (address is null)
			Assert.IsNull(problem, $"{target} was reported: {problem}");
		else
			Assert.Contains($"by its {address} address", problem ?? string.Empty);
	}

	// The configurator shows a C# or markup rule with its examples, and a JS or Python rule page is read on GitHub.
	private static string? CheckReadmeRuleLink(string target, string site)
	{
		if (
			target.StartsWith($"{BlobUrl}docs/csharp/rules/", StringComparison.Ordinal)
			|| target.StartsWith($"{BlobUrl}docs/markup/rules/", StringComparison.Ordinal)
		)
		{
			return "link a C# or markup rule by its configurator address";
		}

		if (!target.StartsWith(site, StringComparison.Ordinal))
			return null;

		(string page, string hash) = Split(target[site.Length..]);

		if (SelectedId(hash) is null || !IsJsOrPythonPage(page))
			return null;

		return "link a JS or Python rule page by its GitHub address";
	}

	// The site reads its hash as URLSearchParams does, and a shared address names the selection after the settings.
	private static string? SelectedId(string hash)
	{
		foreach (string entry in hash.Split('&'))
		{
			if (entry.StartsWith("sel=", StringComparison.Ordinal))
				return Uri.UnescapeDataString(entry["sel=".Length..]);
		}

		return null;
	}

	private static bool IsJsOrPythonPage(string page)
	{
		string js = RuleDocumentationGuardTests.SitePagePath("js");
		string python = RuleDocumentationGuardTests.SitePagePath("python");

		return page == js || page == python;
	}

	private static (string File, int Number, string Target)[] PackageReadmeLinks()
	{
		string root = RepositoryPaths.Root();

		string[] readmes =
		[
			RepositoryPaths.Below("js", "eslint-plugin", "README.md"),
			RepositoryPaths.Below("js", "stylelint-config", "README.md"),
			RepositoryPaths.Below("py", "README.md"),

			.. Directory
				.GetDirectories(RepositoryPaths.Below("dotnet", "src"))
				.Select(static project => Path.Combine(project, "README.md"))
				.Where(File.Exists),
		];

		return
		[
			.. from file in readmes
			from link in ReadTargets(file)
			select (MarkdownScan.Relative(root, file), link.Number, link.Target),
		];
	}

	[TestMethod]
	public void APageUnderDocsLinksAFileOfTheRepositoryByItsRelativePath()
	{
		string root = RepositoryPaths.Root();
		List<string> violations = [];

		string[] directories =
		[
			RepositoryPaths.Below("docs"),
			RepositoryPaths.Below("dotnet", "docs"),
			RepositoryPaths.Below("js", "eslint-plugin", "docs"),
			RepositoryPaths.Below("py", "docs"),
		];

		foreach (string directory in directories)
		{
			(string File, int Number, string Target)[] links =
			[
				.. from file in RepositoryFiles.Under(directory, "*.md")
				from link in ReadTargets(file)
				select (MarkdownScan.Relative(root, file), link.Number, link.Target),
			];

			// A directory that yields no link was read by a path that matches no file, which would pass unseen.
			string relative = MarkdownScan.Relative(root, directory);
			Assert.IsGreaterThan(0, links.Length, $"No link was read under {relative}.");

			violations.AddRange(
				from link in links
				where link.Target.StartsWith(RepositoryUrl, StringComparison.Ordinal)
				select $"{link.File}:{link.Number}  {link.Target}"
			);
		}

		GuardAssert.None(violations, "Docs links that spell out the repository address");
	}

	[TestMethod]
	public void TheDocumentationIndexLinksEachGuide()
	{
		string index = RepositoryPaths.Below("docs", "README.md");
		string directory = Path.GetDirectoryName(index)!;

		HashSet<string> linked =
		[
			.. from link in ReadTargets(index)
			select Path.GetFullPath(Path.Combine(directory, Split(link.Target).Location)),
		];

		// A guide is a page of the docs of a product, a page of a code only a tool reports, or a maintainer page beside the code.
		string[] guides =
		[
			.. from path in new[]
			{
				RepositoryPaths.Below("docs"),
				RepositoryPaths.Below("docs", "csharp"),
				RepositoryPaths.Below("docs", "markup"),
				RepositoryPaths.Below("docs", "markup", "tool"),
				RepositoryPaths.Below("docs", "js"),
				RepositoryPaths.Below("docs", "js", "stylelint"),
				RepositoryPaths.Below("docs", "python"),
				RepositoryPaths.Below("dotnet", "docs"),
				RepositoryPaths.Below("js", "eslint-plugin", "docs"),
				RepositoryPaths.Below("py", "docs"),
				RepositoryPaths.Below("rust", "docs"),
				RepositoryPaths.Below("docs", "rust"),
				RepositoryPaths.Below("docs", "lua"),
			}
			from file in Directory.GetFiles(path, "*.md")
			where !string.Equals(file, index, StringComparison.Ordinal)
			select Path.GetFullPath(file),
		];

		Assert.IsNotEmpty(guides, "No guide was found, so none was checked.");

		string[] missing =
		[
			.. from guide in guides
			where !linked.Contains(guide)
			select MarkdownScan.Relative(RepositoryPaths.Root(), guide),
		];

		GuardAssert.None(missing, "Guides that docs/README.md does not link");
	}

	[TestMethod]
	public void ALinkToAMissingFileOrHeadingIsFound()
	{
		using TempDirectory directory = new(editorConfig: false);

		const string content = """
			# Page

			[missing file](missing.md)
			[missing heading](other.md#nope)
			[heading](other.md#real-heading)
			[own heading](#page)
			[outside](https://example.com/)
			<img src="missing.svg" alt="" />
			""";

		string page = directory.Write("page.md", content);

		_ = directory.Write("other.md", "# Real heading\n");

		(int count, List<string> violations) = FindUnresolvedLinks(
			root: directory.Root,
			file: page,
			site: "https://example.test/",
			anchors: new(StringComparer.Ordinal)
		);

		Assert.AreEqual(6, count);
		Assert.HasCount(3, violations);
		Assert.Contains("missing.md", violations[0]);
		Assert.Contains("other.md#nope", violations[1]);
		Assert.Contains("missing.svg", violations[2]);
	}

	private static IEnumerable<(int Number, string Target)> ReadTargets(string file)
	{
		foreach ((int number, string line) in MarkdownScan.ProseLines(File.ReadLines(file)))
		{
			foreach (Match match in LinkPattern().Matches(line))
				yield return (number, Target(match));
		}
	}

	private static bool IsAbsoluteOrAnchor(string target)
	{
		return target.StartsWith('#')
			|| target.Contains("://", StringComparison.Ordinal)
			|| target.StartsWith("mailto:", StringComparison.Ordinal);
	}

	private static (int Links, List<string> Violations) FindUnresolvedLinks(
		string root,
		string file,
		string site,
		Dictionary<string, HashSet<string>> anchors
	)
	{
		string relative = MarkdownScan.Relative(root, file);
		List<string> violations = [];
		int links = 0;

		foreach ((int number, string line) in MarkdownScan.ProseLines(File.ReadLines(file)))
		{
			foreach (Match match in LinkPattern().Matches(line))
			{
				links++;

				string target = Target(match);
				string? problem = Check(root, file, target, site, anchors);

				if (problem is not null)
					violations.Add($"{relative}:{number}  {target}  ({problem})");
			}
		}

		return (links, violations);
	}

	private static string? Check(
		string root,
		string file,
		string target,
		string site,
		Dictionary<string, HashSet<string>> anchors
	)
	{
		string location;
		string anchor;
		string full;

		if (target.StartsWith(WikiUrl, StringComparison.Ordinal))
			return "the repository has no wiki, so link the file under docs/";

		if (target.StartsWith(site, StringComparison.Ordinal))
			return CheckSiteLink(root, target[site.Length..]);

		if (target.StartsWith(BlobUrl, StringComparison.Ordinal))
		{
			(location, anchor) = Split(target[BlobUrl.Length..]);
			full = Path.Combine(root, location);
		}
		else if (
			target.Contains("://", StringComparison.Ordinal)
			|| target.StartsWith("mailto:", StringComparison.Ordinal)
		)
		{
			return null;
		}
		else
		{
			(location, anchor) = Split(target);

			full =
				location.Length == 0
					? file
					: Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, location));
		}

		if (!File.Exists(full) && !Directory.Exists(full))
			return "no such file";

		if (
			anchor.Length == 0
			|| !File.Exists(full)
			|| !full.EndsWith(".md", StringComparison.Ordinal)
		)
		{
			return null;
		}

		return Anchors(full, anchors).Contains(anchor)
			? null
			: $"no heading '{anchor}' in {Path.GetRelativePath(root, full).Replace('\\', '/')}";
	}

	private static (string Location, string Anchor) Split(string target)
	{
		int hash = target.IndexOf('#');
		return hash < 0 ? (target, string.Empty) : (target[..hash], target[(hash + 1)..]);
	}

	[TestMethod]
	[DataRow("#sel=ZA0004", null)]
	[DataRow("#ZA0018=e&sel=ZA0004", null)]
	[DataRow("#ZA0018=e", null)]
	[DataRow("#ZA0018=e&sel=ZA9999", "no rule page")]
	[DataRow("#level=stanza&sel=stanza_nothing", "no option page")]
	[DataRow("markup/#level=stanza&sel=ZA0004", "the site lists ZA0004")]
	public void ASiteLinkIsCheckedWhereverItsHashNamesTheSelection(string rest, string? expected)
	{
		string? problem = CheckSiteLink(RepositoryPaths.Root(), rest);

		if (expected is null)
			Assert.IsNull(problem, $"{rest} was reported: {problem}");
		else
			Assert.Contains(expected, problem ?? string.Empty);
	}

	// A link to the site that selects a rule or a key names one with a page, on the page of the site that lists it.
	private static string? CheckSiteLink(string root, string rest)
	{
		(string page, string hash) = Split(rest);
		string? id = SelectedId(hash);

		if (id is null || IsJsOrPythonPage(page))
			return null;

		string docs = Path.Combine(root, "docs");
		string csharp = Path.Combine(docs, "csharp");

		if (id.StartsWith("stanza_", StringComparison.Ordinal))
		{
			return File.Exists(Path.Combine(csharp, "options", $"{id}.md"))
				? null
				: "no option page of that key";
		}

		bool hasPage =
			Directory.GetFiles(Path.Combine(csharp, "rules"), $"{id}-*.md").Length > 0
			|| Directory.GetFiles(Path.Combine(docs, "markup", "rules"), $"{id}-*.md").Length > 0;

		if (!hasPage)
			return "no rule page of that ID";

		string expected = RuleDocumentationGuardTests.SitePageOf(id);

		return page == expected ? null : $"the site lists {id} on the page '{expected}'";
	}

	// GitHub numbers a repeated heading's anchor with a suffix: the second "Usage" becomes "usage-1".
	private static HashSet<string> Anchors(string file, Dictionary<string, HashSet<string>> cache)
	{
		if (cache.TryGetValue(file, out HashSet<string>? known))
			return known;

		HashSet<string> anchors = new(StringComparer.Ordinal);
		Dictionary<string, int> seen = new(StringComparer.Ordinal);

		foreach (string heading in Headings(file))
		{
			string slug = Slug(heading);
			int prior = seen.GetValueOrDefault(slug);

			anchors.Add(prior == 0 ? slug : $"{slug}-{prior}");
			seen[slug] = prior + 1;
		}

		cache[file] = anchors;

		return anchors;
	}

	private static IEnumerable<string> Headings(string file)
	{
		foreach ((_, string line) in MarkdownScan.ProseLines(File.ReadLines(file)))
		{
			Match match = HeadingPattern().Match(line);

			if (match.Success)
				yield return match.Groups[1].Value;
		}
	}

	// The anchor GitHub derives from a heading: link text only, lower case, no punctuation, a hyphen per space.
	private static string Slug(string heading)
	{
		string text = LinkTextPattern().Replace(heading, "$1").ToLowerInvariant();
		return PunctuationPattern().Replace(text, string.Empty).Trim().Replace(' ', '-');
	}

	// A target is that of a Markdown link or the source of an HTML image, such as a logo in the repository readme.
	private static string Target(Match match) =>
		match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;

	[GeneratedRegex(@"\]\(([^)\s]+)\)|<img\s[^>]*\bsrc=""([^""]+)""")]
	private static partial Regex LinkPattern();

	[GeneratedRegex(@"^#{1,6}\s+(.*?)\s*$")]
	private static partial Regex HeadingPattern();

	[GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
	private static partial Regex LinkTextPattern();

	[GeneratedRegex(@"[^\p{L}\p{N}\s_-]")]
	private static partial Regex PunctuationPattern();
}
