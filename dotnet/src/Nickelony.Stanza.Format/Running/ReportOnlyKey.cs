using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Running;

/// <summary>Reads <c>stanza_format_report_only</c>, the IDs whose fixes a run never applies.</summary>
/// <remarks>
/// One list per solution, from the sections that name every C# file in the <c>.editorconfig</c> files above it.
/// </remarks>
internal static partial class ReportOnlyKey
{
	private const string EditorConfigName = ".editorconfig";
	private const string WarningPrefix = "warning: ";
	private const string UnsetValue = "unset";

	/// <summary>The keys a run reads: the list, and the options that decide whether CSharpier undoes a rule.</summary>
	private static readonly ImmutableHashSet<string> s_keys = ImmutableHashSet.Create(
		StringComparer.OrdinalIgnoreCase,
		OptionKeys.FormatReportOnly,
		OptionKeys.ConditionalBlockPadding
	);

	private const string SectionHint =
		"stanza-format reads one list for the solution, from the [*] or [*.cs] section of the .editorconfig files at or above its directory.";

	private const string OptionHint =
		"stanza-format reads it to judge a listed rule, from the [*] or [*.cs] section of the .editorconfig files at or above its directory.";

	/// <summary>A section header as Roslyn reads it, which may end in a comment.</summary>
	[GeneratedRegex(@"^\s*\[(?<glob>(?:[^#;]|\\#|\\;)+)\]\s*(?:[#;].*)?$", RegexOptions.CultureInvariant)]
	private static partial Regex SectionHeader();

	/// <summary>A glob of extensions, as <c>*.{cs,vb}</c>, which names every C# file when it lists <c>cs</c>.</summary>
	[GeneratedRegex(@"^\*\.\{(?<extensions>[^{}]*)\}$", RegexOptions.CultureInvariant)]
	private static partial Regex ExtensionList();

	/// <summary>Reads the list that the files at and above the directory set, a nearer file winning.</summary>
	/// <remarks>
	/// A list the run cannot keep ends it. <paramref name="listProjects"/> gives the projects to check, or none.
	/// </remarks>
	public static ImmutableArray<string> Read(
		string solutionDirectory,
		FormatLayout layout,
		TextWriter error,
		Func<ImmutableArray<string>?>? listProjects = null,
		bool reset = false
	)
	{
		List<ParsedFile> files = [];

		for (DirectoryInfo? current = new(solutionDirectory); current is not null; current = current.Parent)
		{
			string path = Path.Combine(current.FullName, EditorConfigName);

			if (!File.Exists(path))
				continue;

			ParsedFile file = Parse(path);
			files.Add(file);

			if (file.IsRoot)
				break;
		}

		if (Resolve(files, OptionKeys.FormatReportOnly, error) is not { } setting)
			return [];

		ImmutableArray<string> ids = ReadIds(setting);

		if (reset && ids.Contains(FormatPlanner.ResetRule))
		{
			throw new FormatRunException(
				$"{setting.Path}({setting.Line}) lists {FormatPlanner.ResetRule} in {OptionKeys.FormatReportOnly}, but --reset applies its fix. "
					+ $"Omit --reset or take {FormatPlanner.ResetRule} off the list."
			);
		}

		// CSharpier would remove the fix the user applies by hand, so the rule would come back on every run.
		if (layout == FormatLayout.CSharpier && FindUndoneRule(ids, files, error) is { } undone)
		{
			throw new FormatRunException(
				$"{setting.Path}({setting.Line}) lists {undone} in {OptionKeys.FormatReportOnly}, but CSharpier removes what that rule adds, "
					+ $"so its fix cannot be left to the user. Take {undone} off the list, or pass '--layout whitespace'."
			);
		}

		if (layout == FormatLayout.CSharpier && listProjects is not null)
			WarnForOptionsBelow(solutionDirectory, ids, read: files, listProjects, error);

		return ids;
	}

