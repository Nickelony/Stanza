using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

internal abstract class CheckedStanzaAnalyzer(StanzaRule rule) : StanzaRuleAnalyzer(rule)
{
	protected sealed override void Analyze(SyntaxNodeAnalysisContext context)
	{
		if (
			!RequiredBlankLineAnalysis.TryReadContainer(context, rule: Rule, out ContainerContext container, out GapOwners gapOwners)
			|| BlankLineOwnership.IsGapOwnedByTwoUnitRule(container, Rule)
		)
		{
			return;
		}

		ImmutableHashSet<int> owned =
		[
			.. BlankLineOwnership.ReadGatheredGroupingBorders(container, rule: Rule, gapOwners, gathered: null).Select(border => border.Boundary),
		];

		owned = owned.Union(BlankLineKeptPairs.ReadRunBoundaries(container, Rule));

		// A guard chain can end at the start of an assertion stanza, even after a border is displaced above a kept group.
		if (Rule == StanzaRules.SeparateNarrowingAssertionStanza)
			owned = owned.Union(gapOwners.CheckedBoundaries ?? []);

		int opening = BlankLineGuards.FindAskedGuardBoundary(container, Rule);

		if (opening >= 0)
			owned = owned.Add(opening);

		ImmutableArray<int> boundaries =
		[
			.. BlankLineCheckedStanzas
				.ReadBoundaries(container, Rule)
				.Where(boundary =>
					!BlankLineGuards.IsAskedByJumpRule(container, boundary, gapOwners, standing: owned.Add(boundary), guardRule: Rule)
				),
		];

		RequiredBlankLineAnalysis.ReportGroupingBoundaries(container, boundaries, rule: Rule, excludedBoundaries: owned);
	}
}
