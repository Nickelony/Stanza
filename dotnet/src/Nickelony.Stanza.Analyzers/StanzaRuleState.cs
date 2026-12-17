using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers;

/// <summary>
/// Decides whether a rule is off at a place, and which half of a pair owns the gap or construct they share.
/// </summary>
internal static class StanzaRuleState
{
	public static bool IsCheckDisabled(RuleScope scope, AnalyzerConfigOptions options, DiagnosticDescriptor descriptor)
	{
		return ReadConfiguredSeverity(scope, descriptor.Id) is { } configured
			? configured.Severity == ReportDiagnostic.Suppress
			: StanzaOptions.IsDisabledUnlessEnabled(options, descriptor);
	}

	/// <summary>
	/// A rule's own severity beats the bulk keys, and <see cref="ReportDiagnostic.Default"/> keeps its shipped state.
	/// </summary>
	public static bool IsRuleDisabled(RuleScope scope, StanzaOptions options, StanzaRule rule)
	{
		string ruleId = rule.Descriptor.Id;

		// Roslyn lets any key a rule sets for itself block a bulk key, a `default` one included.
		return ReadConfiguredSeverity(scope, ruleId)?.Severity switch
		{
			ReportDiagnostic.Default => !rule.Descriptor.IsEnabledByDefault,
			{ } severity => severity == ReportDiagnostic.Suppress,
			null => options.RulesDisabledUnlessEnabled.Contains(ruleId),
		};
	}

	/// <summary>
	/// The rule's severity from a <c>NoWarn</c>, then the tree, global and compilation options, with the source that
	/// set it.
	/// </summary>
	private static (ReportDiagnostic Severity, SeveritySource Source)? ReadConfiguredSeverity(RuleScope scope, string ruleId)
	{
		CompilationOptions compilationOptions = scope.CompilationOptions;
		bool hasCompilationSeverity = compilationOptions.SpecificDiagnosticOptions.TryGetValue(ruleId, out ReportDiagnostic compilationSeverity);

		// Roslyn reads <NoWarn> before .editorconfig, so a rule it disables stays disabled whatever a file says.
		if (hasCompilationSeverity && compilationSeverity == ReportDiagnostic.Suppress)
			return (ReportDiagnostic.Suppress, SeveritySource.Compilation);

		if (compilationOptions.SyntaxTreeOptionsProvider is { } provider)
		{
			if (
				provider.TryGetDiagnosticValue(
					tree: scope.Tree,
					diagnosticId: ruleId,
					cancellationToken: scope.CancellationToken,
					severity: out ReportDiagnostic treeSeverity
				)
			)
			{
				return (treeSeverity, SeveritySource.Tree);
			}

			if (
				provider.TryGetGlobalDiagnosticValue(
					diagnosticId: ruleId,
					cancellationToken: scope.CancellationToken,
					severity: out ReportDiagnostic globalSeverity
				)
			)
			{
				return (globalSeverity, SeveritySource.Global);
			}
		}

		return hasCompilationSeverity ? (compilationSeverity, SeveritySource.Compilation) : null;
	}

	public static bool IsOffAt(RuleScope scope, StanzaOptions options, StanzaRule rule, int position)
	{
		return IsRuleDisabled(scope, options, rule)
			|| StanzaPragmas.IsSilencedByPragma(
				syntaxTree: scope.Tree,
				ruleId: rule.Descriptor.Id,
				position,
				cancellationToken: scope.CancellationToken
			);
	}

	/// <summary>
	/// The entry of the target the rule defers to, or <see langword="null"/> when the target judges no such container.
	/// </summary>
	public static StanzaRule? FindJudgingDeferral(StanzaRule rule, DiagnosticDescriptor target, SyntaxKind containerKind) =>
		rule.Defers(target) && StanzaRules.Get(target) is { } deferral && deferral.Kinds.Contains(containerKind) ? deferral : null;

	/// <summary>Whether the rule defers to the target and the target is on.</summary>
	public static bool IsDeferralOn(RuleScope scope, StanzaOptions options, StanzaRule rule, DiagnosticDescriptor target) =>
		rule.Defers(target) && !IsRuleDisabled(scope, options, rule: StanzaRules.Get(target));

