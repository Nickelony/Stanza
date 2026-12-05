using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Tests.Shared;

internal static class RepositoryPaths
{
	private const string SolutionFile = "Nickelony.Stanza.slnx";

	// The root is the directory above the one that holds the solution, because the guards read the files of every product.
	// A missing root fails rather than skipping the guards.
	internal static string Root()
	{
		string? root = null;
		DirectoryInfo? directory = new(AppContext.BaseDirectory);

		while (root is null && directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "dotnet", SolutionFile)))
				root = directory.FullName;
			else
				directory = directory.Parent;
		}

		if (root is null)
		{
			Assert.Fail(
				$"The repository root could not be found above '{AppContext.BaseDirectory}', so the "
					+ "repository guards cannot run and this build proves nothing about them. The full "
					+ "repository checkout is needed; a copied or trimmed test output cannot stand in."
			);
		}

		return root!;
	}

	internal static string Below(params string[] segments) => Path.Combine([Root(), .. segments]);

	// The page of a markup rule, ZA20xx, is under docs/markup/rules, and the page of every other rule under docs/csharp/rules.
	internal static string CSharpRulePages => Below("docs", "csharp", "rules");
	internal static string MarkupRulePages => Below("docs", "markup", "rules");
	internal static string OptionPages => Below("docs", "csharp", "options");
	internal static string[] RulePageDirectories => [CSharpRulePages, MarkupRulePages];

	internal static string RulePage(string fileName) =>
		Path.Combine(IsMarkupRulePage(fileName) ? MarkupRulePages : CSharpRulePages, fileName);

	internal static string[] RulePages(string pattern) =>
		[.. RulePageDirectories.SelectMany(directory => Directory.GetFiles(directory, pattern))];

	internal static bool IsMarkupRulePage(string fileName) =>
		fileName.StartsWith("ZA20", StringComparison.Ordinal);
}
