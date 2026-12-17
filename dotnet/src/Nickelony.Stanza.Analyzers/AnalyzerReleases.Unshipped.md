; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|----------------------------------------------------------
ZA0001  | Stanza.Layout | Disabled | Separate multi-line constructs.
ZA0002  | Stanza.Layout | Disabled | Separate declaration runs.
ZA0003  | Stanza.Layout | Disabled | Separate same-type declaration runs.
ZA0004  | Stanza.Layout | Disabled | Separate invocation runs.
ZA0005  | Stanza.Layout | Disabled | Separate assertion runs.
ZA0006  | Stanza.Layout | Disabled | Separate await runs.
ZA0007  | Stanza.Layout | Disabled | Separate yield runs.
ZA0008  | Stanza.Layout | Disabled | Separate event subscription runs.
ZA0009  | Stanza.Layout | Disabled | Separate assignment runs.
ZA0010  | Stanza.Layout | Disabled | Separate receiver groups.
ZA0011  | Stanza.Layout | Disabled | Separate local function runs.
ZA0012  | Stanza.Layout | Disabled | Separate the guard clauses.
ZA0013  | Stanza.Layout | Disabled | Separate a jump statement.
ZA0014  | Stanza.Layout | Disabled | Separate the base call.
ZA0015  | Stanza.Layout | Info     | Separate a documented sibling.
ZA0016  | Stanza.Layout | Disabled | Separate a commented sibling.
ZA0017  | Stanza.Layout | Disabled | Separate member groups.
ZA0018  | Stanza.Layout | Disabled | Separate modifier groups.
ZA0019  | Stanza.Layout | Info     | Separate the import section.
ZA0020  | Stanza.Layout | Disabled | Separate the import groups.
ZA0021  | Stanza.Layout | Info     | Separate the file-scoped namespace.
ZA0022  | Stanza.Layout | Disabled | Separate the file header.
ZA0023  | Stanza.Layout | Disabled | Separate a checked stanza.
ZA0024  | Stanza.Layout | Disabled | Separate a narrowing assertion stanza.
ZA0051  | Stanza.Layout | Info     | Collapse extra blank lines.
ZA0052  | Stanza.Layout | Disabled | Gather a run of loose statements.
ZA0053  | Stanza.Layout | Disabled | Gather a run of loose members.
ZA0054  | Stanza.Layout | Disabled | Keep the two units of a container together.
ZA0055  | Stanza.Layout | Disabled | Keep a run of statements together.
ZA0056  | Stanza.Layout | Disabled | Keep a run of members together.
ZA0057  | Stanza.Layout | Disabled | Keep guard clauses together.
ZA0058  | Stanza.Layout | Disabled | Keep a guard with its binding.
ZA0059  | Stanza.Layout | Disabled | Keep a jump with its binding.
ZA0060  | Stanza.Layout | Disabled | Keep a narrowing assertion with its binding.
ZA0061  | Stanza.Layout | Disabled | Keep dependent bindings together.
ZA0062  | Stanza.Layout | Disabled | Keep an initialization with its calls.
ZA0063  | Stanza.Layout | Disabled | Keep an accumulator with its loop.
ZA0064  | Stanza.Layout | Disabled | Keep a receiver group together.
ZA0065  | Stanza.Layout | Disabled | Keep a backing field with its property.
ZA0099  | Stanza.Layout | Disabled | Reset blank lines.
ZA0101  | Stanza.Layout | Disabled | Separate multi-line accessors.
ZA0102  | Stanza.Layout | Disabled | Keep multi-line accessors together.
ZA0103  | Stanza.Layout | Disabled | Keep single-line accessors together.
ZA0111  | Stanza.Layout | Disabled | Separate multi-line switch sections.
ZA0112  | Stanza.Layout | Disabled | Keep multi-line switch sections together.
ZA0113  | Stanza.Layout | Disabled | Keep single-line switch sections together.
ZA0121  | Stanza.Layout | Disabled | Separate multi-line switch expression arms.
ZA0122  | Stanza.Layout | Disabled | Keep multi-line switch expression arms together.
ZA0123  | Stanza.Layout | Disabled | Keep single-line switch expression arms together.
ZA0131  | Stanza.Layout | Disabled | Separate multi-line initializer members.
ZA0132  | Stanza.Layout | Disabled | Keep multi-line initializer members together.
ZA0133  | Stanza.Layout | Disabled | Keep single-line initializer members together.
ZA0141  | Stanza.Layout | Disabled | Separate multi-line collection elements.
ZA0142  | Stanza.Layout | Disabled | Keep multi-line collection elements together.
ZA0143  | Stanza.Layout | Disabled | Keep single-line collection elements together.
ZA0151  | Stanza.Layout | Disabled | Separate multi-line arguments.
ZA0152  | Stanza.Layout | Disabled | Keep multi-line arguments together.
ZA0153  | Stanza.Layout | Disabled | Keep single-line arguments together.
ZA0161  | Stanza.Layout | Disabled | Separate multi-line parameters.
ZA0162  | Stanza.Layout | Disabled | Keep multi-line parameters together.
ZA0163  | Stanza.Layout | Disabled | Keep single-line parameters together.
ZA0171  | Stanza.Layout | Disabled | Separate multi-line declarators.
ZA0172  | Stanza.Layout | Disabled | Keep multi-line declarators together.
ZA0173  | Stanza.Layout | Disabled | Keep single-line declarators together.
ZA0196  | Stanza.Style | Disabled | Add a trailing pattern comma.
ZA0197  | Stanza.Style | Disabled | Remove the trailing pattern comma.
ZA0198  | Stanza.Style | Info     | Add a trailing comma.
ZA0199  | Stanza.Style | Disabled | Remove the trailing comma.
ZA0201  | Stanza.Layout | Disabled | Separate clause keywords.
ZA0202  | Stanza.Layout | Info     | Keep clause keywords adjacent.
ZA0203  | Stanza.Layout | Info     | Remove brace padding.
ZA0204  | Stanza.Layout | Info     | Remove switch label padding.
ZA0205  | Stanza.Layout | Disabled | Collapse empty blocks.
ZA0206  | Stanza.Style | Info     | Use braces consistently.
ZA0207  | Stanza.Style | Disabled | Remove redundant braces.
ZA0301  | Stanza.Style | Disabled | Use a block body for a multi-line member.
ZA0302  | Stanza.Style | Disabled | Use an expression body for a single-line member.
ZA0303  | Stanza.Style | Disabled | Use a block body for a multi-line value member.
ZA0304  | Stanza.Style | Disabled | Use an expression body for a single-line value member.
ZA0305  | Stanza.Style | Disabled | Break the expression off the signature line.
ZA0306  | Stanza.Style | Disabled | Keep the arrow on the signature line.
ZA0307  | Stanza.Style | Disabled | Put the arrow on the line after the signature.
ZA0401  | Stanza.Layout | Disabled | Separate a region marker.
ZA0402  | Stanza.Layout | Disabled | Separate a conditional block.
ZA0403  | Stanza.Layout | Disabled | Separate a suppression block.
ZA0404  | Stanza.Layout | Disabled | Remove directive block padding.
ZA0405  | Stanza.Layout | Disabled | Name the closing region directive.
ZA0406  | Stanza.Layout | Disabled | Name the closing conditional directive.
ZA0407  | Stanza.Layout | Disabled | Remove empty regions.
ZA0501  | Stanza.Style | Disabled | Name the arguments of a call.
ZA0502  | Stanza.Style | Disabled | Name the literal arguments of a call.
ZA0503  | Stanza.Style | Disabled | Remove a redundant argument name.
ZA0601  | Stanza.Style | Disabled | Remove the else after a jump.
ZA0602  | Stanza.Style | Disabled | Merge nested if statements.
ZA0651  | Stanza.Style | Info     | Use a pattern for a null check.
ZA0652  | Stanza.Style | Disabled | Use an equality operator for a null check.
ZA0701  | Stanza.Layout | Info     | Keep an attribute with its declaration.
ZA0702  | Stanza.Layout | Disabled | Join neighboring attribute lists.
ZA0703  | Stanza.Layout | Disabled | Split an attribute list.
ZA0901  | Stanza.Layout | Disabled | Lay out a documentation comment.
ZA0902  | Stanza.Layout | Disabled | Mark documentation paragraphs.
ZA0903  | Stanza.Layout | Disabled | Remove documentation padding.
ZA0904  | Stanza.Layout | Disabled | Lay out the items of a documentation list.
ZA0905  | Stanza.Layout | Info     | Keep a documentation comment with its declaration.
ZA0906  | Stanza.Layout | Info     | Collapse the whitespace inside a tag.
ZA0907  | Stanza.Layout | Disabled | Separate the slash of a self-closing tag.
ZA0908  | Stanza.Layout | Disabled | Keep the slash of a self-closing tag tight.
ZA0909  | Stanza.Layout | Disabled | Write an empty element as a self-closing tag.
ZA0910  | Stanza.Layout | Disabled | Capitalize the documentation text.
ZA0911  | Stanza.Layout | Disabled | End the documentation text with a period.
ZA0912  | Stanza.Layout | Disabled | Mark the language keywords.
ZA0913  | Stanza.Layout | Disabled | Order the elements of a documentation comment.
ZA0914  | Stanza.Layout | Disabled | Order the elements of a documentation list.
ZA0951  | Stanza.Layout | Disabled | Separate a single-line comment marker from its text.
ZA0952  | Stanza.Layout | Disabled | Separate a delimited comment marker from its text.
ZA0953  | Stanza.Layout | Info     | Separate a trailing comment from the code.
ZA1001  | Stanza.Limits | Disabled | Shorten a long line.
ZA1002  | Stanza.Limits | Disabled | Shorten a long member.
ZA1003  | Stanza.Limits | Disabled | Shorten a long parameter list.
ZA1004  | Stanza.Limits | Disabled | Flatten deeply nested code.
ZA1005  | Stanza.Limits | Disabled | Shorten a long condition.
ZA1006  | Stanza.Limits | Disabled | Break up a long else-if chain.
ZA1007  | Stanza.Limits | Disabled | Break up a long ternary chain.
ZA1101  | Stanza.Configuration | Warning  | Use a known Stanza key.
ZA1102  | Stanza.Configuration | Warning  | Use a valid Stanza value.
ZA1103  | Stanza.Configuration | Info     | Report the survey counts.
ZA2001  | Stanza.Layout | Disabled | Separate multi-line markup elements.
ZA2002  | Stanza.Layout | Disabled | Keep multi-line markup elements together.
ZA2003  | Stanza.Layout | Disabled | Keep single-line markup elements together.
ZA2004  | Stanza.Layout | Disabled | Separate a commented markup element.
ZA2005  | Stanza.Layout | Disabled | Remove markup element padding.
ZA2006  | Stanza.Layout | Disabled | Collapse extra blank lines between markup elements.
ZA2007  | Stanza.Layout | Disabled | Separate a markup comment marker from its text.
ZA2008  | Stanza.Layout | Disabled | Separate the slash of a self-closing markup element.
ZA2009  | Stanza.Layout | Disabled | Keep the slash of a self-closing markup element tight.
ZA2010  | Stanza.Layout | Disabled | Write an empty markup element as a self-closing tag.
