using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>
/// Guards that no long sentence appears on two pages, so a fact cannot drift between them.
/// </summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class DocumentationRepetitionGuardTests
{
	// A sentence this long states a claim, so a copy of it on two pages is a second home for the claim.
	private const int LongSentenceWords = 12;

	// The rule source, the changelog, and machine-owned text, where a repeated sentence is not a second home.
	private static readonly string[] s_excludedFiles =
	[
		"STYLEGUIDE.md",
		"CHANGELOG.md",
		"AnalyzerReleases.Shipped.md",
		"AnalyzerReleases.Unshipped.md",
	];

	[GeneratedRegex(@"^\s*(?:[-*+]|\d+[.)])\s+", RegexOptions.CultureInvariant)]
	private static partial Regex ListItem();

	[GeneratedRegex(@"\]\([^)]*\)", RegexOptions.CultureInvariant)]
	private static partial Regex LinkTarget();

	[GeneratedRegex(@"(?<=[.!?])\s+", RegexOptions.CultureInvariant)]
	private static partial Regex SentenceEnd();

	[TestMethod]
	public void NoLongSentenceAppearsOnTwoPages()
	{
		string root = RepositoryPaths.Root();

		Dictionary<string, SortedSet<string>> pagesBySentence = IndexSentences(
			ProsePages(root)
				.Select(file => (MarkdownScan.Relative(root, file), File.ReadLines(file)))
		);

		Assert.IsNotEmpty(pagesBySentence, "No long sentence was read, so no page was compared.");

		GuardAssert.None(
			FindRepeated(pagesBySentence),

			$"A sentence of at least {LongSentenceWords} words appears on more than one page. "
				+ "Keep it on the page that owns the fact and link that page from the others"
		);
	}

	[TestMethod]
	public void ALongSentenceOnTwoPagesIsFoundAndAShortOneIsNot()
	{
		string[] shared =
		[
			"The guards read each page and report any claim that two pages state alike.",
			"Short is fine.",
		];

		string[] wrapped =
		[
			"The guards read each page and",
			"report any claim that two pages state alike.",
		];

		Dictionary<string, SortedSet<string>> pagesBySentence = IndexSentences([
			("docs/First.md", shared),
			("docs/Second.md", wrapped),
			("docs/Third.md", ["Short is fine."]),
		]);

		string[] violations = [.. FindRepeated(pagesBySentence)];

		Assert.ContainsSingle(violations);
		Assert.StartsWith("docs/First.md, docs/Second.md:", violations[0]);
	}

	private static Dictionary<string, SortedSet<string>> IndexSentences(
		IEnumerable<(string Page, IEnumerable<string> Lines)> pages
	)
	{
		Dictionary<string, SortedSet<string>> pagesBySentence = new(StringComparer.Ordinal);

		foreach ((string page, IEnumerable<string> lines) in pages)
		{
			foreach (string sentence in Sentences(lines))
			{
				if (!pagesBySentence.TryGetValue(sentence, out SortedSet<string>? known))
					pagesBySentence[sentence] = known = new(StringComparer.Ordinal);

				known.Add(page);
			}
		}

		return pagesBySentence;
	}

	private static List<string> FindRepeated(Dictionary<string, SortedSet<string>> pagesBySentence)
	{
		return
		[
			.. pagesBySentence
				.Where(pair => pair.Value.Count > 1)
				.Select(pair => $"{string.Join(", ", pair.Value)}: {pair.Key}"),
		];
	}

	// The guide pages: the root pages, the guides of docs/ and of each product, and the conventions and architecture of the .NET side.
	// A rule, option or tool page follows its template, so a sentence it shares with its siblings is the template's, not a fact's.
	private static IEnumerable<string> ProsePages(string root)
	{
		string docs = Path.Combine(root, "docs");

		string[] directories =
		[
			root,
			docs,
			Path.Combine(docs, "csharp"),
			Path.Combine(docs, "markup"),
			Path.Combine(docs, "js"),
			Path.Combine(docs, "js", "stylelint"),
			Path.Combine(docs, "python"),
			Path.Combine(docs, "rust"),
			Path.Combine(docs, "lua"),
			Path.Combine(root, "dotnet"),
			Path.Combine(root, "dotnet", "docs"),
		];

		return MarkdownScan
			.Files(root, s_excludedFiles)
			.Where(file =>
				Path.GetDirectoryName(file) is { } directory
				&& directories.Any(guides => PathsEqual(directory, guides))
			);
	}

	private static bool PathsEqual(string first, string second)
	{
		return string.Equals(
			Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)),
			Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
			StringComparison.OrdinalIgnoreCase
		);
	}

	// Joins the wrapped lines of each paragraph and returns its sentences of at least LongSentenceWords words.
	private static List<string> Sentences(IEnumerable<string> lines)
	{
		List<string> sentences = [];
		StringBuilder paragraph = new();

		foreach ((_, string line) in MarkdownScan.ProseLines(lines.Append(string.Empty)))
		{
			string trimmed = line.Trim();

			if (trimmed.Length == 0 || trimmed[0] is '#' or '|' or '<')
			{
				Flush(paragraph, sentences);
				continue;
			}

			if (ListItem().IsMatch(line))
			{
				Flush(paragraph, sentences);
				trimmed = ListItem().Replace(trimmed, string.Empty, 1);
			}

			paragraph.Append(' ').Append(trimmed);
		}

		return sentences;
	}

	private static void Flush(StringBuilder paragraph, List<string> sentences)
	{
		if (paragraph.Length == 0)
			return;

		string text = LinkTarget().Replace(paragraph.ToString(), "]");

		text = text.Replace("[", string.Empty)
			.Replace("]", string.Empty)
			.Replace("`", string.Empty);

		text = text.Replace("*", string.Empty);

		foreach (string sentence in SentenceEnd().Split(text.Trim()))
		{
			string normalized = string.Join(
				" ",
				sentence.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
			);

			if (normalized.Split(' ').Length >= LongSentenceWords)
				sentences.Add(normalized.ToLowerInvariant());
		}

		paragraph.Clear();
	}
}
