using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Nickelony.Stanza.Markup.Core.Options;

namespace Nickelony.Stanza.Analyzers.Configuration;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class UseValidStanzaValueAnalyzer() : StanzaAnalyzer(DiagnosticDescriptors.UseValidStanzaValue)
{
	protected override void AddActions(AnalysisContext context)
	{
		context.RegisterCompilationStartAction(start =>
			new ConfigurationReports(Descriptor).AddActions(start, find: FindBadValues, build: BuildReport, includeGlobalKeys: false)
		);
	}

	private static IEnumerable<(string Key, string Value)> FindBadValues(AnalyzerConfigOptions options)
	{
		foreach (string key in OptionKeys.Known)
		{
			if (StanzaOptions.ReadOptionValue(options, key) is { } value && OptionValueCheck.FindProblem(key, value) is not null)
				yield return (key, value);
		}
	}

	private Diagnostic BuildReport(string key, string value, Location location) =>
		Diagnostic.Create(Descriptor, location, key, OptionValueCheck.ToQuoted(value), OptionValueCheck.FindProblem(key, value));
}
