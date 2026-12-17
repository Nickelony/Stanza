using System;
using Nickelony.Stanza.Markup.Core.DocComments;

namespace Nickelony.Stanza.Markup.Core.Options;

/// <summary>The names the closed keys take, each held once next to <see cref="OptionKeys"/>.</summary>
/// <remarks>
/// The readers, the tool's checks and their warnings all read these, so a new name is one edit.
/// </remarks>
internal static class OptionValues
{
	/// <summary>The switch names of <see cref="OptionKeys.MarkupEnabled"/>, <c>root</c> and <c>csharp_*</c>.</summary>
	public static readonly OptionChoice<bool> Boolean = new(("true", true), ("false", false));

	public static readonly (string Name, MarkupPolicy Value) XmlProfile = ("xml", new MarkupPolicy(ContainersOnly: false, KeepsHtmlEndTags: true));
	public static readonly (string Name, MarkupPolicy Value) MsBuildProfile = ("msbuild", new MarkupPolicy(ContainersOnly: true));
	public static readonly (string Name, MarkupPolicy Value) SlnxProfile = ("slnx", new MarkupPolicy(ContainersOnly: true));

	public static readonly (string Name, MarkupPolicy Value) XamlProfile = (
		"xaml",
		new MarkupPolicy(ContainersOnly: true, SkipsPropertyElements: true)
	);

	public static readonly OptionChoice<MarkupPolicy> MarkupProfile = new(XmlProfile, MsBuildProfile, SlnxProfile, XamlProfile);

	/// <summary>Whether <see cref="OptionKeys.MarkupScope"/> limits the rules to containers.</summary>
	public static readonly OptionChoice<bool> MarkupScope = new(("containers", true), ("all", false));

	/// <summary>
	/// Whether <see cref="OptionKeys.MarkupDocReprint"/> reprints the members, and with which clean-ups.
	/// </summary>
	public static readonly OptionChoice<DocReprint> MarkupDocReprint = new(
		("members", DocReprint.Members),
		("cleanup", DocReprint.Cleanup),
		("off", DocReprint.Off)
	);

	/// <summary>Which documentation elements <see cref="OptionKeys.DocBlockElements"/> gives a block form.</summary>
	public static readonly OptionChoice<DocBlockElements> DocBlockElements = new(
		("minimal", DocComments.DocBlockElements.Minimal),
		("sections", DocComments.DocBlockElements.Sections),
		("all", DocComments.DocBlockElements.All)
	);

	/// <summary>Whether <see cref="OptionKeys.DocTextIndent"/> indents nested text.</summary>
	public static readonly OptionChoice<bool> DocTextIndent = new(("nested", true), ("aligned", false));

	/// <summary>The name the two indent keys take beside a count, which indents with a tab per level.</summary>
	public const string IndentTab = "tab";

	/// <summary>Which parts of a member make it multi-line for <see cref="OptionKeys.MultiLineMemberPart"/>.</summary>
	public static readonly OptionChoice<MultiLineMemberPart> MultiLineMemberPart = new(
		("body", Options.MultiLineMemberPart.Body),
		("signature", Options.MultiLineMemberPart.Signature),
		("both", Options.MultiLineMemberPart.Both),
		("either", Options.MultiLineMemberPart.Either)
	);

	/// <summary>Which raw string literals <see cref="OptionKeys.MarkupLiterals"/> has the markup rules read.</summary>
	public static readonly OptionChoice<MarkupLiteralReading> MarkupLiterals = new(
		("marked", MarkupLiteralReading.Marked),
		("all", MarkupLiteralReading.All),
		("off", MarkupLiteralReading.Off)
	);

	/// <summary>Whether <see cref="OptionKeys.NamedArgumentMatch"/> lets a matching argument stay unnamed.</summary>
	public static readonly OptionChoice<bool> NamedArgumentMatch = new(("allow", true), ("require", false));

	/// <summary>Whether <see cref="OptionKeys.NamedArgumentLiterals"/> names more than the booleans.</summary>
	public static readonly OptionChoice<bool> NamedArgumentLiterals = new(("keywords", true), ("bool", false));

	/// <summary>How <see cref="OptionKeys.NamedArgumentCase"/> compares an identifier with a name.</summary>
	public static readonly OptionChoice<StringComparison> NamedArgumentCase = new(
		("sensitive", StringComparison.Ordinal),
		("insensitive", StringComparison.OrdinalIgnoreCase)
	);

	/// <summary>Whether <see cref="OptionKeys.AssignmentTargets"/> splits a run by target kind.</summary>
	public static readonly OptionChoice<bool> AssignmentTargets = new(("merge", false), ("split", true));

	/// <summary>Whether <see cref="OptionKeys.DeclarationShapes"/> splits a run by deconstruction.</summary>
	public static readonly OptionChoice<bool> DeclarationShapes = new(("merge", false), ("split", true));

	/// <summary>Whether <see cref="OptionKeys.DeclarationTyping"/> splits a run by its typing.</summary>
	public static readonly OptionChoice<bool> DeclarationTyping = new(("merge", false), ("split", true));

	/// <summary>Whether <see cref="OptionKeys.LocalFunctionModifiers"/> splits a run by <c>static</c>.</summary>
	public static readonly OptionChoice<bool> LocalFunctionModifiers = new(("merge", false), ("split", true));

	/// <summary>Whether <see cref="OptionKeys.ReceiverComparison"/> compares the whole direct receiver path.</summary>
	public static readonly OptionChoice<bool> ReceiverComparison = new(("root", false), ("path", true));

	/// <summary>Which gaps beside base calls <see cref="OptionKeys.BaseCallGaps"/> separates.</summary>
	public static readonly OptionChoice<BaseCallGaps> BaseCallGaps = new(
		("both", Options.BaseCallGaps.Both),
		("opening", Options.BaseCallGaps.Opening),
		("closing", Options.BaseCallGaps.Closing)
	);

	public static readonly OptionChoice<ReturnGaps> ReturnGaps = new(
		("multiline", Options.ReturnGaps.MultiLine),
		("multiline_or_unrelated", Options.ReturnGaps.MultiLineOrUnrelated),
		("unrelated", Options.ReturnGaps.Unrelated)
	);

	/// <summary>Whether <see cref="OptionKeys.RegionPadding"/> pads a region.</summary>
	public static readonly OptionChoice<bool> RegionPadding = new(("padded", true), ("tight", false));

	/// <summary>Whether <see cref="OptionKeys.ConditionalBlockPadding"/> pads a conditional block.</summary>
	public static readonly OptionChoice<bool> ConditionalBlockPadding = new(("padded", true), ("tight", false));

	/// <summary>Whether <see cref="OptionKeys.SuppressionBlockPadding"/> pads a suppression block.</summary>
	public static readonly OptionChoice<bool> SuppressionBlockPadding = new(("padded", true), ("tight", false));

	/// <summary>
	/// Whether <see cref="OptionKeys.CommentedSiblingScope"/> takes in the elements of a delimited list.
	/// </summary>
	public static readonly OptionChoice<bool> CommentedSiblingScope = new(("all", true), ("blocks", false));
}
