using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Reports the blank line a separating rule requires at a gap.</summary>
internal static class RequiredBlankLineAnalysis
{
	/// <summary>The keep rules whose runs a grouping rule waits for, and whether each judges members.</summary>
	private static readonly ImmutableArray<(DiagnosticDescriptor Rule, bool JudgesMembers)> s_keepRunRules =
	[
		(DiagnosticDescriptors.KeepRunOfStatementsTogether, false),
		(DiagnosticDescriptors.KeepRunOfMembersTogether, true),
	];

	public static void ReportMultiLineSiblingGaps(SyntaxNodeAnalysisContext context, ImmutableArray<SyntaxNode> siblings, StanzaRule rule)
	{
		if (siblings.Length < 2)
			return;

		// A separating rule and its tight rule share the boundary,
		// so the file's settings decide which half owns it: each would undo the other's fix on every run.
		// The gap is judged at each boundary, not once per container,
		// so a pragma silencing the owning half at one boundary hands only that boundary to this half.
		StanzaOptions? options = null;
		ImmutableArray<int>.Builder boundaries = ImmutableArray.CreateBuilder<int>();

		for (int boundary = 1; boundary < siblings.Length; boundary++)
		{
			context.CancellationToken.ThrowIfCancellationRequested();

			if (!StanzaSyntax.IsMultiLine(siblings[boundary - 1]) && !StanzaSyntax.IsMultiLine(siblings[boundary]))
				continue;

			// Options are read once per container, at its first multi-line boundary.
			options ??= StanzaOptions.From(context.Options, context.Node.SyntaxTree);

			if (!StanzaRuleState.IsTheOwningHalf(scope: context, options, rule, position: siblings[boundary].SpanStart))
				continue;

			boundaries.Add(boundary);
		}

		if (options is null)
			return;

		var container = new ContainerContext(context, options, siblings);

		// The boundaries were added in ascending order, so a search of them costs a logarithm, not the length of the list.
		ImmutableArray<int> judged = boundaries.ToImmutable();

		foreach (int boundary in BlankLineKeptPairs.ReadDisplacedBoundaries(container, judged))
		{
			ReportBoundary(
				container,
				boundary,
				rule,
				defersMultiLineGaps: false,
				messageArgs: [DescribeUnit(siblings, boundary, isDisplaced: judged.BinarySearch(boundary) < 0)]
			);
		}
	}

	/// <summary>Names what the blank line goes before, for the message of the diagnostic.</summary>
	private static string DescribeUnit(ImmutableArray<SyntaxNode> siblings, int boundary, bool isDisplaced)
	{
		if (isDisplaced)
			return "kept group";

		return StanzaSyntax.IsMultiLine(siblings[boundary]) ? "multi-line construct" : "unit";
	}

	/// <summary>Reports the missing blank line above a commented sibling the rule owns.</summary>
	/// <remarks>
	/// Only ZA0016 judges a list, which a scope of <c>blocks</c> skips.
	/// </remarks>
	public static void ReportCommentedSiblingGaps(SyntaxNodeAnalysisContext context, ImmutableArray<SyntaxNode> siblings, StanzaRule rule)
	{
		if (
			BlankLineGaps.IsDelimitedList(context.Node)
			&& !StanzaOptions.From(context.Options, context.Node.SyntaxTree).SeparatesCommentedListElements
		)
		{
			return;
		}

		for (int boundary = 1; boundary < siblings.Length; boundary++)
		{
			context.CancellationToken.ThrowIfCancellationRequested();

			SyntaxNode previous = siblings[boundary - 1];
			SyntaxNode next = siblings[boundary];

			if (BlankLineGaps.IsMissingBlankLineAboveComment(previous, next) && BlankLineGaps.GetCommentRule(next) == rule.Descriptor)
				ReportGap(context, previous, next, rule);
		}
	}

	/// <summary>Reads the siblings, options and gap owners of a container, or declines a small one.</summary>
	public static bool TryReadContainer(SyntaxNodeAnalysisContext context, StanzaRule rule, out ContainerContext container, out GapOwners gapOwners)
	{
		ImmutableArray<SyntaxNode> siblings = StanzaSyntax.ReadSiblings(context.Node);

		container = default;
		gapOwners = default;

		if (siblings.Length < 2)
			return false;

		container = new ContainerContext(context, StanzaOptions.From(context.Options, context.Node.SyntaxTree), siblings);
		gapOwners = BlankLineOwnership.ReadGapOwners(container, rule);

		return true;
	}

