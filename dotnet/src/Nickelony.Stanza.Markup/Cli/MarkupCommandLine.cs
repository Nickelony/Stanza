using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Nickelony.Stanza.Markup.Configuration;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Cli;

/// <summary>The options and paths of a <c>stanza-markup</c> run, read from its arguments, and the usage text.</summary>
internal sealed class MarkupCommandLine
{
	public static readonly string Usage = $"""
		stanza-markup - check or format markup files

		Usage:
		  stanza-markup <command> [options] <path>...

		Commands:
		  format   Apply the configured layout and write the files back.
		  check    Report files that need formatting without writing. Exits with 1 when there are any.

		Paths:
		  A file, a directory that is scanned recursively, or a glob such as "src/**/*.xml".

		Options:
		  --check                With format, report what would change, as check does.
		  --profile <name>       Use this profile for named files and glob matches. In a directory
		                         scan, take only its extensions. Each file can override the scope.
		  --exclude <glob>       Skip the files the glob matches, judged by their path from the working
		                         directory. May be repeated.
		  --format <name>        With check or format --check, print one line per file (human, the
		                         default) or one line per finding (msbuild).
		  --exclude-diagnostics <ids>
		                         Skip fixes for these comma-separated IDs. May be repeated.
		  --diagnostics <ids>    Write or report only fixes for these comma-separated IDs.
		                         May be repeated.
		  --strict               Treat warnings about files, paths and configuration as errors.
		  -h, --help             Show this help.
		  --version              Show the tool version.
		  --                     Read every later argument as a path or a command.

		Profiles: {MarkupProfiles.Summary}

		Each file takes its keys from the .editorconfig files that apply to it.

		Options in full: https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-command-reference.md
		Keys:            https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-configuration.md
		""";

	public MarkupCommand Command { get; private init; }
	public MarkupReportFormat ReportFormat { get; private init; }

	public bool Help { get; private init; }
	public bool Version { get; private init; }
	public bool Strict { get; private init; }

	public string? Profile { get; private init; }

	public ImmutableArray<string> Paths { get; private init; } = [];
	public ImmutableArray<string> Excludes { get; private init; } = [];

	/// <summary>The IDs whose fixes the run never writes.</summary>
	public ImmutableArray<string> ExcludedRules { get; private init; } = [];

	/// <summary>The IDs whose fixes the run alone writes, or an empty list when it lists none.</summary>
	public ImmutableArray<string> OnlyRules { get; private init; } = [];

	/// <summary>Reads the arguments, and gives the error of the first one that cannot be read.</summary>
	public static bool TryParse(string[] args, [NotNullWhen(true)] out MarkupCommandLine? commandLine, [NotNullWhen(false)] out string? error)
	{
		ArgumentReader reader = new();

		if (!reader.TryReadAll(args, out error))
		{
			commandLine = null;
			return false;
		}

		return reader.TryBuild(out commandLine, out error);
	}

	private static bool TryParseFormat(string value, out MarkupReportFormat format)
	{
		if (string.Equals(value, "human", StringComparison.OrdinalIgnoreCase))
		{
			format = MarkupReportFormat.Human;
			return true;
		}

		if (string.Equals(value, "msbuild", StringComparison.OrdinalIgnoreCase))
		{
			format = MarkupReportFormat.MsBuild;
			return true;
		}

		format = MarkupReportFormat.Human;
		return false;
	}

	private static bool TryParseCommand(string argument, out MarkupCommand command)
	{
		if (string.Equals(argument, "format", StringComparison.OrdinalIgnoreCase))
		{
			command = MarkupCommand.Format;
			return true;
		}

		if (string.Equals(argument, "check", StringComparison.OrdinalIgnoreCase))
		{
			command = MarkupCommand.Check;
			return true;
		}

		command = MarkupCommand.Format;
		return false;
	}

	/// <summary>Holds what the arguments read so far set, until the last one is read.</summary>
	private sealed class ArgumentReader : ToolArgumentReader
	{
		private static readonly string[] s_valueOptions = ["--profile", "--exclude", "--format", "--exclude-diagnostics", "--diagnostics"];

		/// <summary>The value options a line may repeat; every other one is refused a second time.</summary>
		private static readonly string[] s_repeatableOptions = ["--exclude", "--exclude-diagnostics", "--diagnostics"];

