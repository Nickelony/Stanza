using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace Nickelony.Stanza.Analyzers.BlankLines;

/// <summary>Reads the borders of the runs of statements, members and declarations a blank line splits.</summary>
internal static class BlankLineGrouping
{
	/// <summary>How the key of a rule reads the gap between two siblings, whatever blank line stands there.</summary>
	/// <remarks>
	/// <c>Unnamed</c> is a key that names a sibling of the gap no run, so the rule has no say there.
	/// </remarks>
	public enum GapReading
	{
		Unnamed,
		Together,
		Apart,
	}

	/// <summary>A gap read by one key, with the family of the run each sibling belongs to.</summary>
	public readonly record struct GapRead(GapReading Reading, RunFamily? Previous = null, RunFamily? Next = null);

	/// <summary>The kind of what an assignment writes, which splits a run where the setting asks.</summary>
	/// <remarks>
	/// <c>None</c> marks a target with no kind and <c>Several</c> a deconstruction that writes more than one kind.
	/// </remarks>
	public enum AssignmentKind
	{
		None,
		Field,
		Property,
		Local,
		Element,
		Several,
	}

	/// <summary>What an assignment writes: its kind, and the root it writes through.</summary>
	/// <remarks>
	/// The root is the symbol a target starts from, as <c>_a</c> is for <c>_a.B</c>, and none where it does not bind.
	/// </remarks>
	public readonly record struct AssignmentTarget(AssignmentKind Kind, ISymbol? Root = null);

	/// <summary>A border of a repeated run: its boundary, and the run's start and its end, one past the last.</summary>
	/// <remarks>
	/// A run of statements is tagged with its family, and a run of members or types has none.
	/// </remarks>
	public readonly record struct RunBorder(int Boundary, int RunStart, int RunEnd, RunFamily? Family = null);

	/// <summary>The gaps a read gathers and its siblings from <c>Start</c> to one before <c>End</c>.</summary>
	/// <remarks>
	/// A stretch short of the container ends where no run crosses, and a written gap reads as blank.
	/// </remarks>
	public readonly record struct GatheredStretch(
		ImmutableHashSet<int> Boundaries,
		int Start,
		int End,
		bool ContinuesAbove = false,
		ImmutableHashSet<int>? Written = null
	);

	/// <summary>The keys of a stretch of siblings, read by a sibling's index in the container.</summary>
	private readonly record struct StretchKeys(RunKey[] Keys, int Start)
	{
		public RunKey this[int index] => Keys[index - Start];
	}

	/// <summary>Reads the run borders of every family, as if the gathered gaps held no blank line.</summary>
	/// <remarks>
	/// A lone declaration above a run is set apart by the family of that run, and a target reader splits assignments.
	/// </remarks>
	public static ImmutableArray<RunBorder> ReadRunBorders(
		ImmutableArray<SyntaxNode> siblings,
		StanzaOptions options,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		Func<SyntaxNode, AssignmentTarget>? readTarget,
		CancellationToken cancellationToken
	)
	{
		if (siblings.Length < 2)
			return [];

		return WalkBorders(
			siblings,
			getKey: RunKeys.BuildStatementKeyReader(options, gapOwners, readTarget),
			mode: WalkMode.LoneVariableBoundary | WalkMode.TagsFamily,
			gapOwners,
			gathered,
			cancellationToken
		);
	}

	/// <summary>Reads the run borders of the siblings the caller names as subscriptions.</summary>
	/// <remarks>
	/// The caller decides what a subscription is, so the read that needs a semantic model stays out of this class.
	/// </remarks>
	public static ImmutableArray<RunBorder> ReadSubscriptionRunBorders(
		ImmutableArray<SyntaxNode> siblings,
		StanzaOptions options,
		Func<SyntaxNode, bool> isSubscription,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		if (siblings.Length < 2)
			return [];

		// The other statements keep their own keys, so a declaration that ends a run of declarations is not a lone one.
		ImmutableArray<RunBorder> borders = WalkBorders(
			siblings,
			getKey: RunKeys.BuildSubscriptionKeyReader(options, gapOwners, isSubscription),
			mode: WalkMode.LoneVariableBoundary | WalkMode.TagsFamily,
			gapOwners,
			gathered,
			cancellationToken
		);

		return [.. borders.Where(static border => border.Family == RunFamily.Subscription)];
	}

