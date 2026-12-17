using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Runs each page example through its rule and compares it with the page's text.</summary>
[TestClass]
[TestCategory("Repository")]
public sealed class RulePageExampleGuardTests
{
	private const string Fence = "```csharp";
	private const string BeforeMarker = "// Before";
	private const string AfterMarker = "// After";
	private const string UnchangedMarker = "// Unchanged";
	private const string SilentNote = "the rule did not fire.";

	// An example is a fragment, so it is tried as written and then inside a class and inside a method.
	// The context members give the call rules a method to bind the arguments to.
	private static readonly (string Name, Func<string, string, string> Wrap)[] s_wrappers =
	[
		("as written", (snippet, _) => snippet + "\n"),
		("class members", (snippet, context) => $"class C\n{{\n{context}{Indent(snippet)}\n}}\n"),

		(
			"method statements",

			(snippet, context) =>
				$"class C\n{{\n{context}\tvoid M()\n\t{{\n{Indent(Indent(snippet))}\n\t}}\n}}\n"
		),
	];

	// The members a call rule binds against, keyed by rule id.
	private static readonly Dictionary<string, string> s_context = new(StringComparer.Ordinal)
	{
		["ZA0501"] = "\tstatic void Draw(int width, int height, bool smooth, string path) { }\n\n",

		["ZA0503"] =
			"\tstatic void Draw(int width, int height, bool smooth, string path) { }\n\n"
			+ "\tint width;\n\tint height;\n\tstring path;\n\n",

		["ZA0502"] =
			"\tstatic void Save(string path, bool overwrite, object backup) { }\n\n"
			+ "\tstring path;\n\n",

		// The split reads the symbol each assignment writes, so the option page needs fields, properties and an array to bind.
		["ZA0009"] =
			"\tint _count;\n\tstring _name;\n\tstring[] _items = new string[2];\n\n"
			+ "\tstring Title { get; set; }\n\n\tint Size { get; set; }\n\n",

		// The subscription rule reads the symbol of the event, so the example needs one to bind.
		["ZA0008"] =
			"\tevent Action Saved;\n\tevent Action Closed;\n\n"
			+ "\tvoid OnSaved() { }\n\tvoid OnClosed() { }\n\n",
	};

	// A configuration check shows configuration, not source, so no example of it runs through the harness: its tests drive the same keys.
	private static readonly IReadOnlySet<string> s_configurationPages =
		TestRuleSets.ConfigurationChecks;

	// The option pages whose examples are run, with the rule each page's examples show.
	private static readonly Dictionary<string, string> s_optionPages = new(StringComparer.Ordinal)
	{
		["stanza_markup_max_blank_lines"] = "ZA2006",
		["stanza_max_blank_lines"] = "ZA0051",
		["stanza_max_ternary_operators"] = "ZA1007",
		["stanza_max_logical_operators"] = "ZA1005",
		["stanza_max_nesting_depth"] = "ZA1004",
		["stanza_max_member_statements"] = "ZA1002",
		["stanza_max_parameters"] = "ZA1003",
		["stanza_max_else_if_branches"] = "ZA1006",
		["stanza_doc_langwords"] = "ZA0912",
		["stanza_doc_lowercase_words"] = "ZA0910",
		["stanza_comment_banner_min_run"] = "ZA0951",
		["stanza_max_line_length"] = "ZA0302",
		["stanza_max_loose_run_size"] = "ZA0052",
		["stanza_min_lines_to_name_endif"] = "ZA0406",
		["stanza_named_argument_min_arguments"] = "ZA0501",
		["stanza_named_argument_literals"] = "ZA0502",
		["stanza_assignment_targets"] = "ZA0009",
		["stanza_declaration_shapes"] = "ZA0002",
		["stanza_declaration_typing"] = "ZA0002",
		["stanza_local_function_modifiers"] = "ZA0011",
		["stanza_receiver_roots"] = "ZA0055",
		["stanza_receiver_comparison"] = "ZA0010",
		["stanza_region_padding"] = "ZA0401",
		["stanza_conditional_block_padding"] = "ZA0402",
		["stanza_suppression_block_padding"] = "ZA0403",
		["stanza_return_gaps"] = "ZA0013",
		["stanza_base_call_gaps"] = "ZA0014",
		["stanza_commented_sibling_scope"] = "ZA0016",
	};