	/// <summary>Reports the boundaries a family of runs asks for, but not those an earlier rule owns.</summary>
	public static void ReportRunBoundaries(SyntaxNodeAnalysisContext context, StanzaRule rule, RunFamily family)
	{
		if (!TryReadContainer(context, rule, out ContainerContext container, out GapOwners gapOwners))
			return;

		var reader = new BlankLineOwnership.FamilyReader(container, rule, gapOwners, gathered: null);
		ImmutableArray<int> boundaries = BlankLineGrouping.ReadBorderBoundaries(borders: reader.ReadFamilyBorders(family));

		ReportOwnedRunBoundaries(container, boundaries, rule, reader);
	}

	/// <summary>Reports the boundaries a run asks for, but not those an earlier run rule owns.</summary>
	public static void ReportOwnedRunBoundaries(
		ContainerContext container,
		ImmutableArray<int> boundaries,
		StanzaRule rule,
		BlankLineOwnership.FamilyReader reader
	)
	{
		if (boundaries.IsEmpty)
			return;

		// A run rule that comes first owns its boundaries, and hands one over where it is off, by its severity or a pragma.
		ImmutableHashSet<int> ownedBoundaries = BlankLineOwnership.ReadOwnedRunBoundaries(container, rule, reader);

		ReportGroupingBoundaries(container, boundaries, rule, excludedBoundaries: ownedBoundaries);
	}

	/// <summary>Reports the missing blank line at each given boundary whose gap no other rule owns.</summary>
	public static void ReportGroupingBoundaries(
		ContainerContext container,
		ImmutableArray<int> boundaries,
		StanzaRule rule,
		ImmutableHashSet<int>? excludedBoundaries = null
	)
	{
		boundaries = BlankLineKeptPairs.ReadDisplacedBoundaries(container, boundaries);
		excludedBoundaries = (excludedBoundaries ?? []).Union(BlankLineOwnership.ReadAskedSeparatingBoundaries(container, rule));

		ImmutableArray<SyntaxNode> siblings = container.Siblings;
		HashSet<int> given = [.. boundaries];
		ILookup<int, BlankLineGrouping.RunBorder>? asked = null;
		ImmutableArray<BlankLineKeptRuns.KeptRuns> kept = default;
		int lastWaiting = -1;

		// A reported keep run joins its gaps and writes the borders it then asks for, so a border it writes or regroups waits for that fix.
		bool IsWaitingForKeptRun(int boundary)
		{
			if (!BlankLineGaps.IsGapMissingBlankLine(siblings[boundary - 1], siblings[boundary]))
				return false;

			if (kept.IsDefault)
				kept = ReadReportedKeptRuns(container, rule);

			if (kept.IsEmpty)
				return false;

			ILookup<int, BlankLineGrouping.RunBorder> lookup = asked ??= BlankLineOwnership
				.ReadAskedGroupingBorders(container)
				.ToLookup(border => border.Boundary);

			return kept.Any(runs => runs.Crosses(boundary, lookup[boundary]));
		}

		foreach (int boundary in boundaries)
		{
			container.CancellationToken.ThrowIfCancellationRequested();

			if (excludedBoundaries is not null && excludedBoundaries.Contains(boundary))
				continue;

			if (IsWaitingForKeptRun(boundary))
			{
				lastWaiting = boundary;
				continue;
			}

			bool writesGapAbove = false;

			// The gap above goes first in every fix order, while two gaps of one rule stay reported together for one Fix All.
			if (IsGapAboveMissing(siblings, boundary))
			{
				bool isOwnGapAbove = excludedBoundaries?.Contains(boundary - 1) != true && given.Contains(boundary - 1);

				asked ??= BlankLineOwnership.ReadAskedGroupingBorders(container).ToLookup(border => border.Boundary);

				if (isOwnGapAbove ? lastWaiting == boundary - 1 : IsWaitingForAnotherRule(asked, siblings, boundary))
				{
					lastWaiting = boundary;
					continue;
				}

				writesGapAbove = isOwnGapAbove && IsGapAboveAskedAcrossBoundary(asked, boundary);
			}

			ReportBoundary(container, boundary, rule, defersMultiLineGaps: true, writesGapAbove);
		}
	}

