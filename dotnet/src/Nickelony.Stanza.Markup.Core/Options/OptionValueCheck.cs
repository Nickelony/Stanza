using System.Text.RegularExpressions;

namespace Nickelony.Stanza.Markup.Core.Options;

/// <summary>Checks the effective values in C# and the subset that the markup tool reads.</summary>
internal static class OptionValueCheck
{
	/// <summary>The characters of a line, key, value or glob that a warning quotes.</summary>
	private const int MaxQuotedLength = 200;

	public static string ToQuoted(string text)
	{
		if (text.Length <= MaxQuotedLength)
			return text;

		// A cut between the halves of a surrogate pair would leave a character no encoding can write.
		int length = char.IsHighSurrogate(text[MaxQuotedLength - 1]) ? MaxQuotedLength - 1 : MaxQuotedLength;

		return $"{text.Substring(0, length)}...";
	}

	public static string? FindProblem(string key, string value)
	{
		return key switch
		{
			OptionKeys.AssertionRoots or OptionKeys.GuardRoots or OptionKeys.ReceiverRoots => CheckRoots(key, value),

			OptionKeys.FormatReportOnly => OptionList.FindInvalidId(OptionList.Read(key, value)) is { } bad
				? $"'{ToQuoted(bad)}' is not a diagnostic ID such as ZA0206 or CA1822"
				: null,

			OptionKeys.CommentBannerMinRun
			or OptionKeys.MaxBlankLines
			or OptionKeys.MaxElseIfBranches
			or OptionKeys.MaxLogicalOperators
			or OptionKeys.MaxLooseRunSize
			or OptionKeys.MaxMemberStatements
			or OptionKeys.MaxNestingDepth
			or OptionKeys.MaxParameters
			or OptionKeys.MaxTernaryOperators
			or OptionKeys.MinLinesToNameEndif
			or OptionKeys.NamedArgumentMinArguments => CheckCount(key, value),

			OptionKeys.Survey => CheckChoice(OptionValues.Boolean, value),
			OptionKeys.MarkupLiterals => CheckChoice(OptionValues.MarkupLiterals, value),
			OptionKeys.AssignmentTargets => CheckChoice(OptionValues.AssignmentTargets, value),
			OptionKeys.ReturnGaps => CheckChoice(OptionValues.ReturnGaps, value),
			OptionKeys.BaseCallGaps => CheckChoice(OptionValues.BaseCallGaps, value),
			OptionKeys.DeclarationShapes => CheckChoice(OptionValues.DeclarationShapes, value),
			OptionKeys.DeclarationTyping => CheckChoice(OptionValues.DeclarationTyping, value),
			OptionKeys.LocalFunctionModifiers => CheckChoice(OptionValues.LocalFunctionModifiers, value),
			OptionKeys.ReceiverComparison => CheckChoice(OptionValues.ReceiverComparison, value),
			OptionKeys.RegionPadding => CheckChoice(OptionValues.RegionPadding, value),
			OptionKeys.ConditionalBlockPadding => CheckChoice(OptionValues.ConditionalBlockPadding, value),
			OptionKeys.SuppressionBlockPadding => CheckChoice(OptionValues.SuppressionBlockPadding, value),
			OptionKeys.CommentedSiblingScope => CheckChoice(OptionValues.CommentedSiblingScope, value),
			OptionKeys.MultiLineMemberPart => CheckChoice(OptionValues.MultiLineMemberPart, value),
			OptionKeys.NamedArgumentMatch => CheckChoice(OptionValues.NamedArgumentMatch, value),
			OptionKeys.NamedArgumentCase => CheckChoice(OptionValues.NamedArgumentCase, value),
			OptionKeys.NamedArgumentLiterals => CheckChoice(OptionValues.NamedArgumentLiterals, value),
			_ => FindMarkupProblem(key, value),
		};
	}

	private static string? CheckChoice<T>(OptionChoice<T> choice, string value)
		where T : struct => choice.Names(value) ? null : $"{choice.DescribeNeither()}, so the default applies";

	/// <summary>The rules compare single identifier names, including the value text of an escaped keyword.</summary>
	private static string? CheckRoots(string key, string value)
	{
		foreach (string name in OptionList.Read(key, value))
		{
			if (key == OptionKeys.ReceiverRoots && name == "*")
				continue;

			if (!s_root.IsMatch(name))
				return $"'{ToQuoted(name)}' is not a single name, so it matches no root";
		}

		return null;
	}