	// An option an example needs beyond the defaults, keyed by its page and a part of its marker.
	private static readonly (
		string Page,
		string Marker,
		IReadOnlyDictionary<string, string> Options
	)[] s_options =
	[
		(
			"ZA0010",
			string.Empty,

			new Dictionary<string, string>
			{
				["stanza_receiver_roots"] = "item",
				["stanza_receiver_comparison"] = "path",
			}
		),

		(
			"ZA0064",
			string.Empty,
			new Dictionary<string, string> { ["stanza_receiver_roots"] = "db" }
		),

		(
			"stanza_receiver_comparison",
			"with path",

			new Dictionary<string, string>
			{
				["stanza_receiver_roots"] = "item",
				["stanza_receiver_comparison"] = "path",
			}
		),

		(
			"stanza_receiver_comparison",
			"with root",

			new Dictionary<string, string>
			{
				["stanza_receiver_roots"] = "item",
				["stanza_receiver_comparison"] = "root",
			}
		),

		// The page sets the width to 60, because its member fits at the default.
		(
			"ZA0305",
			string.Empty,
			new Dictionary<string, string> { ["stanza_max_line_length"] = "60" }
		),

		(
			"stanza_max_blank_lines",
			"at a cap of 2",
			new Dictionary<string, string> { ["stanza_max_blank_lines"] = "2" }
		),

		(
			"stanza_max_line_length",
			"at a width of 40",
			new Dictionary<string, string> { ["stanza_max_line_length"] = "40" }
		),

		(
			"stanza_max_loose_run_size",
			"at a limit of 2",
			new Dictionary<string, string> { ["stanza_max_loose_run_size"] = "2" }
		),

		(
			"stanza_min_lines_to_name_endif",
			"at a threshold of 0",
			new Dictionary<string, string> { ["stanza_min_lines_to_name_endif"] = "0" }
		),

		(
			"stanza_max_ternary_operators",
			"at a limit of 1",
			new Dictionary<string, string> { ["stanza_max_ternary_operators"] = "1" }
		),

		(
			"stanza_max_logical_operators",
			"at a limit of 1",
			new Dictionary<string, string> { ["stanza_max_logical_operators"] = "1" }
		),

		// The page sets the limit to 5, because a member of more than 40 statements is too long to show.
		(
			"ZA1002",
			string.Empty,
			new Dictionary<string, string> { ["stanza_max_member_statements"] = "5" }
		),

		// The page sets the width to 60, because a line past the default is too wide to show.
		(
			"ZA1001",
			string.Empty,
			new Dictionary<string, string> { ["stanza_max_line_length"] = "60" }
		),

		(
			"stanza_max_nesting_depth",
			"at a limit of 1",
			new Dictionary<string, string> { ["stanza_max_nesting_depth"] = "1" }
		),

		(
			"stanza_max_member_statements",
			"at a limit of 3",
			new Dictionary<string, string> { ["stanza_max_member_statements"] = "3" }
		),

		(
			"stanza_max_parameters",
			"at a limit of 2",
			new Dictionary<string, string> { ["stanza_max_parameters"] = "2" }
		),

		(
			"stanza_max_else_if_branches",
			"at a limit of 1",
			new Dictionary<string, string> { ["stanza_max_else_if_branches"] = "1" }
		),

		(
			"stanza_named_argument_literals",
			"with bool",
			new Dictionary<string, string> { ["stanza_named_argument_literals"] = "bool" }
		),

		(
			"stanza_declaration_shapes",
			"with split",
			new Dictionary<string, string> { ["stanza_declaration_shapes"] = "split" }
		),

		(
			"stanza_declaration_typing",
			"with merge",
			new Dictionary<string, string> { ["stanza_declaration_typing"] = "merge" }
		),

		(
			"stanza_local_function_modifiers",
			"with split",
			new Dictionary<string, string> { ["stanza_local_function_modifiers"] = "split" }
		),

		(
			"stanza_receiver_roots",
			string.Empty,
			new Dictionary<string, string> { ["stanza_receiver_roots"] = "db" }
		),

		(
			"stanza_region_padding",
			"with tight",
			new Dictionary<string, string> { ["stanza_region_padding"] = "tight" }
		),

		(
			"stanza_conditional_block_padding",
			"with padded",
			new Dictionary<string, string> { ["stanza_conditional_block_padding"] = "padded" }
		),

		(
			"stanza_suppression_block_padding",
			"with padded",
			new Dictionary<string, string> { ["stanza_suppression_block_padding"] = "padded" }
		),

		// The template is the header the page shows, with `\\n` for the line break the configuration cannot hold.
		(
			"ZA0022",
			"with a template",

			new Dictionary<string, string>
			{
				["file_header_template"] = "Copyright (c) Acme.\\nLicensed under the MIT license.",
			}
		),

		(
			"stanza_return_gaps",
			"with multiline_or_unrelated",
			new Dictionary<string, string> { ["stanza_return_gaps"] = "multiline_or_unrelated" }
		),

		(
			"stanza_return_gaps",
			"with unrelated",
			new Dictionary<string, string> { ["stanza_return_gaps"] = "unrelated" }
		),

		(
			"stanza_base_call_gaps",
			"with opening",
			new Dictionary<string, string> { ["stanza_base_call_gaps"] = "opening" }
		),

		(
			"stanza_commented_sibling_scope",
			"with blocks",
			new Dictionary<string, string> { ["stanza_commented_sibling_scope"] = "blocks" }
		),

		(
			"ZA0404",
			"with tight regions",
			new Dictionary<string, string> { ["stanza_region_padding"] = "tight" }
		),

		(
			"stanza_assignment_targets",
			"with split",
			new Dictionary<string, string> { ["stanza_assignment_targets"] = "split" }
		),

		(
			"ZA0912",
			"with true and false listed",
			new Dictionary<string, string> { ["stanza_doc_langwords"] = "null, true, false" }
		),

		(
			"stanza_doc_langwords",
			"with null and true listed",
			new Dictionary<string, string> { ["stanza_doc_langwords"] = "null, true" }
		),

		(
			"stanza_doc_lowercase_words",
			"with npm listed",
			new Dictionary<string, string> { ["stanza_doc_lowercase_words"] = "npm" }
		),
	];