	/// <summary>Finds the last setting of a key in a section naming each C# file, or none after <c>unset</c>.</summary>
	/// <remarks>
	/// A setting in another section is skipped, with a warning on <paramref name="error"/>.
	/// </remarks>
	private static Setting? Resolve(List<ParsedFile> files, string key, TextWriter error)
	{
		Setting? setting = null;

		foreach (ParsedFile file in Enumerable.Reverse(files))
		{
			foreach (Setting candidate in file.Settings.Where(candidate => string.Equals(candidate.Key, key, StringComparison.OrdinalIgnoreCase)))
			{
				if (!CoversEveryCSharpFile(candidate.Glob))
				{
					string where = candidate.Glob is null
						? "outside a section"
						: $"in the section [{ToolHost.EscapeNonPrintingCharacters(candidate.Glob)}]";

					string hint = key == OptionKeys.FormatReportOnly ? SectionHint : OptionHint;

					error.WriteLine(
						$"{WarningPrefix}{ToolHost.EscapeNonPrintingCharacters(file.Path)}({candidate.Line}): stanza-format does not read {key} {where}. {hint}"
					);

					continue;
				}

				setting = string.Equals(candidate.Value, UnsetValue, StringComparison.OrdinalIgnoreCase) ? null : candidate;
			}
		}

		return setting;
	}

	/// <summary>
	/// Finds the first rule of the planner's table that the list holds and CSharpier undoes under the options, or none.
	/// </summary>
	private static string? FindUndoneRule(ImmutableArray<string> ids, List<ParsedFile> files, TextWriter error)
	{
		// An option is read without its comment, as the analyzer reads a stanza_ key.
		string? ReadOption(string key) => Resolve(files, key, error)?.Value.Split('#', ';')[0].Trim();

		return FormatPlanner
			.CSharpierUndoneRules.Where(rule => ids.Contains(rule.Id) && rule.IsUndone(ReadOption))
			.Select(static rule => rule.Id)
			.FirstOrDefault();
	}

	/// <summary>Warns for each option in a project's directories that decides a listed rule.</summary>
	/// <remarks>
	/// Only the directories from each project up to the solution directory are read, so the check walks no tree.
	/// </remarks>
	private static void WarnForOptionsBelow(
		string solutionDirectory,
		ImmutableArray<string> ids,
		List<ParsedFile> read,
		Func<ImmutableArray<string>?> listProjects,
		TextWriter error
	)
	{
		string[] keys =
		[
			.. FormatPlanner
				.CSharpierUndoneRules.Where(rule => rule.OptionKey is not null && ids.Contains(rule.Id))
				.Select(static rule => rule.OptionKey!)
				.Distinct(StringComparer.Ordinal),
		];

		if (keys.Length == 0)
			return;

		ImmutableArray<string>? projects;

		// The check only warns, so a solution it cannot list, or a file it cannot read, is no reason to stop the run.
		try
		{
			projects = listProjects();
		}
		catch (FormatRunException exception)
		{
			error.WriteLine(
				$"{WarningPrefix}the projects could not be listed, so their .editorconfig files were not checked: "
					+ ToolHost.EscapeNonPrintingCharacters(exception.Message)
			);

			return;
		}

		if (projects is null)
			return;

		// A file the list was read from is read, so only the others are warned about.
		HashSet<string> readPaths = new(read.Select(static file => file.Path), StringComparer.OrdinalIgnoreCase);

		foreach (ParsedFile file in FindFilesBetween(solutionDirectory, projects.Value, error).Where(file => !readPaths.Contains(file.Path)))
		{
			foreach (Setting setting in file.Settings.Where(setting => keys.Contains(setting.Key, StringComparer.OrdinalIgnoreCase)))
			{
				error.WriteLine(
					$"{WarningPrefix}{ToolHost.EscapeNonPrintingCharacters(file.Path)}({setting.Line}): stanza-format does not read {setting.Key} from this file. {OptionHint}"
				);
			}
		}
	}

	/// <summary>Reads the <c>.editorconfig</c> files from each project directory up to the solution one.</summary>
	/// <remarks>
	/// A root file ends a project's files; a project outside the solution directory has only its own directory read.
	/// </remarks>
	private static IEnumerable<ParsedFile> FindFilesBetween(string solutionDirectory, ImmutableArray<string> projects, TextWriter error)
	{
		string top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(solutionDirectory));
		string prefix = Path.EndsInDirectorySeparator(top) ? top : top + Path.DirectorySeparatorChar;

		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

