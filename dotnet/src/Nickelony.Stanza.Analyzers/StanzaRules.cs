using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Registers each rule that names node kinds, a gap fix, a pair, a deferral or a read, or is named.</summary>
internal static class StanzaRules
{
	private static readonly RulePair s_accessors = new(
		First: DiagnosticDescriptors.SeparateMultiLineAccessors,
		Second: DiagnosticDescriptors.KeepMultiLineAccessorsTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineAccessorsTogether
	);

	private static readonly RulePair s_switchSections = new(
		First: DiagnosticDescriptors.SeparateMultiLineSwitchSections,
		Second: DiagnosticDescriptors.KeepMultiLineSwitchSectionsTogether,
		DefaultHalf: DiagnosticDescriptors.SeparateMultiLineSwitchSections
	);

	private static readonly RulePair s_switchExpressionArms = new(
		First: DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms,
		Second: DiagnosticDescriptors.KeepMultiLineSwitchExpressionArmsTogether,
		DefaultHalf: DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms
	);

	private static readonly RulePair s_initializerMembers = new(
		First: DiagnosticDescriptors.SeparateMultiLineInitializerMembers,
		Second: DiagnosticDescriptors.KeepMultiLineInitializerMembersTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineInitializerMembersTogether
	);

	private static readonly RulePair s_collectionElements = new(
		First: DiagnosticDescriptors.SeparateMultiLineCollectionElements,
		Second: DiagnosticDescriptors.KeepMultiLineCollectionElementsTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineCollectionElementsTogether
	);

	private static readonly RulePair s_arguments = new(
		First: DiagnosticDescriptors.SeparateMultiLineArguments,
		Second: DiagnosticDescriptors.KeepMultiLineArgumentsTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineArgumentsTogether
	);

	private static readonly RulePair s_parameters = new(
		First: DiagnosticDescriptors.SeparateMultiLineParameters,
		Second: DiagnosticDescriptors.KeepMultiLineParametersTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineParametersTogether
	);

	private static readonly RulePair s_declarators = new(
		First: DiagnosticDescriptors.SeparateMultiLineDeclarators,
		Second: DiagnosticDescriptors.KeepMultiLineDeclaratorsTogether,
		DefaultHalf: DiagnosticDescriptors.KeepMultiLineDeclaratorsTogether
	);

	private static readonly RulePair s_clauseKeywords = new(
		First: DiagnosticDescriptors.SeparateClauseKeywords,
		Second: DiagnosticDescriptors.KeepClauseKeywordsAdjacent,
		DefaultHalf: DiagnosticDescriptors.KeepClauseKeywordsAdjacent
	);

	private static readonly RulePair s_markupElements = ReadMarkupPair(
		DiagnosticDescriptors.SeparateMultiLineMarkupElements,
		DiagnosticDescriptors.KeepMultiLineMarkupElementsTogether
	);

	private static readonly RulePair s_markupSlash = ReadMarkupPair(
		DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement,
		DiagnosticDescriptors.KeepSlashOfSelfClosingMarkupElementTight
	);

	private static readonly RulePair s_arrows = new(
		First: DiagnosticDescriptors.KeepArrowOnSignatureLine,
		Second: DiagnosticDescriptors.PutArrowOnLineAfterSignature,
		DefaultHalf: DiagnosticDescriptors.KeepArrowOnSignatureLine
	);

	private static readonly RulePair s_selfClosingSlash = new(
		First: DiagnosticDescriptors.SeparateSlashOfSelfClosingTag,
		Second: DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight,
		DefaultHalf: DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight
	);

	private static readonly RulePair s_trailingPatternCommas = new(
		First: DiagnosticDescriptors.AddTrailingPatternComma,
		Second: DiagnosticDescriptors.RemoveTrailingPatternComma,
		DefaultHalf: DiagnosticDescriptors.AddTrailingPatternComma
	);

	private static readonly RulePair s_trailingCommas = new(
		First: DiagnosticDescriptors.AddTrailingComma,
		Second: DiagnosticDescriptors.RemoveTrailingComma,
		DefaultHalf: DiagnosticDescriptors.AddTrailingComma
	);

	private static readonly RulePair s_nullChecks = new(
		First: DiagnosticDescriptors.UsePatternForNullCheck,
		Second: DiagnosticDescriptors.UseEqualityOperatorForNullCheck,
		DefaultHalf: DiagnosticDescriptors.UsePatternForNullCheck
	);

	private static readonly RulePair s_attributeLists = new(
		First: DiagnosticDescriptors.JoinNeighboringAttributeLists,
		Second: DiagnosticDescriptors.SplitAttributeList,
		DefaultHalf: DiagnosticDescriptors.SplitAttributeList
	);

	/// <summary>The run rules from the earliest, which wins a gap that two of them ask for.</summary>
	public static readonly ImmutableArray<(RunFamily Family, DiagnosticDescriptor Rule)> RunRules =
	[
		(RunFamily.Declaration, DiagnosticDescriptors.SeparateDeclarationRuns),
		(RunFamily.Invocation, DiagnosticDescriptors.SeparateInvocationRuns),
		(RunFamily.Assertion, DiagnosticDescriptors.SeparateAssertionRuns),
		(RunFamily.Await, DiagnosticDescriptors.SeparateAwaitRuns),
		(RunFamily.Yield, DiagnosticDescriptors.SeparateYieldRuns),
		(RunFamily.Subscription, DiagnosticDescriptors.SeparateEventSubscriptionRuns),
		(RunFamily.Assignment, DiagnosticDescriptors.SeparateAssignmentRuns),
		(RunFamily.LocalFunction, DiagnosticDescriptors.SeparateLocalFunctionRuns),
	];

