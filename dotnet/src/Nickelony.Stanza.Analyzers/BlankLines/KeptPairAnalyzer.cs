using System.Linq;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Base of a rule that removes the blank line between a pair of siblings it keeps together.</summary>
/// <remarks>
/// Separating rules leave a claimed gap alone, and a gap a two-unit or run rule reports is theirs.
/// </remarks>
internal abstract class KeptPairAnalyzer(StanzaRule rule) : StanzaRuleAnalyzer(rule)
{
	protected sealed override void Analyze(SyntaxNodeAnalysisContext context)
	{
		var container = ContainerContext.From(context);

		bool members = Rule == StanzaRules.KeepBackingFieldWithProperty;

		if (
			container.Siblings.Length < 2
			|| (
				BlankLineOwnership.IsGapOwnedByTwoUnitRule(container, Rule)
				&& !container.Siblings.Any(static sibling => StanzaSyntax.IsMultiLine(sibling))
			)
		)
		{
			return;
		}

		RemovableBlankLineAnalysis.ReportClaimedBoundaries(
			container,
			rule: Rule,

			// A keeper that checks an opening skips its own claims when reading runs. The run rules report with those claims.
			readRunBoundaries: () =>
				members
					? BlankLineKeptPairs.ReadReportedRunBoundaries(container, Rule)
					: BlankLineKeptPairs.ReadRunBoundaries(container, Rule).Union(BlankLineKeptPairs.ReadReportedRunBoundaries(container, Rule)),

			connectedBoundaries: members ? [] : BlankLineCheckedStanzas.ReadConnectedBindingGaps(container, Rule)
		);
	}
}