		foreach (string project in projects)
		{
			string? directory = Path.GetDirectoryName(Path.GetFullPath(project));
			bool inside = directory?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true;

			// A directory already read had its parents read too, so the walk stops there.
			while (directory is not null && !string.Equals(directory, top, StringComparison.OrdinalIgnoreCase) && seen.Add(directory))
			{
				string path = Path.Combine(directory, EditorConfigName);
				ParsedFile? file = File.Exists(path) ? ParseOrWarn(path, error) : null;

				if (file is not null)
					yield return file;

				// As in Roslyn, a root file ends the files that apply to the project.
				directory = inside && file?.IsRoot != true ? Path.GetDirectoryName(directory) : null;
			}
		}
	}

	/// <summary>Splits a list at commas and whitespace, drops repeats, and refuses any word that is no ID.</summary>
	/// <remarks>
	/// An ID is uppercased, since Roslyn compares IDs without case, and <c>none</c> alone lists no ID.
	/// </remarks>
	private static ImmutableArray<string> ReadIds(Setting setting)
	{
		string[] words = [.. OptionList.Read(OptionKeys.FormatReportOnly, setting.Value)];

		if (OptionList.FindInvalidId(words) is { } bad)
		{
			throw new FormatRunException(
				$"{setting.Path}({setting.Line}) sets {OptionKeys.FormatReportOnly} to '{setting.Value}', "
					+ $"which lists '{bad}', not a diagnostic ID such as ZA0206 or CA1822. Separate the IDs with commas."
			);
		}

		return [.. words.Select(static word => word.ToUpperInvariant()).Distinct(StringComparer.Ordinal)];
	}

	private static bool CoversEveryCSharpFile(string? glob)
	{
		if (glob is null)
			return false;

		if (glob is "*" or "**" or "*.cs" or "**.cs")
			return true;

		// A brace list of whole patterns, as {*.cs,*.vb}, names every C# file when one of its patterns does.
		if (glob is ['{', .. string patterns, '}'] && !patterns.Contains('{', StringComparison.Ordinal))
			return patterns.Split(',').Any(static pattern => CoversEveryCSharpFile(pattern));

		return ExtensionList().Match(glob) is { Success: true } list
			&& list.Groups["extensions"].Value.Split(',').Any(static extension => extension == "cs");
	}

	/// <summary>Parses a file, or warns that it cannot be read and returns none.</summary>
	private static ParsedFile? ParseOrWarn(string path, TextWriter error)
	{
		try
		{
			return Parse(path);
		}
		catch (FormatRunException exception)
		{
			error.WriteLine($"{WarningPrefix}{ToolHost.EscapeNonPrintingCharacters(exception.Message)}");
			return null;
		}
	}

	private static ParsedFile Parse(string path)
	{
		string[] lines;

		try
		{
			lines = File.ReadAllLines(path);
		}
		catch (Exception exception) when (FileFailures.IsFileFailure(exception))
		{
			throw new FormatRunException($"{path} could not be read: {exception.Message}", exception);
		}

		List<Setting> settings = [];

		string? glob = null;
		bool isRoot = false;

		for (int index = 0; index < lines.Length; index++)
		{
			string line = lines[index].Trim();

			if (line.Length == 0 || line[0] is '#' or ';')
				continue;

			if (SectionHeader().Match(line) is { Success: true } header)
			{
				glob = header.Groups["glob"].Value;
				continue;
			}

			// A header Roslyn rejects starts no section, so the lines below it stay in the one above.
			if (line[0] == '[')
				continue;

			// Roslyn takes a colon as the separator too.
			int separator = line.IndexOfAny(['=', ':']);

			if (separator < 0)
				continue;

			string key = line[..separator].Trim();
			string value = line[(separator + 1)..].Trim();

			if (glob is null && string.Equals(key, "root", StringComparison.OrdinalIgnoreCase))
				isRoot = string.Equals(value.Split('#', ';')[0].TrimEnd(), "true", StringComparison.OrdinalIgnoreCase);
			else if (s_keys.Contains(key))
				settings.Add(new Setting(Path: path, Line: index + 1, Glob: glob, Key: key, Value: value));
		}

		return new ParsedFile(path, isRoot, [.. settings]);
	}

	private sealed record ParsedFile(string Path, bool IsRoot, ImmutableArray<Setting> Settings);
	private sealed record Setting(string Path, int Line, string? Glob, string Key, string Value);
}
