using System;
using System.Collections.Generic;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.DocComments;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Notices;
using Nickelony.Stanza.Markup.Paths;

namespace Nickelony.Stanza.Markup.Configuration;

/// <summary>Resolves the <c>.editorconfig</c> settings of a file into its profile, rules and options.</summary>
internal sealed class MarkupConfiguration(
	MarkupPaths paths,
	MarkupNotices notices,
	MarkupRuleSet excludedFixes = default,
	MarkupRuleSet? onlyFixes = null
)
{
	private readonly EditorConfigReader _reader = new(paths, notices);

	/// <summary>
	/// The collector asks about one file at a time, so only its values need to survive between calls.
	/// </summary>
	private (string Path, IReadOnlyDictionary<string, string> Values)? _current;

	public bool IsEnabled(string path)
	{
		// Only an explicit `false` takes the file out of the run;
		// a value that is neither `true` nor `false` keeps it in, and the reader warns.
		return !GetValues(path).TryGetValue(OptionKeys.MarkupEnabled, out string? value) || OptionValues.Boolean.Find(value) is not false;
	}

	/// <summary>The forced profile wins over the profile key, which wins over the extension map.</summary>
	public MarkupProfile? FindProfile(string path, MarkupProfile? forced) => forced ?? FindProfileFromKey(path) ?? MarkupProfiles.FindByPath(path);

	public MarkupOptions GetOptions(string path, MarkupProfile profile)
	{
		IReadOnlyDictionary<string, string> values = GetValues(path);

		MarkupOptions options = MarkupOptionReader.ReadOptions(read: key => FindValue(values, key), fallbackPolicy: profile.Policy);

		return options with
		{
			Rules = ReadRules(values, ReadReprint(values) is DocReprint.Cleanup),
			DisabledRules = ReadDisabledRules(values),
			ExcludedFixes = excludedFixes,
			OnlyFixes = onlyFixes,
		};
	}

	public DocLayoutOptions? ResolveReprintLayout(string path)
	{
		IReadOnlyDictionary<string, string> values = GetValues(path);

		if (ReadReprint(values) is DocReprint.Off)
			return null;

		return MarkupOptionReader.ResolveDocLayout(key => FindValue(values, key));
	}

	private static DocReprint ReadReprint(IReadOnlyDictionary<string, string> values) =>
		OptionValues.MarkupDocReprint.Read(FindValue(values, OptionKeys.MarkupDocReprint), DocReprint.Off);

	public static string? FindSeverity(IReadOnlyDictionary<string, string> values, string id) =>
		FindValue(values, OptionKeys.SeverityPrefix + id.ToLowerInvariant() + OptionKeys.SeveritySuffix);

	private static string? FindValue(IReadOnlyDictionary<string, string> values, string key) =>
		values.TryGetValue(key, out string? value) ? value : null;

	private MarkupProfile? FindProfileFromKey(string path) =>
		GetValues(path).TryGetValue(OptionKeys.MarkupProfile, out string? name) && name.Length > 0 ? MarkupProfiles.FindByName(name) : null;

	/// <summary>The rules the severity lines enable, and the <c>stanza</c> clean-ups under <c>cleanup</c>.</summary>
	/// <remarks>
	/// A clean-up applies as at the <c>stanza</c> level, and an enabled <c>ZA0907</c> replaces <c>ZA0908</c>.
	/// </remarks>
	private static MarkupRuleSet ReadRules(IReadOnlyDictionary<string, string> values, bool withCleanups)
	{
		List<string> ids = ReadRuleIds(values, IsEnablingSeverity);

		if (!withCleanups)
			return MarkupRuleSet.From(ids);

		foreach (DocCleanupEntry cleanup in DocCleanupTable.Entries)
		{
			bool spacedSlash =
				cleanup.Id == MarkupDiagnostics.KeepSlashOfSelfClosingTagTightId && ids.Contains(MarkupDiagnostics.SeparateSlashOfSelfClosingTagId);

			if (!ids.Contains(cleanup.Id) && !spacedSlash && IsLeftOnByItsLine(values, cleanup))
				ids.Add(cleanup.Id);
		}

		return MarkupRuleSet.From(ids);
	}

	// The Stanza level names each clean-up, so no bulk key reaches one; `default` asks for the shipped state.

	/// <summary>Whether the clean-up's own line leaves it on, as <c>none</c> does not.</summary>
	private static bool IsLeftOnByItsLine(IReadOnlyDictionary<string, string> values, DocCleanupEntry cleanup)
	{
		string? severity = FindSeverity(values, cleanup.Id);

		if (MarkupOptionReader.Names(severity, "default"))
			return cleanup.ShipsOn;

		return !MarkupOptionReader.Names(severity, "none");
	}

	private static MarkupRuleSet ReadDisabledRules(IReadOnlyDictionary<string, string> values) =>
		MarkupRuleSet.From(ReadRuleIds(values, static severity => MarkupOptionReader.Names(severity, "none")));

	private static List<string> ReadRuleIds(IReadOnlyDictionary<string, string> values, Func<string, bool> matches)
	{
		List<string> ids = [];

		foreach (KeyValuePair<string, string> pair in values)
		{
			if (ReadRuleId(pair.Key) is { } id && matches(pair.Value))
				ids.Add(id);
		}

		return ids;
	}

	private static string? ReadRuleId(string key)
	{
		if (
			!key.StartsWith(OptionKeys.SeverityPrefix, StringComparison.Ordinal) || !key.EndsWith(OptionKeys.SeveritySuffix, StringComparison.Ordinal)
		)
		{
			return null;
		}

		// The reader lower-cases a key, so the ID is upper-cased again to read as the rule's own.
		int start = OptionKeys.SeverityPrefix.Length;
		int length = key.Length - start - OptionKeys.SeveritySuffix.Length;

		if (length <= 0)
			return null;

		string id = key.Substring(start, length).ToUpperInvariant();
		return id.StartsWith(MarkupDiagnostics.Prefix, StringComparison.Ordinal) ? id : null;
	}

	private static bool IsEnablingSeverity(string severity)
	{
		return MarkupOptionReader.NamesASeverity(severity)
			&& !MarkupOptionReader.Names(severity, "none")
			&& !MarkupOptionReader.Names(severity, "default");
	}

	public IReadOnlyDictionary<string, string> GetValues(string path)
	{
		if (_current is { } current && current.Path == path)
			return current.Values;

		IReadOnlyDictionary<string, string> values = _reader.GetChain(path).Evaluate(path);
		_current = (path, values);

		return values;
	}
}
