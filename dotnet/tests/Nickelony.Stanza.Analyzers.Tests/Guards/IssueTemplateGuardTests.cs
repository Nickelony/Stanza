using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>
/// Checks the issue forms against the NuGet package IDs and the products outside NuGet.
/// </summary>
[TestClass]
[TestCategory("Repository")]
public sealed class IssueTemplateGuardTests
{
	// The release scripts read only NuGet IDs from package-ids.txt.
	private static readonly string[] s_otherProducts =
	[
		"eslint-plugin-stanza (JavaScript and TypeScript)",
		"stylelint-config-stanza (CSS, SCSS and CSS-in-JS)",
		"nickelony-stanza (Python, stanza-py)",
		"stanza-rs (Rust)",
		"stanza-lua (Lua)",
		"Configurator",
		"Documentation",
	];

	[TestMethod]
	public void EachIssueFormOffersEveryProductExactlyOnce()
	{
		string[] ids =
		[
			.. File.ReadLines(RepositoryPaths.Below(".github", "scripts", "package-ids.txt"))
				.Select(line => line.Trim())
				.Where(line => line.Length > 0),
		];

		foreach (string form in new[] { "bug_report.yml", "feature_request.yml" })
		{
			string path = RepositoryPaths.Below(".github", "ISSUE_TEMPLATE", form);
			string[] options = ReadProductOptions(File.ReadAllLines(path));

			Assert.IsNotEmpty(options, $"{form} has no product dropdown with options.");

			GuardAssert.None(FindProblems(form, options, ids), $"{form} offers the wrong products");
		}
	}

	[TestMethod]
	public void AMissingDoubledOrUnknownProductOptionIsFound()
	{
		string[] ids = ["Nickelony.Stanza.Analyzers", "Nickelony.Stanza.Markup"];

		string[] sound =
		[
			"Nickelony.Stanza.Analyzers",
			"Nickelony.Stanza.Markup (stanza-markup)",
			.. s_otherProducts,
		];

		Assert.IsEmpty(FindProblems("form.yml", sound, ids));

		List<string> problems = FindProblems(
			"form.yml",

			[
				"Nickelony.Stanza.Analyzers",
				"Nickelony.Stanza.Analyzers",
				"Unknown",
				.. s_otherProducts,
			],

			ids
		);

		Assert.HasCount(3, problems);
		Assert.Contains("does not offer Nickelony.Stanza.Analyzers", problems[0]);
		Assert.Contains("does not offer Nickelony.Stanza.Markup", problems[1]);
		Assert.Contains("unknown product 'Unknown'", problems[2]);
	}

	[TestMethod]
	public void AProductOutsideNuGetCannotBeMissingOrDoubled()
	{
		foreach (string product in s_otherProducts)
		{
			string[] missing = [.. s_otherProducts.Where(option => option != product)];
			string[] doubled = [.. s_otherProducts, product];

			Assert.Contains(product, FindProblems("form.yml", missing, []).Single());
			Assert.Contains(product, FindProblems("form.yml", doubled, []).Single());
		}
	}

	[TestMethod]
	public void ASecondDropdownCannotSupplyTheProductOptions()
	{
		string[] lines =
		[
			"  - type: dropdown",
			"    id: product",
			"    attributes:",
			"      label: Product",
			"  - type: dropdown",
			"    id: environment",
			"    attributes:",
			"      options:",
			"        - Browser",
		];

		Assert.IsEmpty(ReadProductOptions(lines));
	}

	[TestMethod]
	public void BlankLinesAndCommentsDoNotHideADuplicateBeforeTheNextField()
	{
		string[] lines =
		[
			"  - type: dropdown",
			"    id: product",
			"    attributes:",
			"      options:",
			"        - Documentation",
			"",
			"        # Another option",
			"        - Documentation",
			"  - type: dropdown",
			"    id: environment",
			"    attributes:",
			"      options:",
			"        - Browser",
		];

		string[] options = ReadProductOptions(lines);

		Assert.HasCount(2, options);
		Assert.AreEqual("Documentation", options[1]);
	}

	private static List<string> FindProblems(string form, string[] options, string[] ids)
	{
		List<string> problems = [];

		foreach (string id in ids)
		{
			if (options.Count(option => IsOptionOf(option, id)) != 1)
			{
				problems.Add(
					$"{form} does not offer {id} exactly once. Add one product option for each ID in package-ids.txt."
				);
			}
		}

		foreach (string product in s_otherProducts)
		{
			if (options.Count(option => option == product) != 1)
				problems.Add($"{form} does not offer {product} exactly once.");
		}

		foreach (string option in options)
		{
			if (
				!s_otherProducts.Contains(option, StringComparer.Ordinal)
				&& !ids.Any(id => IsOptionOf(option, id))
			)
			{
				problems.Add($"{form} offers an unknown product '{option}'.");
			}
		}

		return problems;
	}

	// A tool's option names the command after the ID, as in `Nickelony.Stanza.Markup (stanza-markup)`.
	private static bool IsOptionOf(string option, string id) =>
		option == id || option.StartsWith(id + " (", StringComparison.Ordinal);

	private static string[] ReadProductOptions(string[] lines)
	{
		int product = Array.FindIndex(lines, line => line.Trim() == "id: product");

		if (product < 1 || lines[product - 1].Trim() != "- type: dropdown")
			return [];

		int options = Array.FindIndex(
			lines,
			product,

			line =>
				line.Trim() == "options:"
				|| line.TrimStart().StartsWith("- type:", StringComparison.Ordinal)
		);

		if (options < 0 || lines[options].Trim() != "options:")
			return [];

		int indentation = lines[options].Length - lines[options].TrimStart().Length;
		List<string> found = [];

		for (int index = options + 1; index < lines.Length; index++)
		{
			string line = lines[index].Trim();

			if (line.Length == 0 || line.StartsWith('#'))
				continue;

			if (
				!line.StartsWith("- ", StringComparison.Ordinal)
				|| lines[index].IndexOf('-') < indentation
			)
			{
				break;
			}

			found.Add(line[2..].Trim());
		}

		return [.. found];
	}
}