		protected override IReadOnlyCollection<string> ValueOptions => s_valueOptions;
		protected override IReadOnlyCollection<string> RepeatableOptions => s_repeatableOptions;

		private readonly ImmutableArray<string>.Builder _paths = ImmutableArray.CreateBuilder<string>();
		private readonly ImmutableArray<string>.Builder _excludes = ImmutableArray.CreateBuilder<string>();
		private readonly ImmutableArray<string>.Builder _excludedRules = ImmutableArray.CreateBuilder<string>();
		private readonly ImmutableArray<string>.Builder _onlyRules = ImmutableArray.CreateBuilder<string>();

		private MarkupCommand? _command;
		private MarkupReportFormat _format = MarkupReportFormat.Human;

		private string? _profile;

		private bool _strict;
		private bool _check;

		public bool TryBuild([NotNullWhen(true)] out MarkupCommandLine? commandLine, [NotNullWhen(false)] out string? error)
		{
			error = Help || Version ? null : FindCommandError();

			if (error is not null)
			{
				commandLine = null;
				return false;
			}

			commandLine = new MarkupCommandLine
			{
				Command = _check ? MarkupCommand.Check : _command ?? MarkupCommand.Format,
				Help = Help,
				Version = Version,
				Strict = _strict,
				ReportFormat = _format,
				Profile = _profile,
				Paths = _paths.ToImmutable(),
				Excludes = _excludes.ToImmutable(),
				ExcludedRules = _excludedRules.ToImmutable(),
				OnlyRules = _onlyRules.ToImmutable(),
			};

			return true;
		}

		/// <summary>
		/// The first command word is the command; any other positional, a later command word too, is a path.
		/// </summary>
		protected override bool TryAcceptPositional(string argument, [NotNullWhen(false)] out string? error)
		{
			if (_command is null && TryParseCommand(argument, out MarkupCommand parsed))
				_command = parsed;
			else
				_paths.Add(argument);

			error = null;
			return true;
		}

		protected override bool TryAcceptToolFlag(string option)
		{
			switch (option)
			{
				case "--strict":
					_strict = true;
					return true;

				case "--check":
					_check = true;
					return true;

				default:
					return false;
			}
		}

		protected override bool TryAcceptValue(string option, string value, [NotNullWhen(false)] out string? error)
		{
			error = null;

			switch (option)
			{
				case "--format":
					if (TryParseFormat(value, out _format))
						return true;

					error = $"unknown report format '{value}'. Known formats: human, msbuild.";
					return false;

				case "--profile":
					_profile = value;
					return true;

				case "--exclude":
					_excludes.Add(value);
					return true;

				case "--exclude-diagnostics":
					return TryAddRules(option, value, rules: _excludedRules, out error);

				case "--diagnostics":
					return TryAddRules(option, value, rules: _onlyRules, out error);

				default:
					throw BuildUnreadValueOption(option);
			}
		}

		/// <summary>
		/// Reads a list of IDs split at commas, and refuses a word that is no ID, such as one with a space.
		/// </summary>
		private static bool TryAddRules(string option, string value, ImmutableArray<string>.Builder rules, [NotNullWhen(false)] out string? error)
		{
			string[] words = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

			if (words.Length == 0)
			{
				error = $"the {option} option needs at least one diagnostic ID.";
				return false;
			}

			if (OptionList.FindInvalidId(words) is { } word)
			{
				error = $"the {option} option lists '{word}', which is not a diagnostic ID such as ZA2001.";
				return false;
			}

			rules.AddRange(words);

			error = null;
			return true;
		}

		/// <summary>
		/// Weighs the command and the options it cannot carry before the paths,
		/// so <c>format --format msbuild</c> reports the option, not the missing path.
		/// </summary>
		private string? FindCommandError()
		{
			// Without a command every positional was read as a path, and the first is named, as it is most often a mistyped command.
			if (_command is null)
			{
				string given = _paths.Count > 0 ? $", and '{_paths[0]}' is not one" : string.Empty;
				return $"a command is required, either 'format' or 'check'{given}.";
			}

			if (_check && _command != MarkupCommand.Format)
				return "the --check option only applies to 'format'.";

			if (_format == MarkupReportFormat.MsBuild && _command != MarkupCommand.Check && !_check)
				return "the --format msbuild option only applies to 'check' or 'format --check'.";

			return _paths.Count == 0 ? "at least one path is required." : null;
		}
	}
}