	private static readonly Regex s_root = new(@"\A[_\p{L}\p{Nl}][\p{L}\p{Nl}\p{Mn}\p{Mc}\p{Nd}\p{Pc}\p{Cf}]*\z", RegexOptions.CultureInvariant);

	public static string? FindMarkupProblem(string key, string value)
	{
		return key switch
		{
			OptionKeys.MarkupEnabled => OptionValues.Boolean.Names(value)
				? null
				: $"{OptionValues.Boolean.DescribeNeither()}, so the file stays in the run",

			OptionKeys.MarkupScope => OptionValues.MarkupScope.Names(value)
				? null
				: $"{OptionValues.MarkupScope.DescribeNeither()}, so the profile's own scope is used",

			OptionKeys.MarkupProfile => OptionValues.MarkupProfile.Names(value) ? null : "not a profile name, so the key is ignored",
			OptionKeys.MarkupMaxBlankLines => CheckCount(key, value),

			OptionKeys.MarkupDocReprint => OptionValues.MarkupDocReprint.Names(value)
				? null
				: $"{OptionValues.MarkupDocReprint.DescribeNeither()}, so the blank line rules stay in charge",

			// A width that is not a count in range is skipped, so the next key of its chain applies.
			OptionKeys.MaxLineLength or OptionKeys.DocMaxLineLength => MarkupOptionReader.TryReadCount(key, value, out _)
				? null
				: $"not a whole number from 0 to {MarkupOptionReader.GetMaxCount(key)}, so the key is ignored",

			OptionKeys.DocMinTailWords or OptionKeys.DocMinLineWords or OptionKeys.DocMaxOverflowColumns => CheckCount(key, value),

			OptionKeys.DocIndentSize => MarkupOptionReader.Names(value, OptionValues.IndentTab) || MarkupOptionReader.TryReadCount(key, value, out _)
				? null
				: $"neither '{OptionValues.IndentTab}' nor a whole number from 0 to {MarkupOptionReader.GetMaxCount(key)}, so the default applies",

			// The tab columns are read from the first of these keys with a positive count, so a value out of range is skipped.
			OptionKeys.TabWidth => MarkupOptionReader.TryReadCount(key, value, out _)
				? null
				: $"not a whole number from 0 to {MarkupOptionReader.GetMaxCount(key)}, so the key is ignored",

			OptionKeys.IndentSize => MarkupOptionReader.Names(value, OptionValues.IndentTab) || MarkupOptionReader.TryReadCount(key, value, out _)
				? null
				: $"neither '{OptionValues.IndentTab}' nor a whole number from 0 to {MarkupOptionReader.GetMaxCount(key)}, so the key is ignored",

			OptionKeys.DocBlockElements => CheckChoice(OptionValues.DocBlockElements, value),
			OptionKeys.DocTextIndent => CheckChoice(OptionValues.DocTextIndent, value),

			// A word list takes any value, so only a misspelled key can be wrong.
			OptionKeys.DocWeakLineEndWords => null,

			// An entry that is no element name, such as one with a space, matches no element.
			OptionKeys.MarkupSeparatedElements => CheckElementNames(value),

			// A word the list cannot name is skipped, and a list with none falls back to `null` alone.
			OptionKeys.DocLangwords => CheckKeywords(value),

			// An entry no first word can equal is skipped.
			OptionKeys.DocLowercaseWords => CheckLowercaseWords(value),
			_ => null,
		};
	}

	private static string? CheckKeywords(string value)
	{
		return MarkupOptionReader.FindUnlistableKeyword(value) is { } word
			? $"'{ToQuoted(word)}' is not 'null', 'true', 'false' or 'default', so it is skipped"
			: null;
	}

	private static string? CheckLowercaseWords(string value)
	{
		return MarkupOptionReader.FindUnmatchableLowercaseWord(value) is { } word
			? $"'{ToQuoted(word)}' is not a word that opens on a lowercase letter, so it is skipped"
			: null;
	}

	private static string? CheckElementNames(string value)
	{
		return MarkupOptionReader.FindInvalidElementName(value) is { } name
			? $"'{ToQuoted(name)}' is not an element name, such as 'Separator' or 'ui:Separator', so it matches no element"
			: null;
	}

	private static string? CheckCount(string key, string value)
	{
		return MarkupOptionReader.TryReadCount(key, value, out _)
			? null
			: $"not a whole number from 0 to {MarkupOptionReader.GetMaxCount(key)}, so the default applies";
	}
}