	private static readonly ImmutableArray<DiagnosticDescriptor> s_runDescriptors = [.. RunRules.Select(static entry => entry.Rule)];

	public static readonly StanzaRule SeparateDeclarationRuns = BuildRunRule(RunFamily.Declaration);
	public static readonly StanzaRule SeparateInvocationRuns = BuildRunRule(RunFamily.Invocation);
	public static readonly StanzaRule SeparateAssertionRuns = BuildRunRule(RunFamily.Assertion);
	public static readonly StanzaRule SeparateAwaitRuns = BuildRunRule(RunFamily.Await);
	public static readonly StanzaRule SeparateYieldRuns = BuildRunRule(RunFamily.Yield);
	public static readonly StanzaRule SeparateEventSubscriptionRuns = BuildRunRule(RunFamily.Subscription);
	public static readonly StanzaRule SeparateAssignmentRuns = BuildRunRule(RunFamily.Assignment);
	public static readonly StanzaRule SeparateLocalFunctionRuns = BuildRunRule(RunFamily.LocalFunction);

	public static readonly StanzaRule SeparateMemberGroups = new(
		Descriptor: DiagnosticDescriptors.SeparateMemberGroups,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.MemberContainerKinds,

		DefersTo:
		[
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
		],

		Reads: [DiagnosticDescriptors.KeepRunOfStatementsTogether, DiagnosticDescriptors.KeepRunOfMembersTogether]
	);

	public static readonly StanzaRule SeparateModifierGroups = new(
		Descriptor: DiagnosticDescriptors.SeparateModifierGroups,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.MemberContainerKinds,

		DefersTo:
		[
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateMemberGroups,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
		],

		Reads: [DiagnosticDescriptors.KeepRunOfStatementsTogether, DiagnosticDescriptors.KeepRunOfMembersTogether]
	);

	public static readonly StanzaRule SeparateSameTypeDeclarationRuns = new(
		Descriptor: DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ContainerKinds,

		DefersTo:
		[
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateMemberGroups,
			DiagnosticDescriptors.SeparateModifierGroups,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateBaseCall,
		],

		Reads:
		[
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	public static readonly StanzaRule SeparateMultiLineConstructs = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineConstructs,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ContainerKinds,
		DefersTo: [DiagnosticDescriptors.SeparateImportSection]
	);

	public static readonly StanzaRule KeepTwoUnitsOfContainerTogether = new(
		Descriptor: DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ContainerKinds
	);

	public static readonly StanzaRule GatherRunOfLooseStatements = new(
		Descriptor: DiagnosticDescriptors.GatherRunOfLooseStatements,
		Fix: GapFix.RunRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepDependentBindingsTogether,
		],

		Reads: [DiagnosticDescriptors.SeparateCheckedStanza, DiagnosticDescriptors.SeparateNarrowingAssertionStanza]
	);