	/// <summary>Whether the rule defers to the target and the target is on at the position.</summary>
	public static bool IsDeferralOnAt(RuleScope scope, StanzaOptions options, StanzaRule rule, DiagnosticDescriptor target, int position) =>
		rule.Defers(target) && !IsOffAt(scope, options, rule: StanzaRules.Get(target), position);

	/// <summary>
	/// The entry of a target the rule reads, or <see langword="null"/> when the target judges no such container.
	/// </summary>
	public static StanzaRule? FindJudgingReadRule(StanzaRule rule, DiagnosticDescriptor target, SyntaxKind containerKind) =>
		rule.ReadsStateOf(target) && StanzaRules.Get(target) is { } read && read.Kinds.Contains(containerKind) ? read : null;

	/// <summary>Whether the rule reads the target's state and the target is on.</summary>
	public static bool IsReadRuleOn(RuleScope scope, StanzaOptions options, StanzaRule rule, DiagnosticDescriptor target) =>
		rule.ReadsStateOf(target) && !IsRuleDisabled(scope, options, rule: StanzaRules.Get(target));

	/// <summary>Whether the rule reads the target's state and the target is on at the position.</summary>
	public static bool IsReadRuleOnAt(RuleScope scope, StanzaOptions options, StanzaRule rule, DiagnosticDescriptor target, int position) =>
		rule.ReadsStateOf(target) && !IsOffAt(scope, options, rule: StanzaRules.Get(target), position);

	/// <summary>Whether the target is on at the position, or throws when the rule's entry omits it.</summary>
	public static bool IsRequiredDeferralOnAt(RuleScope scope, StanzaOptions options, StanzaRule rule, DiagnosticDescriptor target, int position) =>
		!IsOffAt(scope, options, rule: rule.GetDeferral(target), position);

	public static bool IsEnabledByConfig(RuleScope scope, StanzaRule rule) => ReadEnablingSource(scope, rule) != SeveritySource.None;

	/// <summary>
	/// The source whose line enables the rule, or <see cref="SeveritySource.None"/> when no line does.
	/// </summary>
	private static SeveritySource ReadEnablingSource(RuleScope scope, StanzaRule rule)
	{
		return
			ReadConfiguredSeverity(scope, rule.Descriptor.Id) is ({ } severity, { } source)
			&& severity is not ReportDiagnostic.Suppress and not ReportDiagnostic.Default
			? source
			: SeveritySource.None;
	}

	/// <summary>Whether <paramref name="rule"/> is the owning half and no pragma silences it there.</summary>
	public static bool IsTheReportingHalf(RuleScope scope, StanzaOptions options, StanzaRule rule, int position) =>
		IsTheOwningHalf(scope, options, rule, position) && !IsOffAt(scope, options, rule, position);

	/// <summary>Whether <paramref name="rule"/> owns the gap or construct its pair judges.</summary>
	public static bool IsTheOwningHalf(RuleScope scope, StanzaOptions options, StanzaRule rule, int position)
	{
		if (rule.Pair is not { } pair)
			return true;

		StanzaRule partner = StanzaRules.Get(pair.GetOtherHalf(rule.Descriptor.Id));

		SeveritySource mine = ReadEnablingSource(scope, rule);
		SeveritySource partners = ReadEnablingSource(scope, partner);

		bool mineIsEnabled = mine != SeveritySource.None;
		bool partnerIsEnabled = partners != SeveritySource.None;

		// The half whose line comes from the stronger source owns the gap, so a level file never outvotes a line of the project's .editorconfig.
		DiagnosticDescriptor owner;

		if (mine > partners)
			owner = rule.Descriptor;
		else if (partners > mine)
			owner = partner.Descriptor;
		else
			owner = pair.DefaultHalf;

		// A pragma over the owner hands the gap to the other half only when the file enables a half:
		// otherwise the pragma says the file wants nothing there, so the gap stays silent.
		return string.Equals(owner.Id, rule.Descriptor.Id, StringComparison.Ordinal)
			|| ((mineIsEnabled || partnerIsEnabled) && IsOffAt(scope, options, rule: StanzaRules.Get(owner), position));
	}

	/// <summary>The source of a rule's severity line, ranked as Roslyn layers them, the weakest first.</summary>
	private enum SeveritySource
	{
		None,
		Compilation,
		Global,
		Tree,
	}
}