	// The other rules whose output an example shows, keyed by its page and a part of its marker.
	private static readonly (string Page, string Marker, string[] Rules)[] s_alsoRun =
	[
		("stanza_receiver_roots", string.Empty, ["ZA0004", "ZA0006"]),

		// ZA0002 writes the gap above the first property, and ZA0017 the one above the method.
		("ZA0017", string.Empty, ["ZA0002"]),

		// ZA0002 would pair the declaration that the comment splits off with the call below it,
		// and ZA0133 leaves the gap above the commented initializer member to this rule.
		("ZA0016", string.Empty, ["ZA0002", "ZA0133"]),

		// ZA0133 leaves the commented initializer member to ZA0016 under `all` and keeps it tight under `blocks`.
		("stanza_commented_sibling_scope", string.Empty, ["ZA0133"]),
		("ZA0305", "with ZA0307 enabled", ["ZA0307"]),

		// ZA0003 reads the width and the height apart from the name, which the examples show.
		("ZA0055", string.Empty, ["ZA0003"]),
		("ZA0056", "with ZA0002 enabled", ["ZA0002"]),
		("ZA0306", "with ZA0305 enabled", ["ZA0305"]),
		("ZA0601", "with ZA0001 enabled", ["ZA0001"]),
	];

	public static IEnumerable<object[]> AfterExamples { get; } =
	[
		.. ReadAll()
			.Where(example => example.After is not null && !IsReportOnly(example))
			.Select(example => new object[] { example.Name, example }),
	];

	// A report-only rule has no fix, so its After block is a rewrite by hand that the rule leaves quiet.
	public static IEnumerable<object[]> ReportOnlyExamples { get; } =
	[
		.. ReadAll()
			.Where(example => example.After is not null && IsReportOnly(example))
			.Select(example => new object[] { example.Name, example }),
	];

	public static IEnumerable<object[]> UnchangedExamples { get; } =
	[
		.. ReadAll()
			.Where(example => example.After is null)
			.Select(example => new object[] { example.Name, example }),
	];