	/// <summary>Judges the members of a container, so it has no jump rule to wait for.</summary>
	public static readonly StanzaRule GatherRunOfLooseMembers = new(
		Descriptor: DiagnosticDescriptors.GatherRunOfLooseMembers,
		Fix: GapFix.RunRemoval,
		Kinds: StanzaKinds.MemberContainerKinds,

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateMemberGroups,
			DiagnosticDescriptors.SeparateModifierGroups,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepDependentBindingsTogether,
		]
	);

	/// <summary>Judges the statement gather rule's containers, which that rule leaves to it.</summary>
	public static readonly StanzaRule KeepRunOfStatementsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepRunOfStatementsTogether,
		Fix: GapFix.RunRemoval,
		Kinds: GatherRunOfLooseStatements.Kinds,
		DefersTo: GatherRunOfLooseStatements.DefersTo.Remove(DiagnosticDescriptors.KeepRunOfStatementsTogether),
		Reads: GatherRunOfLooseStatements.Reads
	);

	/// <summary>Judges the member gather rule's containers, which that rule leaves to it.</summary>
	public static readonly StanzaRule KeepRunOfMembersTogether = new(
		Descriptor: DiagnosticDescriptors.KeepRunOfMembersTogether,
		Fix: GapFix.RunRemoval,
		Kinds: GatherRunOfLooseMembers.Kinds,
		DefersTo: GatherRunOfLooseMembers.DefersTo.Remove(DiagnosticDescriptors.KeepRunOfMembersTogether)
	);

	/// <summary>Owns the gap above a comment that documents no declaration, such as a <c>///</c> in a list.</summary>
	/// <remarks>
	/// A list's tight rule leaves it that gap under <c>all</c>.
	/// </remarks>
	public static readonly StanzaRule SeparateCommentedSibling = new(
		Descriptor: DiagnosticDescriptors.SeparateCommentedSibling,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.SiblingContainerKinds
	);

	/// <summary>Owns the gap above a documentation comment, as ZA0016 owns the gap above any other comment.</summary>
	/// <remarks>
	/// C# documents only declarations, so a documentation comment above any other unit is ZA0016's.
	/// </remarks>
	public static readonly StanzaRule SeparateDocumentedSibling = new(
		Descriptor: DiagnosticDescriptors.SeparateDocumentedSibling,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ContainerKinds
	);

	public static readonly StanzaRule SeparateJumpStatement = new(
		Descriptor: DiagnosticDescriptors.SeparateJumpStatement,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		],

		Reads:
		[
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	/// <summary>Owns its gaps ahead of the run, jump and guard rules, which defer to it and end a run there.</summary>
	public static readonly StanzaRule SeparateBaseCall = new(
		Descriptor: DiagnosticDescriptors.SeparateBaseCall,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.Block],

		DefersTo:
		[
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		],

		Reads: [DiagnosticDescriptors.KeepRunOfStatementsTogether, DiagnosticDescriptors.KeepRunOfMembersTogether]
	);

	/// <summary>Leaves a gap beside a run to the run rules, and the gap above a jump to the jump rule.</summary>
	public static readonly StanzaRule SeparateGuardClauses = new(
		Descriptor: DiagnosticDescriptors.SeparateGuardClauses,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.Block],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		],

		Reads:
		[
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	public static readonly StanzaRule SeparateCheckedStanza = new(
		Descriptor: DiagnosticDescriptors.SeparateCheckedStanza,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		],

		Reads:
		[
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	public static readonly StanzaRule SeparateNarrowingAssertionStanza = SeparateCheckedStanza with
	{
		Descriptor = DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
		DefersTo = SeparateCheckedStanza.DefersTo.Add(DiagnosticDescriptors.SeparateCheckedStanza),
		Reads = SeparateCheckedStanza.Reads.Remove(DiagnosticDescriptors.SeparateNarrowingAssertionStanza),
	};

	public static readonly StanzaRule CollapseExtraBlankLines = new(
		Descriptor: DiagnosticDescriptors.CollapseExtraBlankLines,
		Fix: GapFix.TriviaRunRemoval
	);

	public static readonly StanzaRule ResetBlankLines = new(Descriptor: DiagnosticDescriptors.ResetBlankLines, Fix: GapFix.TriviaRunRemoval);

	/// <summary>Claims the gap between two guards, which the separating rules leave to it while it is on.</summary>
	public static readonly StanzaRule KeepGuardClausesTogether = new(
		Descriptor: DiagnosticDescriptors.KeepGuardClausesTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]
	);

	/// <summary>Claims the gap above a guard that tests what the statement above binds.</summary>
	public static readonly StanzaRule KeepGuardWithBinding = new(
		Descriptor: DiagnosticDescriptors.KeepGuardWithBinding,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]
	);

	/// <summary>Claims the gap above a loop that builds what the statement above seeds.</summary>
	public static readonly StanzaRule KeepAccumulatorWithLoop = new(
		Descriptor: DiagnosticDescriptors.KeepAccumulatorWithLoop,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]
	);

	public static readonly StanzaRule KeepBackingFieldWithProperty = new(
		Descriptor: DiagnosticDescriptors.KeepBackingFieldWithProperty,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.GatherRunOfLooseMembers,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	/// <summary>Claims the gap above a jump that uses what the lone binding above it binds.</summary>
	public static readonly StanzaRule KeepJumpWithBinding = new(
		Descriptor: DiagnosticDescriptors.KeepJumpWithBinding,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateGuardClauses,
		]
	);

	/// <summary>Claims the gap below a stanza-opening initialization and above its first call or call chain.</summary>
	public static readonly StanzaRule KeepInitializationWithCalls = new(
		Descriptor: DiagnosticDescriptors.KeepInitializationWithCalls,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateGuardClauses,
		]
	);

	/// <summary>Claims the gap above an assertion that narrows what the statement above binds.</summary>
	public static readonly StanzaRule KeepNarrowingAssertionWithBinding = new(
		Descriptor: DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.GatherRunOfLooseStatements,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]
	);

	public static readonly StanzaRule SeparateReceiverGroups = new(
		Descriptor: DiagnosticDescriptors.SeparateReceiverGroups,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		],

		Reads:
		[
			DiagnosticDescriptors.KeepReceiverGroupTogether,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]
	);

	public static readonly StanzaRule KeepReceiverGroupTogether = new(
		Descriptor: DiagnosticDescriptors.KeepReceiverGroupTogether,
		Fix: GapFix.RunRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
		],

		Reads:
		[
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateReceiverGroups,
		]
	);

	public static readonly StanzaRule KeepDependentBindingsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepDependentBindingsTogether,
		Fix: GapFix.RunRemoval,
		Kinds: [SyntaxKind.Block, SyntaxKind.CompilationUnit, SyntaxKind.SwitchSection],

		DefersTo:
		[
			.. s_runDescriptors,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateRegionMarker,
			DiagnosticDescriptors.SeparateConditionalBlock,
			DiagnosticDescriptors.SeparateSuppressionBlock,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling,
			DiagnosticDescriptors.SeparateImportSection,
			DiagnosticDescriptors.SeparateBaseCall,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.SeparateGuardClauses,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateReceiverGroups,
			DiagnosticDescriptors.KeepReceiverGroupTogether,
		]
	);

	public static readonly StanzaRule SeparateImportSection = new(
		Descriptor: DiagnosticDescriptors.SeparateImportSection,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ImportContainerKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling, DiagnosticDescriptors.SeparateDocumentedSibling]
	);

	public static readonly StanzaRule SeparateImportGroups = new(
		Descriptor: DiagnosticDescriptors.SeparateImportGroups,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ImportContainerKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling, DiagnosticDescriptors.SeparateDocumentedSibling]
	);

	public static readonly StanzaRule SeparateFileScopedNamespace = new(
		Descriptor: DiagnosticDescriptors.SeparateFileScopedNamespace,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.FileScopedNamespaceDeclaration]
	);

	public static readonly StanzaRule SeparateFileHeader = new(
		Descriptor: DiagnosticDescriptors.SeparateFileHeader,
		Fix: GapFix.FileHeaderInsertion,
		Kinds: [SyntaxKind.CompilationUnit]
	);

	public static readonly StanzaRule SeparateRegionMarker = new(Descriptor: DiagnosticDescriptors.SeparateRegionMarker);
	public static readonly StanzaRule SeparateConditionalBlock = new(Descriptor: DiagnosticDescriptors.SeparateConditionalBlock);
	public static readonly StanzaRule SeparateSuppressionBlock = new(Descriptor: DiagnosticDescriptors.SeparateSuppressionBlock);

	public static readonly StanzaRule SeparateMultiLineAccessors = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineAccessors,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.AccessorList],
		Pair: s_accessors
	);

	public static readonly StanzaRule KeepMultiLineAccessorsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineAccessorsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.AccessorList],
		Pair: s_accessors
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineAccessorsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineAccessorsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.AccessorList],
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineSwitchSections = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineSwitchSections,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.SwitchStatement],
		Pair: s_switchSections
	);

	public static readonly StanzaRule KeepMultiLineSwitchSectionsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineSwitchSectionsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.SwitchStatement],
		Pair: s_switchSections
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineSwitchSectionsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineSwitchSectionsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.SwitchStatement],
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineSwitchExpressionArms = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.SwitchExpression],
		Pair: s_switchExpressionArms
	);

	public static readonly StanzaRule KeepMultiLineSwitchExpressionArmsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineSwitchExpressionArmsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.SwitchExpression],
		Pair: s_switchExpressionArms
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineSwitchExpressionArmsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineSwitchExpressionArmsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.SwitchExpression],
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineInitializerMembers = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineInitializerMembers,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.InitializerMemberKinds,
		Pair: s_initializerMembers
	);

	public static readonly StanzaRule KeepMultiLineInitializerMembersTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineInitializerMembersTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.InitializerMemberKinds,
		Pair: s_initializerMembers
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineInitializerMembersTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineInitializerMembersTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.InitializerMemberKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineCollectionElements = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineCollectionElements,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.CollectionElementKinds,
		Pair: s_collectionElements
	);

	public static readonly StanzaRule KeepMultiLineCollectionElementsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineCollectionElementsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.CollectionElementKinds,
		Pair: s_collectionElements
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineCollectionElementsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.CollectionElementKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineArguments = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineArguments,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ArgumentListKinds,
		Pair: s_arguments
	);

	public static readonly StanzaRule KeepMultiLineArgumentsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineArgumentsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ArgumentListKinds,
		Pair: s_arguments
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineArgumentsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineArgumentsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ArgumentListKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineParameters = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineParameters,
		Fix: GapFix.SiblingInsertion,
		Kinds: StanzaKinds.ParameterListKinds,
		Pair: s_parameters
	);

	public static readonly StanzaRule KeepMultiLineParametersTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineParametersTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ParameterListKinds,
		Pair: s_parameters
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineParametersTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineParametersTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ParameterListKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateMultiLineDeclarators = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineDeclarators,
		Fix: GapFix.SiblingInsertion,
		Kinds: [SyntaxKind.VariableDeclaration],
		Pair: s_declarators
	);

	public static readonly StanzaRule KeepMultiLineDeclaratorsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineDeclaratorsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.VariableDeclaration],
		Pair: s_declarators
	);

	/// <summary>Leaves the gap above a commented element to ZA0016 where that rule takes the list.</summary>
	public static readonly StanzaRule KeepSingleLineDeclaratorsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineDeclaratorsTogether,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.VariableDeclaration],
		DefersTo: [DiagnosticDescriptors.SeparateCommentedSibling]
	);

	public static readonly StanzaRule SeparateClauseKeywords = new(
		Descriptor: DiagnosticDescriptors.SeparateClauseKeywords,
		Fix: GapFix.TokenInsertion,
		Kinds: StanzaKinds.ClauseStatementKinds,
		Pair: s_clauseKeywords
	);

	public static readonly StanzaRule KeepClauseKeywordsAdjacent = new(
		Descriptor: DiagnosticDescriptors.KeepClauseKeywordsAdjacent,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.ClauseStatementKinds,
		AnchoredOnPrevious: true,
		Pair: s_clauseKeywords
	);

	public static readonly StanzaRule RemoveBracePadding = new(
		Descriptor: DiagnosticDescriptors.RemoveBracePadding,
		Fix: GapFix.AdjacentRemoval,
		Kinds: StanzaKinds.BraceContainerKinds,
		AnchoredOnPrevious: true
	);

	/// <summary>Leaves the gap before a block that opens a section to the brace padding rule where it is on.</summary>
	public static readonly StanzaRule RemoveSwitchLabelPadding = new(
		Descriptor: DiagnosticDescriptors.RemoveSwitchLabelPadding,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.SwitchSection],
		AnchoredOnPrevious: true,
		DefersTo: [DiagnosticDescriptors.RemoveBracePadding]
	);

	public static readonly StanzaRule SeparateMultiLineMarkupElements = new(
		Descriptor: DiagnosticDescriptors.SeparateMultiLineMarkupElements,
		Fix: GapFix.MarkupInsertion,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		Pair: s_markupElements
	);

	/// <summary>Reads the single-line sibling, as the two own disjoint gaps.</summary>
	public static readonly StanzaRule KeepMultiLineMarkupElementsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepMultiLineMarkupElementsTogether,
		Fix: GapFix.MarkupCapRemoval,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		Pair: s_markupElements,
		Reads: [DiagnosticDescriptors.KeepSingleLineMarkupElementsTogether]
	);

	/// <summary>Leaves the gap above a leading comment to ZA2004 where that rule is on.</summary>
	public static readonly StanzaRule KeepSingleLineMarkupElementsTogether = new(
		Descriptor: DiagnosticDescriptors.KeepSingleLineMarkupElementsTogether,
		Fix: GapFix.MarkupCapRemoval,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		DefersTo: [DiagnosticDescriptors.SeparateCommentedMarkupElement],
		Reads: [DiagnosticDescriptors.KeepMultiLineMarkupElementsTogether]
	);

	public static readonly StanzaRule CollapseExtraBlankLinesBetweenMarkupElements = new(
		Descriptor: DiagnosticDescriptors.CollapseExtraBlankLinesBetweenMarkupElements,
		Fix: GapFix.MarkupSurplusRemoval,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		DefersTo: [DiagnosticDescriptors.KeepMultiLineMarkupElementsTogether, DiagnosticDescriptors.KeepSingleLineMarkupElementsTogether],
		Reads: [DiagnosticDescriptors.SeparateCommentedMarkupElement]
	);

	public static readonly StanzaRule SeparateCommentedMarkupElement = new(
		Descriptor: DiagnosticDescriptors.SeparateCommentedMarkupElement,
		Fix: GapFix.MarkupInsertion,
		Kinds: StanzaKinds.MarkupLiteralKinds
	);

	/// <summary>Judges the blank lines inside an element, which no gap between two elements shares.</summary>
	public static readonly StanzaRule RemoveMarkupElementPadding = new(
		Descriptor: DiagnosticDescriptors.RemoveMarkupElementPadding,
		Fix: GapFix.MarkupCapRemoval,
		Kinds: StanzaKinds.MarkupLiteralKinds
	);

	public static readonly StanzaRule SeparateSlashOfSelfClosingMarkupElement = new(
		Descriptor: DiagnosticDescriptors.SeparateSlashOfSelfClosingMarkupElement,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		Pair: s_markupSlash
	);

	public static readonly StanzaRule KeepSlashOfSelfClosingMarkupElementTight = new(
		Descriptor: DiagnosticDescriptors.KeepSlashOfSelfClosingMarkupElementTight,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		Pair: s_markupSlash
	);

	/// <summary>Writes the slash of the tag it writes as the pair chose, so it defers to the tight half.</summary>
	public static readonly StanzaRule WriteEmptyMarkupElementAsSelfClosingTag = new(
		Descriptor: DiagnosticDescriptors.WriteEmptyMarkupElementAsSelfClosingTag,
		Kinds: StanzaKinds.MarkupLiteralKinds,
		DefersTo: [DiagnosticDescriptors.KeepSlashOfSelfClosingMarkupElementTight]
	);

	public static readonly StanzaRule KeepAttributeWithDeclaration = new(
		Descriptor: DiagnosticDescriptors.KeepAttributeWithDeclaration,
		Fix: GapFix.AdjacentRemoval,
		Kinds: [SyntaxKind.AttributeList]
	);

	public static readonly StanzaRule JoinNeighboringAttributeLists = new(
		Descriptor: DiagnosticDescriptors.JoinNeighboringAttributeLists,
		Kinds: [SyntaxKind.AttributeList],
		Pair: s_attributeLists
	);

	public static readonly StanzaRule SplitAttributeList = new(
		Descriptor: DiagnosticDescriptors.SplitAttributeList,
		Kinds: [SyntaxKind.AttributeList],
		Pair: s_attributeLists
	);

	public static readonly StanzaRule KeepDocumentationCommentWithDeclaration = new(
		Descriptor: DiagnosticDescriptors.KeepDocumentationCommentWithDeclaration,
		Fix: GapFix.DeclarationGapRemoval
	);

	/// <summary>Leaves the expression on its own line wherever the expression line break rule is on.</summary>
	public static readonly StanzaRule KeepArrowOnSignatureLine = new(
		Descriptor: DiagnosticDescriptors.KeepArrowOnSignatureLine,
		Kinds: [SyntaxKind.ArrowExpressionClause],
		Pair: s_arrows,
		DefersTo: [DiagnosticDescriptors.BreakExpressionOffSignatureLine]
	);

	public static readonly StanzaRule PutArrowOnLineAfterSignature = new(
		Descriptor: DiagnosticDescriptors.PutArrowOnLineAfterSignature,
		Kinds: [SyntaxKind.ArrowExpressionClause],
		Pair: s_arrows
	);

	/// <summary>Writes an arrow on the side the arrow pair chose, so it defers to the leading half.</summary>
	public static readonly StanzaRule BreakExpressionOffSignatureLine = new(
		Descriptor: DiagnosticDescriptors.BreakExpressionOffSignatureLine,
		Kinds: [SyntaxKind.ArrowExpressionClause],
		DefersTo: [DiagnosticDescriptors.PutArrowOnLineAfterSignature]
	);

	/// <summary>Writes an arrow on the side the arrow pair chose, with the gaps the multi-line rules ask.</summary>
	public static readonly StanzaRule UseExpressionBodyForSingleLineMember = new(
		Descriptor: DiagnosticDescriptors.UseExpressionBodyForSingleLineMember,
		Kinds: [SyntaxKind.Block],

		DefersTo:
		[
			DiagnosticDescriptors.PutArrowOnLineAfterSignature,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateMultiLineAccessors,
			DiagnosticDescriptors.KeepMultiLineAccessorsTogether,
		]
	);

	/// <summary>Writes an arrow on the side the arrow pair chose, with the gaps the multi-line rules ask.</summary>
	public static readonly StanzaRule UseExpressionBodyForSingleLineValueMember = new(
		Descriptor: DiagnosticDescriptors.UseExpressionBodyForSingleLineValueMember,
		Kinds: [SyntaxKind.Block],

		DefersTo:
		[
			DiagnosticDescriptors.PutArrowOnLineAfterSignature,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateMultiLineAccessors,
			DiagnosticDescriptors.KeepMultiLineAccessorsTogether,
		]
	);

	/// <summary>Writes a block body for a multi-line body, waiting for the collapse of an empty block.</summary>
	public static readonly StanzaRule UseBlockBodyForMultiLineMember = new(
		Descriptor: DiagnosticDescriptors.UseBlockBodyForMultiLineMember,
		Kinds: [SyntaxKind.ArrowExpressionClause],
		DefersTo: [DiagnosticDescriptors.CollapseEmptyBlocks]
	);

	/// <summary>Writes a block body for a multi-line value, waiting for the collapse of an empty block.</summary>
	public static readonly StanzaRule UseBlockBodyForMultiLineValueMember = new(
		Descriptor: DiagnosticDescriptors.UseBlockBodyForMultiLineValueMember,
		Kinds: [SyntaxKind.ArrowExpressionClause],
		DefersTo: [DiagnosticDescriptors.CollapseEmptyBlocks]
	);

	public static readonly StanzaRule SeparateSlashOfSelfClosingTag = new(
		Descriptor: DiagnosticDescriptors.SeparateSlashOfSelfClosingTag,
		Pair: s_selfClosingSlash
	);

	public static readonly StanzaRule KeepSlashOfSelfClosingTagTight = new(
		Descriptor: DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight,
		Pair: s_selfClosingSlash
	);

	public static readonly StanzaRule AddTrailingPatternComma = new(
		Descriptor: DiagnosticDescriptors.AddTrailingPatternComma,
		Kinds: StanzaKinds.TrailingPatternCommaKinds,
		Pair: s_trailingPatternCommas
	);

	public static readonly StanzaRule RemoveTrailingPatternComma = new(
		Descriptor: DiagnosticDescriptors.RemoveTrailingPatternComma,
		Kinds: StanzaKinds.TrailingPatternCommaKinds,
		Pair: s_trailingPatternCommas
	);

	public static readonly StanzaRule AddTrailingComma = new(
		Descriptor: DiagnosticDescriptors.AddTrailingComma,
		Kinds: StanzaKinds.TrailingCommaKinds,
		Pair: s_trailingCommas
	);

	public static readonly StanzaRule RemoveTrailingComma = new(
		Descriptor: DiagnosticDescriptors.RemoveTrailingComma,
		Kinds: StanzaKinds.TrailingCommaKinds,
		Pair: s_trailingCommas
	);

	/// <summary>Owns no gap, but the layout rules defer to it, so its entry is read from here.</summary>
	public static readonly StanzaRule OrderElementsOfDocumentationList = new(Descriptor: DiagnosticDescriptors.OrderElementsOfDocumentationList);

	/// <summary>Owns no gap, but waits for the list order rule, so its deferral is read from here.</summary>
	public static readonly StanzaRule LayOutDocumentationComment = new(
		Descriptor: DiagnosticDescriptors.LayOutDocumentationComment,
		DefersTo: [DiagnosticDescriptors.OrderElementsOfDocumentationList]
	);

	/// <summary>Owns no gap, but waits for the list order rule, so its deferral is read from here.</summary>
	public static readonly StanzaRule MarkDocumentationParagraphs = new(
		Descriptor: DiagnosticDescriptors.MarkDocumentationParagraphs,
		DefersTo: [DiagnosticDescriptors.OrderElementsOfDocumentationList]
	);

	/// <summary>Owns no gap, but defers to the paragraph rule, so its deferral is read from here.</summary>
	public static readonly StanzaRule RemoveDocumentationPadding = new(
		Descriptor: DiagnosticDescriptors.RemoveDocumentationPadding,
		DefersTo: [DiagnosticDescriptors.MarkDocumentationParagraphs]
	);

	/// <summary>Owns no gap, but defers to the other layout rules, so its entry is read.</summary>
	public static readonly StanzaRule LayOutItemsOfDocumentationList = new(
		Descriptor: DiagnosticDescriptors.LayOutItemsOfDocumentationList,

		DefersTo:
		[
			DiagnosticDescriptors.LayOutDocumentationComment,
			DiagnosticDescriptors.MarkDocumentationParagraphs,
			DiagnosticDescriptors.OrderElementsOfDocumentationList,
		]
	);

	/// <summary>Spaces the slash of the element it writes as the pair chose, so it defers to the tight half.</summary>
	public static readonly StanzaRule MarkLanguageKeywords = new(
		Descriptor: DiagnosticDescriptors.MarkLanguageKeywords,
		DefersTo: [DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight]
	);

	/// <summary>Spaces the slash of the element it writes as the pair chose, so it defers to the tight half.</summary>
	public static readonly StanzaRule WriteEmptyElementAsSelfClosingTag = new(
		Descriptor: DiagnosticDescriptors.WriteEmptyElementAsSelfClosingTag,
		DefersTo: [DiagnosticDescriptors.KeepSlashOfSelfClosingTagTight]
	);

	/// <summary>Names the arguments of a call, so the rule that names the literals defers to it.</summary>
	/// <remarks>
	/// Under <c>allow</c>, an identifier that carries the name of its parameter stays as written.
	/// </remarks>
	public static readonly StanzaRule NameArgumentsOfCall = new(Descriptor: DiagnosticDescriptors.NameArgumentsOfCall, Kinds: StanzaKinds.CallKinds);

	/// <summary>Names the literals of a call, and leaves a call that the rule naming its arguments reports.</summary>
	/// <remarks>
	/// Below C# 7.2 it also names every argument after the first literal, where none may stay positional.
	/// </remarks>
	public static readonly StanzaRule NameLiteralArgumentsOfCall = new(
		Descriptor: DiagnosticDescriptors.NameLiteralArgumentsOfCall,
		Kinds: StanzaKinds.CallKinds,
		DefersTo: [DiagnosticDescriptors.NameArgumentsOfCall]
	);

	/// <summary>Braces a chain with a multi-line branch, so the rules that rewrite a chain wait for it.</summary>
	/// <remarks>
	/// It waits for the collapse of an empty block that alone makes the chain multi-line.
	/// </remarks>
	public static readonly StanzaRule UseBracesConsistently = new(
		Descriptor: DiagnosticDescriptors.UseBracesConsistently,
		Kinds: StanzaKinds.BraceStatementKinds,
		DefersTo: [DiagnosticDescriptors.CollapseEmptyBlocks]
	);

	/// <summary>Joins an empty block to the line of its header with the gaps the multi-line rules ask.</summary>
	public static readonly StanzaRule CollapseEmptyBlocks = new(
		Descriptor: DiagnosticDescriptors.CollapseEmptyBlocks,
		Kinds: StanzaKinds.EmptyBlockKinds,

		DefersTo:
		[
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateCheckedStanza,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateMultiLineAccessors,
			DiagnosticDescriptors.SeparateMultiLineSwitchSections,
			DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms,
			DiagnosticDescriptors.SeparateMultiLineInitializerMembers,
			DiagnosticDescriptors.SeparateMultiLineCollectionElements,
			DiagnosticDescriptors.SeparateMultiLineArguments,
			DiagnosticDescriptors.SeparateMultiLineDeclarators,
		]
	);

	/// <summary>Moves the body of an else out after the braces rule, with the gaps the multi-line rule asks.</summary>
	public static readonly StanzaRule RemoveElseAfterJump = new(
		Descriptor: DiagnosticDescriptors.RemoveElseAfterJump,
		Kinds: [SyntaxKind.IfStatement],
		DefersTo: [DiagnosticDescriptors.UseBracesConsistently, DiagnosticDescriptors.SeparateMultiLineConstructs]
	);

	/// <summary>Merges two nested conditions after the braces rule, with the gaps the multi-line rule asks.</summary>
	public static readonly StanzaRule MergeNestedIfStatements = new(
		Descriptor: DiagnosticDescriptors.MergeNestedIfStatements,
		Kinds: [SyntaxKind.IfStatement],
		DefersTo: [DiagnosticDescriptors.UseBracesConsistently, DiagnosticDescriptors.SeparateMultiLineConstructs]
	);

	public static readonly StanzaRule UsePatternForNullCheck = new(
		Descriptor: DiagnosticDescriptors.UsePatternForNullCheck,
		Kinds: [SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression],
		Pair: s_nullChecks
	);

	public static readonly StanzaRule UseEqualityOperatorForNullCheck = new(
		Descriptor: DiagnosticDescriptors.UseEqualityOperatorForNullCheck,
		Kinds: [SyntaxKind.IsPatternExpression],
		Pair: s_nullChecks
	);

	public static readonly ImmutableArray<StanzaRule> All =
	[
		NameArgumentsOfCall,
		NameLiteralArgumentsOfCall,
		UseBracesConsistently,
		CollapseEmptyBlocks,
		RemoveElseAfterJump,
		MergeNestedIfStatements,
		UsePatternForNullCheck,
		UseEqualityOperatorForNullCheck,
		SeparateDeclarationRuns,
		SeparateInvocationRuns,
		SeparateAssertionRuns,
		SeparateAwaitRuns,
		SeparateEventSubscriptionRuns,
		SeparateAssignmentRuns,
		SeparateYieldRuns,
		SeparateLocalFunctionRuns,
		SeparateMemberGroups,
		SeparateModifierGroups,
		SeparateSameTypeDeclarationRuns,
		SeparateMultiLineConstructs,
		KeepTwoUnitsOfContainerTogether,
		GatherRunOfLooseStatements,
		GatherRunOfLooseMembers,
		KeepRunOfStatementsTogether,
		KeepRunOfMembersTogether,
		SeparateCommentedSibling,
		SeparateDocumentedSibling,
		SeparateJumpStatement,
		SeparateBaseCall,
		SeparateGuardClauses,
		SeparateCheckedStanza,
		SeparateNarrowingAssertionStanza,
		SeparateReceiverGroups,
		CollapseExtraBlankLines,
		ResetBlankLines,
		KeepGuardClausesTogether,
		KeepGuardWithBinding,
		KeepAccumulatorWithLoop,
		KeepJumpWithBinding,
		KeepNarrowingAssertionWithBinding,
		KeepInitializationWithCalls,
		KeepReceiverGroupTogether,
		KeepBackingFieldWithProperty,
		KeepDependentBindingsTogether,
		SeparateImportSection,
		SeparateImportGroups,
		SeparateFileScopedNamespace,
		SeparateFileHeader,
		SeparateRegionMarker,
		SeparateConditionalBlock,
		SeparateSuppressionBlock,
		SeparateMultiLineAccessors,
		KeepMultiLineAccessorsTogether,
		KeepSingleLineAccessorsTogether,
		SeparateMultiLineSwitchSections,
		KeepMultiLineSwitchSectionsTogether,
		KeepSingleLineSwitchSectionsTogether,
		SeparateMultiLineSwitchExpressionArms,
		KeepMultiLineSwitchExpressionArmsTogether,
		KeepSingleLineSwitchExpressionArmsTogether,
		SeparateMultiLineInitializerMembers,
		KeepMultiLineInitializerMembersTogether,
		KeepSingleLineInitializerMembersTogether,
		SeparateMultiLineCollectionElements,
		KeepMultiLineCollectionElementsTogether,
		KeepSingleLineCollectionElementsTogether,
		SeparateMultiLineArguments,
		KeepMultiLineArgumentsTogether,
		KeepSingleLineArgumentsTogether,
		SeparateMultiLineParameters,
		KeepMultiLineParametersTogether,
		KeepSingleLineParametersTogether,
		SeparateMultiLineDeclarators,
		KeepMultiLineDeclaratorsTogether,
		KeepSingleLineDeclaratorsTogether,
		SeparateClauseKeywords,
		KeepClauseKeywordsAdjacent,
		RemoveBracePadding,
		RemoveSwitchLabelPadding,
		SeparateMultiLineMarkupElements,
		KeepMultiLineMarkupElementsTogether,
		KeepSingleLineMarkupElementsTogether,
		CollapseExtraBlankLinesBetweenMarkupElements,
		SeparateCommentedMarkupElement,
		RemoveMarkupElementPadding,
		SeparateSlashOfSelfClosingMarkupElement,
		KeepSlashOfSelfClosingMarkupElementTight,
		WriteEmptyMarkupElementAsSelfClosingTag,
		KeepAttributeWithDeclaration,
		JoinNeighboringAttributeLists,
		SplitAttributeList,
		KeepDocumentationCommentWithDeclaration,
		KeepArrowOnSignatureLine,
		PutArrowOnLineAfterSignature,
		BreakExpressionOffSignatureLine,
		UseExpressionBodyForSingleLineMember,
		UseExpressionBodyForSingleLineValueMember,
		UseBlockBodyForMultiLineMember,
		UseBlockBodyForMultiLineValueMember,
		SeparateSlashOfSelfClosingTag,
		KeepSlashOfSelfClosingTagTight,
		AddTrailingPatternComma,
		RemoveTrailingPatternComma,
		AddTrailingComma,
		RemoveTrailingComma,
		LayOutDocumentationComment,
		MarkDocumentationParagraphs,
		RemoveDocumentationPadding,
		LayOutItemsOfDocumentationList,
		OrderElementsOfDocumentationList,
		MarkLanguageKeywords,
		WriteEmptyElementAsSelfClosingTag,
	];

	private static readonly ImmutableDictionary<string, StanzaRule> s_byId = All.ToImmutableDictionary(
		static rule => rule.Descriptor.Id,
		StringComparer.Ordinal
	);

	/// <summary>Gets the rule that owns the runs of a family.</summary>
	public static DiagnosticDescriptor GetRunRule(RunFamily family)
	{
		foreach ((RunFamily runFamily, DiagnosticDescriptor rule) in RunRules)
		{
			if (runFamily == family)
				return rule;
		}

		throw new ArgumentOutOfRangeException(nameof(family), family, message: null);
	}

	private static StanzaRule BuildRunRule(RunFamily family)
	{
		DiagnosticDescriptor descriptor = GetRunRule(family);
		int index = s_runDescriptors.IndexOf(descriptor);
		IEnumerable<(RunFamily Family, DiagnosticDescriptor Rule)> later = RunRules.Skip(index + 1);

		// Each earlier rule owns its borders. Among later rules, only the kind switches and invocation receivers change this read.
		return new StanzaRule(
			Descriptor: descriptor,
			Fix: GapFix.SiblingInsertion,
			Kinds: StanzaKinds.ContainerKinds,

			DefersTo:
			[
				DiagnosticDescriptors.SeparateMultiLineConstructs,
				DiagnosticDescriptors.SeparateImportSection,
				DiagnosticDescriptors.SeparateRegionMarker,
				DiagnosticDescriptors.SeparateConditionalBlock,
				DiagnosticDescriptors.SeparateSuppressionBlock,
				.. s_runDescriptors.Take(index),
				DiagnosticDescriptors.SeparateCommentedSibling,
				DiagnosticDescriptors.SeparateDocumentedSibling,
				DiagnosticDescriptors.SeparateBaseCall,
			],

			Reads:
			[
				DiagnosticDescriptors.SeparateCheckedStanza,
				DiagnosticDescriptors.SeparateNarrowingAssertionStanza,

				.. later
					.Where(static entry => entry.Family is RunFamily.Await or RunFamily.Yield or RunFamily.LocalFunction)
					.Select(static entry => entry.Rule),

				DiagnosticDescriptors.SeparateReceiverGroups,
				DiagnosticDescriptors.KeepReceiverGroupTogether,
				.. later.Where(static entry => entry.Family == RunFamily.Invocation).Select(static entry => entry.Rule),
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
				DiagnosticDescriptors.KeepRunOfMembersTogether,
			]
		);
	}

	public static StanzaRule? Find(string ruleId) => s_byId.TryGetValue(ruleId, out StanzaRule? rule) ? rule : null;

	/// <summary>Gets the entry of a rule, or throws when the registry has none.</summary>
	public static StanzaRule Get(DiagnosticDescriptor descriptor) =>
		Find(descriptor.Id) ?? throw new InvalidOperationException($"{descriptor.Id} has no entry in StanzaRules.");

	/// <summary>
	/// Builds a markup pair whose default half the engine's rule table names, so the tool and the analyzer agree.
	/// </summary>
	private static RulePair ReadMarkupPair(DiagnosticDescriptor first, DiagnosticDescriptor second) =>
		new(First: first, Second: second, DefaultHalf: MarkupRuleTable.Find(first.Id) is { IsDefaultHalf: true } ? first : second);
}