	/// <summary>Reads the member group borders, as if the gathered gaps held no blank line.</summary>
	public static ImmutableArray<RunBorder> ReadMemberGroupBorders(
		ImmutableArray<SyntaxNode> siblings,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		if (siblings.Length < 2)
			return [];

		return WalkBorders(siblings, getKey: RunKeys.GetMemberGroupKey, mode: WalkMode.LoneVariableBoundary, gapOwners, gathered, cancellationToken);
	}

	/// <summary>Reads the modifier group borders, as if the gathered gaps held no blank line.</summary>
	public static ImmutableArray<RunBorder> ReadModifierGroupBorders(
		ImmutableArray<SyntaxNode> siblings,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		if (siblings.Length < 2)
			return [];

		return WalkBorders(siblings, getKey: RunKeys.GetModifierGroupKey, mode: WalkMode.None, gapOwners, gathered, cancellationToken);
	}

	/// <summary>Reads the keys of the stretch and the two siblings above it, which its first run needs.</summary>
	private static StretchKeys ReadStretchKeys(
		ImmutableArray<SyntaxNode> siblings,
		Func<SyntaxNode, RunKey> getKey,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		int stretchStart = gathered?.Start ?? 0;
		int stretchEnd = gathered?.End ?? siblings.Length;

		int keysStart = Math.Max(0, stretchStart - 2);
		var readKeys = new RunKey[stretchEnd - keysStart];

		for (int index = keysStart; index < stretchEnd; index++)
		{
			cancellationToken.ThrowIfCancellationRequested();
			readKeys[index - keysStart] = getKey(siblings[index]);
		}

		return new StretchKeys(readKeys, keysStart);
	}

	/// <summary>Walks the runs of the keys and reads the borders of the repeated ones, as the mode asks.</summary>
	private static ImmutableArray<RunBorder> WalkBorders(
		ImmutableArray<SyntaxNode> siblings,
		Func<SyntaxNode, RunKey> getKey,
		WalkMode mode,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		StretchKeys keys = ReadStretchKeys(siblings, getKey, gathered, cancellationToken);

		ImmutableArray<Run> runs = WalkRuns(keys, siblings, gapOwners, gathered, cancellationToken);
		ImmutableArray<RunBorder>.Builder borders = ImmutableArray.CreateBuilder<RunBorder>();

		for (int index = 0; index < runs.Length; index++)
		{
			Run run = runs[index];

			if (!run.IsRepeated)
				continue;

			RunFamily? family = (mode & WalkMode.TagsFamily) != 0 ? RunKeys.FindFamily(run.Kind) : null;

			// A declaration a keeper joins to the unit above it belongs to that kept group, so it is no lone one.
			bool followsLoneDeclaration =
				(mode & WalkMode.LoneVariableBoundary) != 0
				&& !run.ContinuesAbove
				&& run.Start >= 2
				&& RunKeys.IsVariableLikeDeclaration(siblings[run.Start - 1])
				&& !gapOwners.IsJoined(run.Start - 1);

			// A declaration on its own is set apart only while it stands directly above the run.
			// A blank line below it that a gathering caller writes, or that another rule keeps, as ZA0001 does above a kept group,
			// keeps the boundary asked, or the fix order that writes that blank line first would choose the text.
			// Any other blank line below the declaration is read as it stands and keeps the boundary from being asked.
			bool readsGapBelowOpen =
				followsLoneDeclaration
				&& (
					gathered is { Boundaries.IsEmpty: false }
					|| gapOwners.IsJoined(run.Start)
					|| !HasBlankLineBefore(siblings, run.Start, gathered: null)
					|| IsGapKeptBlank(siblings, boundary: run.Start, gapOwners, cancellationToken)
				);

			if (
				readsGapBelowOpen
				&& !IsRepeatedAboveLoneDeclaration(runs, index, keys, siblings, gapOwners, gathered, cancellationToken)
				&& !IsCommentedSiblingGap(siblings, boundary: run.Start, gapOwners, cancellationToken)
			)
			{
				borders.Add(new RunBorder(Boundary: run.Start - 1, RunStart: run.Start, RunEnd: run.End, Family: family));
			}

			if (run.Start > 0 && !run.ContinuesAbove)
				borders.Add(new RunBorder(Boundary: run.Start, RunStart: run.Start, RunEnd: run.End, Family: family));

			if (run.End < siblings.Length)
				borders.Add(new RunBorder(Boundary: run.End, RunStart: run.Start, RunEnd: run.End, Family: family));
		}

		return borders.ToImmutable();
	}