	/// <summary>Reads the runs that each keep rule the asking rule reads reports, none where it is off.</summary>
	private static ImmutableArray<BlankLineKeptRuns.KeptRuns> ReadReportedKeptRuns(ContainerContext container, StanzaRule rule)
	{
		ImmutableArray<BlankLineKeptRuns.KeptRuns>.Builder kept = ImmutableArray.CreateBuilder<BlankLineKeptRuns.KeptRuns>();

		foreach ((DiagnosticDescriptor target, bool judgesMembers) in s_keepRunRules)
		{
			if (StanzaRuleState.FindJudgingReadRule(rule, target, container.Kind) is not { } keepRule)
				continue;

			BlankLineKeptRuns.KeptRuns runs = BlankLineKeptRuns.ReadReportedRuns(container, keepRule, judgesMembers);

			if (!runs.Runs.IsEmpty)
				kept.Add(runs);
		}

		return kept.ToImmutable();
	}

	/// <summary>Whether a fix can write a blank line both at the boundary and at the gap directly above it.</summary>
	private static bool IsGapAboveMissing(ImmutableArray<SyntaxNode> siblings, int boundary)
	{
		return boundary > 1
			&& BlankLineGaps.IsGapMissingBlankLine(siblings[boundary - 1], siblings[boundary])
			&& BlankLineGaps.IsGapMissingBlankLine(siblings[boundary - 2], siblings[boundary - 1]);
	}

	/// <summary>Whether a boundary waits for another rule to write the gap above it.</summary>
	/// <remarks>
	/// A rule that asks for both gaps writes them together, which only its own report can tell.
	/// </remarks>
	public static bool IsWaitingForGapAbove(ILookup<int, BlankLineGrouping.RunBorder> asked, ImmutableArray<SyntaxNode> siblings, int boundary) =>
		IsGapAboveMissing(siblings, boundary) && IsWaitingForAnotherRule(asked, siblings, boundary);

	/// <summary>Whether the boundary waits for a gap above it, or for the gap that one waits for itself.</summary>
	public static bool IsWaitingForAnotherRule(ILookup<int, BlankLineGrouping.RunBorder> asked, ImmutableArray<SyntaxNode> siblings, int boundary)
	{
		return IsTiedToAskedGapAbove(asked, boundary)
			|| (asked.Contains(boundary - 1) && IsGapAboveMissing(siblings, boundary - 1) && IsTiedToAskedGapAbove(asked, boundary - 1));
	}

	/// <summary>Whether a rule asks for the gap above and a run crosses one of the two gaps.</summary>
	/// <remarks>
	/// A blank line in the crossed gap leaves the unit alone, which ends the ask for the other gap.
	/// </remarks>
	private static bool IsTiedToAskedGapAbove(ILookup<int, BlankLineGrouping.RunBorder> asked, int boundary)
	{
		int boundaryAbove = boundary - 1;

		if (!asked.Contains(boundaryAbove))
			return false;

		return IsGapAboveAskedAcrossBoundary(asked, boundary)
			|| asked[boundary].Any(border => border.RunEnd == boundary && border.RunStart < boundaryAbove);
	}

	/// <summary>Whether every run that asks for the gap above the boundary crosses the boundary.</summary>
	/// <remarks>
	/// A run that stops at the gap above asks for it whatever stands below, so only these tie the two gaps.
	/// </remarks>
	private static bool IsGapAboveAskedAcrossBoundary(ILookup<int, BlankLineGrouping.RunBorder> asked, int boundary) =>
		asked.Contains(boundary - 1) && asked[boundary - 1].All(border => border.RunEnd > boundary);

	/// <summary>Reports the missing blank line at each import boundary the predicate names.</summary>
	public static void ReportImportBoundaries(
		SyntaxNodeAnalysisContext context,
		ImmutableArray<SyntaxNode> siblings,
		StanzaRule rule,
		Func<SyntaxNode, SyntaxNode, bool> isBoundary
	)
	{
		StanzaOptions? options = null;

		for (int boundary = 1; boundary < siblings.Length; boundary++)
		{
			context.CancellationToken.ThrowIfCancellationRequested();

			if (!isBoundary(siblings[boundary - 1], siblings[boundary]))
				continue;

			// Options are read once per container, at its first import boundary.
			options ??= StanzaOptions.From(context.Options, context.Node.SyntaxTree);

			ReportImportBoundary(context, options, previous: siblings[boundary - 1], next: siblings[boundary], rule);
		}
	}

