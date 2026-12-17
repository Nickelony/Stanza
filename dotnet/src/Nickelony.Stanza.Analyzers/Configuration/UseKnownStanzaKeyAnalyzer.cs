using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Analyzers.Configuration;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class UseKnownStanzaKeyAnalyzer() : StanzaAnalyzer(DiagnosticDescriptors.UseKnownStanzaKey)
{
	protected override void AddActions(AnalysisContext context)
	{
		context.RegisterCompilationStartAction(start =>
			new ConfigurationReports(Descriptor).AddActions(start, find: FindUnknownKeys, build: BuildReport, includeGlobalKeys: true)
		);
	}

	private Diagnostic BuildReport(string key, string _, Location location)
	{
		string? nearest = OptionKeySuggestions.FindNearest(key);
		string suggestion = nearest is null ? string.Empty : $"; the nearest known key is '{nearest}'";

		return Diagnostic.Create(Descriptor, location, key, suggestion);
	}

	/// <summary>Lists each <c>stanza_</c> key of the options that no reader names, in lower case.</summary>
	private static IEnumerable<(string Key, string Value)> FindUnknownKeys(AnalyzerConfigOptions options)
	{
		IEnumerable<string> keys;

		try
		{
			keys = [.. options.Keys];
		}
		catch (NotImplementedException)
		{
			// A host whose options cannot list their keys leaves the rule nothing to judge.
			return [];
		}

		return keys.Select(key => key.ToLowerInvariant())
			.Where(key => key.StartsWith(OptionKeys.StanzaPrefix, StringComparison.Ordinal) && !OptionKeys.Known.Contains(key))
			.Select(key => (key, string.Empty));
	}
}