	/// <summary>Reads the boundaries of the borders one walk read, in order and without repeats.</summary>
	public static ImmutableArray<int> ReadBorderBoundaries(ImmutableArray<RunBorder> borders)
	{
		// The runs are walked in order and the borders they add never fall behind the last one added,
		// so the walk appends the boundaries straight into the builder,
		// rather than collecting them into a set and sorting that.
		ImmutableArray<int>.Builder boundaries = ImmutableArray.CreateBuilder<int>();
		int last = -1;

		foreach (RunBorder border in borders)
		{
			if (border.Boundary <= last)
				continue;

			boundaries.Add(border.Boundary);
			last = border.Boundary;
		}

		return boundaries.ToImmutable();
	}

	/// <summary>Whether ZA0001 keeps the gap blank, so it ends a run even before its blank line is written.</summary>
	/// <remarks>
	/// A pragma that silences ZA0001 over the gap leaves it inside the run, as <c>none</c> does.
	/// </remarks>
	private static bool IsMultiLineGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		string? multiLineGapOwnerId,
		CancellationToken cancellationToken
	)
	{
		if (multiLineGapOwnerId is null || (!StanzaSyntax.IsMultiLine(siblings[boundary - 1]) && !StanzaSyntax.IsMultiLine(siblings[boundary])))
			return false;

		return !StanzaPragmas.IsSilencedByPragma(
			syntaxTree: siblings[boundary].SyntaxTree,
			ruleId: multiLineGapOwnerId,
			position: siblings[boundary].SpanStart,
			cancellationToken
		);
	}

	/// <summary>
	/// Whether ZA0016 or ZA0015 keeps the gap blank, unless a pragma over that rule leaves it in the run.
	/// </summary>
	private static bool IsCommentedSiblingGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		GapOwners gapOwners,
		CancellationToken cancellationToken
	)
	{
		if (!BlankLineGaps.IsKeptBlankAboveComment(siblings[boundary - 1], siblings[boundary]))
			return false;

		string? ownerId =
			BlankLineGaps.GetCommentRule(siblings[boundary]) == DiagnosticDescriptors.SeparateDocumentedSibling
				? gapOwners.DocumentedSiblingId
				: gapOwners.CommentedSiblingId;

		if (ownerId is null)
			return false;

		return !StanzaPragmas.IsSilencedByPragma(
			syntaxTree: siblings[boundary].SyntaxTree,
			ruleId: ownerId,
			position: siblings[boundary].SpanStart,
			cancellationToken
		);
	}

	/// <summary>Whether an owning rule keeps the gap blank, so a run ends there.</summary>
	/// <remarks>
	/// A gap a keeper joins is kept by none, whatever neighbors it has.
	/// </remarks>
	public static bool IsGapKeptBlank(ImmutableArray<SyntaxNode> siblings, int boundary, GapOwners gapOwners, CancellationToken cancellationToken)
	{
		if (gapOwners.IsJoined(boundary))
			return false;

		return gapOwners.Owns(boundary)
			|| IsMultiLineGap(siblings, boundary, multiLineGapOwnerId: gapOwners.MultiLineId, cancellationToken)
			|| BlankLineDirectives.IsDirectiveGapKept(siblings[boundary], gapOwners.DirectiveOwners, cancellationToken)
			|| IsCommentedSiblingGap(siblings, boundary, gapOwners, cancellationToken);
	}

	private static ImmutableArray<Run> WalkRuns(
		StretchKeys keys,
		ImmutableArray<SyntaxNode> siblings,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		ImmutableArray<Run>.Builder runs = ImmutableArray.CreateBuilder<Run>();

		int stretchEnd = gathered?.End ?? siblings.Length;
		int start = gathered?.Start ?? 0;

		// A stretch that continues above starts inside the runs that cross its first gap, and those keep no border at their start.
		// Such a run reaches the sibling above, so it holds more than one.
		bool continuesAbove =
			gathered is { ContinuesAbove: true, Start: > 0 }
			&& RunKeys.ContinuesRun(keys[start - 1], keys[start])
			&& IsOpenGap(siblings, boundary: start, gapOwners, gathered, cancellationToken);

		while (start < stretchEnd)
		{
			cancellationToken.ThrowIfCancellationRequested();

			RunKey runKey = keys[start];
			int end = start + 1;

			while (
				end < stretchEnd
				&& RunKeys.ContinuesRun(keys[end - 1], keys[end])
				&& IsOpenGap(siblings, boundary: end, gapOwners, gathered, cancellationToken)
			)
			{
				end++;
			}

			runs.Add(
				new Run(
					Start: start,
					End: end,
					Kind: runKey.Kind,
					IsRepeated: runKey.Kind != RunKind.None && (end - start > 1 || continuesAbove),
					ContinuesAbove: continuesAbove
				)
			);

			start = end;
			continuesAbove = false;
		}

		return runs.ToImmutable();
	}

	/// <summary>Whether no blank line stands above the sibling at the boundary and no rule keeps one there.</summary>
	/// <remarks>
	/// A gap a keeper joins reads open, so a run reads the same before and after the keeper's fix.
	/// </remarks>
	private static bool IsOpenGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		return gapOwners.IsJoined(boundary)
			|| (!HasBlankLineBefore(siblings, boundary, gathered) && !IsGapKeptBlank(siblings, boundary, gapOwners, cancellationToken));
	}

	/// <summary>Reads the gap by the keys of the declaration, call, assertion, await and assignment runs.</summary>
	/// <remarks>
	/// A target reader splits the assignments, and every gap is read as if its blank line were not there.
	/// </remarks>
	public static GapRead ReadStatementGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		StanzaOptions options,
		GapOwners gapOwners,
		Func<SyntaxNode, AssignmentTarget>? readTarget,
		CancellationToken cancellationToken
	)
	{
		return ReadGap(getKey: RunKeys.BuildStatementKeyReader(options, gapOwners, readTarget), siblings, boundary, gapOwners, cancellationToken);
	}

	/// <summary>Reads the gap by the key of the subscription runs, where the caller names the subscriptions.</summary>
	public static GapRead ReadSubscriptionGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		StanzaOptions options,
		GapOwners gapOwners,
		Func<SyntaxNode, bool> isSubscription,
		CancellationToken cancellationToken
	)
	{
		return ReadGap(
			getKey: RunKeys.BuildSubscriptionKeyReader(options, gapOwners, isSubscription),
			siblings,
			boundary,
			gapOwners,
			cancellationToken
		);
	}

	/// <summary>Reads the gap by the key of the runs of declarations of one type.</summary>
	public static GapRead ReadSameTypeGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		StanzaOptions options,
		GapOwners gapOwners,
		CancellationToken cancellationToken
	) => ReadGap(getKey: node => RunKeys.GetTypeKey(node, options), siblings, boundary, gapOwners, cancellationToken);

	/// <summary>Reads the gap by the key of the runs of members of one kind.</summary>
	public static GapRead ReadMemberGroupGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		GapOwners gapOwners,
		CancellationToken cancellationToken
	) => ReadGap(getKey: RunKeys.GetMemberGroupKey, siblings, boundary, gapOwners, cancellationToken);

	/// <summary>Reads the gap by the key of the runs of members that share their modifiers.</summary>
	public static GapRead ReadModifierGroupGap(
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		GapOwners gapOwners,
		CancellationToken cancellationToken
	) => ReadGap(getKey: RunKeys.GetModifierGroupKey, siblings, boundary, gapOwners, cancellationToken);

	/// <summary>Reads whether the key holds both siblings of a gap in one run, unless a rule keeps it blank.</summary>
	private static GapRead ReadGap(
		Func<SyntaxNode, RunKey> getKey,
		ImmutableArray<SyntaxNode> siblings,
		int boundary,
		GapOwners gapOwners,
		CancellationToken cancellationToken
	)
	{
		RunKey previous = getKey(siblings[boundary - 1]);
		RunKey next = getKey(siblings[boundary]);

		if (previous.Kind == RunKind.None || next.Kind == RunKind.None)
			return new GapRead(GapReading.Unnamed);

		bool together = RunKeys.ContinuesRun(previous, next) && !IsGapKeptBlank(siblings, boundary, gapOwners, cancellationToken);

		return new GapRead(together ? GapReading.Together : GapReading.Apart, RunKeys.FindFamily(previous.Kind), RunKeys.FindFamily(next.Kind));
	}

	/// <summary>Whether the declaration above the run at the index ends a repeated run, so it is no lone one.</summary>
	/// <remarks>
	/// A gap written above the declaration reads open, or its border would be asked for only because it is written.
	/// </remarks>
	private static bool IsRepeatedAboveLoneDeclaration(
		ImmutableArray<Run> runs,
		int index,
		StretchKeys keys,
		ImmutableArray<SyntaxNode> siblings,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		int above = runs[index].Start - 1;

		if (gathered is { Written: { } written } stretch && written.Contains(above))
		{
			GatheredStretch unwritten = stretch with { Written = written.Remove(above) };
			return IsRepeatedRunBefore(keys, siblings, index: runs[index].Start, gapOwners, gathered: unwritten, cancellationToken);
		}

		return index > 0
			? runs[index - 1].IsRepeated
			: IsRepeatedRunBefore(keys, siblings, index: runs[index].Start, gapOwners, gathered, cancellationToken);
	}

	/// <summary>Whether the run that ends where the one at the index starts holds more than one sibling.</summary>
	private static bool IsRepeatedRunBefore(
		StretchKeys keys,
		ImmutableArray<SyntaxNode> siblings,
		int index,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	) => RunKeys.ContinuesRun(keys[index - 2], keys[index - 1]) && IsOpenGap(siblings, boundary: index - 1, gapOwners, gathered, cancellationToken);

	/// <summary>Reads the same-type group borders, as if the gathered gaps held no blank line.</summary>
	public static ImmutableArray<RunBorder> ReadSameTypeDeclarationBorders(
		ImmutableArray<SyntaxNode> siblings,
		StanzaOptions options,
		GapOwners gapOwners,
		GatheredStretch? gathered,
		CancellationToken cancellationToken
	)
	{
		if (siblings.Length < 2)
			return [];

		return WalkBorders(siblings, getKey: node => RunKeys.GetTypeKey(node, options), mode: WalkMode.None, gapOwners, gathered, cancellationToken);
	}

	/// <summary>Reads the stretch of siblings around a gathered gap whose runs the gap can change.</summary>
	/// <remarks>
	/// It spans the runs beside the gap and the one after, and ends where no kind of run crosses.
	/// </remarks>
	public static GatheredStretch ReadStretchAround(
		ImmutableArray<SyntaxNode> siblings,
		StanzaOptions options,
		GapOwners gapOwners,
		ImmutableHashSet<int> gathered,
		int boundary,
		CancellationToken cancellationToken
	)
	{
		GatheredStretch read = new(gathered, Start: 0, End: siblings.Length);

		bool IsCrossed(int candidate)
		{
			cancellationToken.ThrowIfCancellationRequested();

			// Assignments are read as one kind here, so a stretch holds every run a split of them can make and binds no symbol.
			return IsOpenGap(siblings, boundary: candidate, gapOwners, gathered: read, cancellationToken)
				&& RunKeys.CanShareRun(previous: siblings[candidate - 1], next: siblings[candidate], options, gapOwners);
		}

		int start = boundary - 1;

		// A gathered gap directly above is inside the runs that cross it, and the read that gathered it judged where they start.
		// So the stretch begins at that gap, rather than at the start of a run that grows with each retry.
		bool continuesAbove = start > 0 && gathered.Contains(start);

		while (!continuesAbove && start > 0 && IsCrossed(start))
			start--;

		// The sibling below the gap's own can start the run that a lone declaration at the gap's own sets apart, so the stretch takes it in.
		int end = Math.Min(boundary + 2, siblings.Length);

		while (end < siblings.Length && IsCrossed(end))
			end++;

		return read with
		{
			Start = start,
			End = end,
			ContinuesAbove = continuesAbove,
		};
	}

	/// <summary>Whether a blank line stands or is written above a sibling, unless the gap is gathered.</summary>
	private static bool HasBlankLineBefore(ImmutableArray<SyntaxNode> siblings, int boundary, GatheredStretch? gathered)
	{
		if (gathered is not { } stretch)
			return BlankLineGaps.HasBlankLineBetween(siblings[boundary - 1], siblings[boundary]);

		return stretch.Written?.Contains(boundary) == true
			|| (!stretch.Boundaries.Contains(boundary) && BlankLineGaps.HasBlankLineBetween(siblings[boundary - 1], siblings[boundary]));
	}

	/// <summary>A stretch of siblings one key holds, from <c>Start</c> to one before <c>End</c>.</summary>
	private readonly record struct Run(int Start, int End, RunKind Kind, bool IsRepeated, bool ContinuesAbove);

	/// <summary>What a walk of borders adds beside the borders of its runs.</summary>
	[Flags]
	private enum WalkMode
	{
		None = 0,

		/// <summary>A lone declaration above a run is set apart by it.</summary>
		LoneVariableBoundary = 1,

		/// <summary>A border carries the family of its run.</summary>
		TagsFamily = 2,
	}
}