	public static void ReportFileScopedNamespaceGap(SyntaxNodeAnalysisContext context, StanzaRule rule)
	{
		var declaration = (FileScopedNamespaceDeclarationSyntax)context.Node;

		if (declaration.Members.Count == 0)
			return;

		// An import section after the header comes before the first member, so the header has no member as its neighbor.
		if (declaration.Usings.Count > 0 || declaration.Externs.Count > 0)
			return;

		SyntaxNode header = declaration.Name;
		SyntaxNode member = declaration.Members[0];

		// A directive at the boundary keeps the gap as written.
		if (BlankLineGaps.HasDirectiveBefore(member))
			return;

		// The gap starts below the semicolon, so a comment that trails it belongs to the header.
		ReportGap(context, previous: header, next: member, rule);
	}

	/// <summary>Reports the missing blank line between two tokens when a fix can add it.</summary>
	public static void ReportRequiredBlankLine(SyntaxNodeAnalysisContext context, SyntaxToken anchor, SyntaxToken neighbor, StanzaRule rule)
	{
		(SyntaxToken previous, SyntaxToken next) = BlankLineGaps.OrderGapTokens(anchor, neighbor);

		if (BlankLineGaps.CreateTokenInsertion(context.Node.SyntaxTree.GetText(context.CancellationToken), previous, next) is null)
			return;

		context.ReportDiagnostic(Diagnostic.Create(rule.Descriptor, anchor.GetLocation(), additionalLocations: [neighbor.GetLocation()]));
	}

	private static void ReportBoundary(
		ContainerContext container,
		int boundary,
		StanzaRule rule,
		bool defersMultiLineGaps,
		bool writesGapAbove = false,
		object?[]? messageArgs = null
	)
	{
		SyntaxNode previous = container.Siblings[boundary - 1];
		SyntaxNode next = container.Siblings[boundary];

		// Only a survey needs to know which rule owns a gap that already holds a blank line.
		if (container.Context.Options is not SurveyOptions && !BlankLineGaps.IsGapMissingBlankLine(previous, next))
			return;

		// The import rules own the boundary between two neighboring import directives.
		if (
			BlankLineImports.IsImportPair(previous, next)
			|| BlankLineOwnership.IsGapAboveOwnedByAnother(container, boundary, rule, defersMultiLineGaps)
			|| BlankLineGaps.HasDirectiveBefore(next)
		)
		{
			return;
		}

		ReportGap(context: container.Context, previous, next, rule, writesGapAbove, messageArgs);
	}

	/// <summary>Reports the gap unless a directive in it keeps the gap as written.</summary>
	/// <remarks>
	/// The import rules own their gaps, so only the commented sibling rule is asked.
	/// </remarks>
	private static void ReportImportBoundary(
		SyntaxNodeAnalysisContext context,
		StanzaOptions options,
		SyntaxNode previous,
		SyntaxNode next,
		StanzaRule rule
	)
	{
		if (!BlankLineGaps.HasDirectiveBefore(next) && !BlankLineOwnership.IsGapAboveOwnedByCommentedSibling(context, options, previous, next, rule))
			ReportGap(context, previous, next, rule);
	}

	private static void ReportGap(
		SyntaxNodeAnalysisContext context,
		SyntaxNode previous,
		SyntaxNode next,
		StanzaRule rule,
		bool writesGapAbove = false,
		object?[]? messageArgs = null
	)
	{
		// The blank-line check and the insertion check both need the leading unit and the previous end line,
		// so each is read once and passed to both.
		StanzaSyntax.LeadingUnit leadingUnit = StanzaSyntax.GetLeadingUnit(next);
		int gapStartLineIndex = SiblingGaps.GetGapStartLineIndex(previous, next);

		if (BlankLineGaps.HasBlankLineBetween(previous, leadingUnit, gapStartLineIndex))
		{
			// A survey counts the place the rule judged and found followed.
			(context.Options as SurveyOptions)?.AddFollowed(rule.Descriptor.Id);
			return;
		}

		if (!SiblingGaps.CanInsertBlankLine(leadingUnit, gapStartLineIndex))
			return;

		// Anchor on the first token: the boundary is one line of gap, not the whole unit.
		// The previous unit travels as the additional location,
		// so the code fix reads both neighboring units off the diagnostic.
		// The step travels with the diagnostic, so a fix that pushes a unit down indents it the way the file is configured.
		int indentStepColumns = StanzaOptions.From(context.Options, context.Node.SyntaxTree).IndentStepColumns;

		context.ReportDiagnostic(
			Diagnostic.Create(
				descriptor: rule.Descriptor,
				location: next.GetFirstToken().GetLocation(),
				additionalLocations: [previous.GetLocation()],
				properties: new FixOptions(IndentStepColumns: indentStepColumns, WritesGapAbove: writesGapAbove).ToProperties(),
				messageArgs
			)
		);
	}
}