	[TestMethod]
	[DynamicData(
		nameof(AfterExamples),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheExampleFixesToItsAfterBlock(string name, Example example)
	{
		string after = example.After!;

		Assert.AreNotEqual(
			example.Before,
			after,
			$"{name}: the Before and After blocks are the same."
		);

		List<string> outcomes = [];
		string? match = null;

		foreach ((string wrapperName, Func<string, string, string> wrap) in s_wrappers)
		{
			(string? fixedText, string note) = await TryAsync(
				example,
				wrap(example.Before, example.Context)
			);

			if (fixedText == wrap(after, example.Context))
			{
				match = wrapperName;
				break;
			}

			outcomes.Add($"[{wrapperName}] {note}");
		}

		Assert.IsNotNull(
			match,
			$"{name}: no wrapper turns Before into After. {string.Join(" ", outcomes)}"
		);
	}

	[TestMethod]
	[DynamicData(
		nameof(ReportOnlyExamples),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	[CrossCutting]
	public async Task TheReportOnlyExampleIsReportedAndItsAfterBlockIsNot(
		string name,
		Example example
	)
	{
		List<string> outcomes = [];

		foreach ((string wrapperName, Func<string, string, string> wrap) in s_wrappers)
		{
			(string? reported, string note) = await TryAsync(
				example,
				wrap(example.Before, example.Context)
			);

			if (reported is null)
			{
				outcomes.Add($"[{wrapperName}] {note}");
				continue;
			}

			// The rule has no fix, so the Before block is left as written and the After block has to pass.
			Assert.AreEqual(wrap(example.Before, example.Context), reported);

			(_, string afterNote) = await TryAsync(example, wrap(example.After!, example.Context));

			Assert.AreEqual(
				SilentNote,
				afterNote,
				$"{name}: the rule does not stay silent on the After block of the page. [{wrapperName}]"
			);

			return;
		}

		Assert.Fail(
			$"{name}: no wrapper makes the rule report the Before block. {string.Join(" ", outcomes)}"
		);
	}

	[TestMethod]
	[DynamicData(
		nameof(UnchangedExamples),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	[CrossCutting]
	public async Task TheUnchangedExampleIsLeftAsWritten(string name, Example example)
	{
		List<string> reported = [];
		int silent = 0;

		// A wrapper that cannot bind the example proves nothing, so the rule has to stay silent in every wrapper that can.
		foreach ((string wrapperName, Func<string, string, string> wrap) in s_wrappers)
		{
			(string? fixedText, string note) = await TryAsync(
				example,
				wrap(example.Before, example.Context)
			);

			if (fixedText is not null)
				reported.Add($"[{wrapperName}] {note}");
			else if (note == SilentNote)
				silent++;
		}

		Assert.IsEmpty(
			reported,
			$"{name}: the rule reports the example the page shows unchanged. {string.Join(" ", reported)}"
		);

		Assert.IsGreaterThan(0, silent, $"{name}: no wrapper ran the rule over the example.");
	}

	// Returns the fixed text only when the page's own rule reported, so a rule that stays silent fails.
	private static async Task<(string? FixedText, string Note)> TryAsync(
		Example example,
		string source
	)
	{
		string[] ruleIds = [example.Rule, .. example.AlsoRun];

		try
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions([
					.. RoslynTestHarness.AllAnalyzers.Where(analyzer =>
						analyzer.SupportedDiagnostics.Any(descriptor =>
							ruleIds.Contains(descriptor.Id)
						)
					),
				])
				{
					AnalyzerConfigOptions = example.Options,

					DiagnosticOptions = ruleIds.ToDictionary(
						id => id,
						_ => ReportDiagnostic.Warn,
						StringComparer.Ordinal
					),

					RequireCompiles = false,
				}
			);

			return result.Diagnostics.Any(diagnostic => diagnostic.Id == example.Rule)
				? (result.FixedText, $"fixed to {RoslynTestHarness.Describe(result.FixedText)}")
				: (null, SilentNote);
		}
		catch (AssertFailedException exception) when (exception is not AnalyzerCrashException)
		{
			// A wrapper that parses badly can fail to settle; the next wrapper may still fit.
			// An analyzer crash is a defect whatever the wrapper, so it fails the row.
			return (null, exception.Message.Split('\n')[0]);
		}
	}

	private static bool IsReportOnly(Example example) =>
		TestRuleSets.ReportOnly.Contains(example.Rule);

	private static List<Example> ReadAll()
	{
		List<Example> examples = [];

		foreach (string path in RepositoryPaths.RulePages("ZA*.md"))
		{
			string page = Path.GetFileName(path)[..6];

			if (s_configurationPages.Contains(page))
				continue;

			examples.AddRange(ReadPage(path, page, rule: page));
		}

		foreach ((string page, string rule) in s_optionPages)
		{
			examples.AddRange(
				ReadPage(Path.Combine(RepositoryPaths.OptionPages, $"{page}.md"), page, rule)
			);
		}

		return examples;
	}

	private static List<Example> ReadPage(string path, string page, string rule)
	{
		string[] lines = File.ReadAllText(path)
			.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Split('\n');

		List<Example> examples = [];
		int start = 0;

		while (true)
		{
			int open = Array.FindIndex(lines, start, line => line == Fence);

			if (open < 0)
				break;

			int close = Array.FindIndex(
				lines,
				open + 1,
				line => line.StartsWith("```", StringComparison.Ordinal)
			);

			examples.AddRange(ReadBlock(lines[(open + 1)..close], page, rule));
			start = close + 1;
		}

		Assert.IsNotEmpty(examples, $"{page}: the page has no example the harness can run.");

		// A page with one example keeps its own name, and a page with several numbers them.
		return
		[
			.. examples.Select(
				(example, index) =>
					example with
					{
						Name = examples.Count == 1 ? page : $"{page} example {index + 1}",
					}
			),
		];
	}

	// Each example is the text under a Before marker and one After marker, or the text under an Unchanged marker.
	private static IEnumerable<Example> ReadBlock(string[] block, string page, string rule)
	{
		int[] markers =
		[
			.. Enumerable.Range(0, block.Length).Where(index => IsMarker(block[index])),
		];

		string? before = null;

		for (int position = 0; position < markers.Length; position++)
		{
			int end = position + 1 < markers.Length ? markers[position + 1] : block.Length;

			string marker = block[markers[position]];
			string text = Join(block[(markers[position] + 1)..end]);

			if (marker.StartsWith(BeforeMarker, StringComparison.Ordinal))
				before = text;
			else if (marker.StartsWith(UnchangedMarker, StringComparison.Ordinal))
				yield return Create(page, rule, marker, before: text, after: null);
			else if (before is not null)
				yield return Create(page, rule, marker, before, after: text);
		}
	}

	private static bool IsMarker(string line)
	{
		return line.StartsWith(BeforeMarker, StringComparison.Ordinal)
			|| line.StartsWith(AfterMarker, StringComparison.Ordinal)
			|| line.StartsWith(UnchangedMarker, StringComparison.Ordinal);
	}

	private static Example Create(
		string page,
		string rule,
		string marker,
		string before,
		string? after
	)
	{
		string[] alsoRun =
		[
			.. s_alsoRun
				.Where(entry =>
					entry.Page == page && marker.Contains(entry.Marker, StringComparison.Ordinal)
				)
				.SelectMany(entry => entry.Rules),
		];

		IReadOnlyDictionary<string, string>? options = s_options
			.Where(entry =>
				entry.Page == page && marker.Contains(entry.Marker, StringComparison.Ordinal)
			)
			.Select(entry => entry.Options)
			.FirstOrDefault();

		return new Example(
			Name: page,
			Rule: rule,
			Before: before,
			After: after,
			AlsoRun: alsoRun,
			Options: options,
			Context: s_context.GetValueOrDefault(rule, string.Empty)
		);
	}

	private static string Join(IEnumerable<string> lines) => string.Join("\n", lines).Trim('\n');

	private static string Indent(string snippet)
	{
		return string.Join(
			"\n",
			snippet.Split('\n').Select(line => line.Length == 0 ? line : "\t" + line)
		);
	}

	/// <summary>One example of a page: its text before and after, and how to run it.</summary>
	public sealed record Example(
		string Name,
		string Rule,
		string Before,
		string? After,
		string[] AlsoRun,
		IReadOnlyDictionary<string, string>? Options,
		string Context
	);
}
