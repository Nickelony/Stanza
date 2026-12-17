# Which rule owns which gap

Each [gap](../Terms.md) has at most one [owner](../Terms.md).
[The analyzer readme](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md) lists the rules with their tiers;
this page maps a gap to the rule that owns it.
A [report-only rule](../Terms.md) judges the shape of a statement, not a gap, so no row names it.

## Finding the owner of a gap

1. Read the ID of the diagnostic at the gap: the rule that reports it owns it,
   except that [ZA0051](rules/ZA0051-Collapse-extra-blank-lines.md) only decides how many blank lines stand there.
   A gap with no diagnostic is as its owner wants it, is a [waiting gap](#one-run-of-statements-several-owners),
   or has an [off](../Terms.md) owner.
2. Without a diagnostic, find what stands on each side of the gap in [Gaps and owners](#gaps-and-owners).
   Where a row lists several rules, take the one for that kind of unit.
   Where two runs meet, the lower ID owns the gap while it is on.
   - [One run of statements, several owners](#one-run-of-statements-several-owners) says where it does not.
3. A [keep rule](#a-keep-rule-and-the-other-owners-of-its-gap) that is on and holds the gap owns it,
   so the separating rules ask nothing there.
4. If the owner is half of a [pair](#pairs-and-their-default-halves),
   the default half owns the gap unless a file enables only the other half or enables it from a stronger source.
5. If the owner is off, no rule reports the gap and it stays as written,
   unless a rule that defers the gap to that owner reports it itself.

## A worked example

Enable `ZA0004` at the [default level](Presets.md#which-level) for this example.

```csharp
var options = BuildOptions();
logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");
return options;
```

- The gap above the first call lies between a declaration and a run of calls of one method.
  A declaration directly above a run takes its blank line from the rule of that run, so [ZA0004](rules/ZA0004-Separate-invocation-runs.md) owns it.
- The gap above `return` lies below a stanza of three lines, which is the row of [ZA0013](rules/ZA0013-Separate-a-jump-statement.md).
  That row leaves a gap another row owns to its owner, and the end of the run is `ZA0004`'s.
- No keep rule for statements ships on and `ZA0004` has no pair, so both gaps stay with `ZA0004`.

Turn `ZA0004` off, and no rule reports either gap.
Enable `ZA0013` as well, and it reports the gap above `return` itself.

## Gaps and owners

| Gap | Owner |
| --- | --- |
| A blank line beside a brace, including the one between a clause header and its `{`, but not the one above a block that follows a sibling | [ZA0203](rules/ZA0203-Remove-brace-padding.md) |
| The blank line above a comment that leads the second of two single-line units | [ZA0015](rules/ZA0015-Separate-a-documented-sibling.md) for a documentation comment above a declaration and [ZA0016](rules/ZA0016-Separate-a-commented-sibling.md) for any other comment, where that rule is on. The grouping and import rules defer to it there, and so does the single-line tight rule of a delimited list while [`stanza_commented_sibling_scope`](options/stanza_commented_sibling_scope.md) is `all` |
| A gap with a multi-line neighbor, such as the unit before a multi-line construct or the unit after its `}` | [ZA0001](rules/ZA0001-Separate-multi-line-constructs.md) |
| Runs of declarations, invocations, assertions, await statements, yield statements, event subscriptions, assignments and local functions, members of one kind, members that share their access, `static` and `readonly` modifiers, and declarations of one type | [ZA0002](rules/ZA0002-Separate-declaration-runs.md), [ZA0004](rules/ZA0004-Separate-invocation-runs.md), [ZA0005](rules/ZA0005-Separate-assertion-runs.md), [ZA0006](rules/ZA0006-Separate-await-runs.md), [ZA0007](rules/ZA0007-Separate-yield-runs.md), [ZA0008](rules/ZA0008-Separate-event-subscription-runs.md), [ZA0009](rules/ZA0009-Separate-assignment-runs.md), [ZA0011](rules/ZA0011-Separate-local-function-runs.md), [ZA0017](rules/ZA0017-Separate-member-groups.md), [ZA0018](rules/ZA0018-Separate-modifier-groups.md) and [ZA0003](rules/ZA0003-Separate-same-type-declaration-runs.md) |
| The import section, its directive groups, and the header of a file-scoped namespace | [ZA0019](rules/ZA0019-Separate-the-import-section.md), [ZA0020](rules/ZA0020-Separate-the-import-groups.md) and [ZA0021](rules/ZA0021-Separate-the-file-scoped-namespace.md) |
| The blank line below the plain comments that open a file, above its first `extern alias`, `using`, namespace or `[assembly:]` attribute | [ZA0022](rules/ZA0022-Separate-the-file-header.md); no sibling rule judges it, because no unit stands above the first one |
| A blank line below a `case` or `default` label, and between the stacked labels of one section | [ZA0204](rules/ZA0204-Remove-switch-label-padding.md), except the one above a block that opens a section, which `ZA0203` owns where it is on |
| A region marker and the lines beside it, except the ones inside the region where `stanza_region_padding` is `tight` | [ZA0401](rules/ZA0401-Separate-a-region-marker.md) |
| The line above an `#if` and the line below its `#endif`, and the lines beside `#if`, `#elif`, `#else` and `#endif` inside the block where `stanza_conditional_block_padding` is `padded` | [ZA0402](rules/ZA0402-Separate-a-conditional-block.md), where it is on |
| The line above a `#pragma warning disable` and the line below the `#pragma warning restore` that closes it, and the lines inside the pair where `stanza_suppression_block_padding` is `padded` | [ZA0403](rules/ZA0403-Separate-a-suppression-block.md), where it is on |
| The blank lines directly inside the markers of a region, a conditional block or a suppression block whose padding key is `tight` | [ZA0404](rules/ZA0404-Remove-directive-block-padding.md), where it is on; it leaves a gap that holds a comment or another directive |
| The blank line above a `return`, `break`, `continue`, `throw`, `goto` or `yield break` after a stanza of two or more lines by default | [ZA0013](rules/ZA0013-Separate-a-jump-statement.md), with [`stanza_return_gaps`](options/stanza_return_gaps.md) for a return with a value. It leaves a gap that another row owns to that owner |
| The blank line below the base call that opens a member body, and above the one that closes it | [ZA0014](rules/ZA0014-Separate-the-base-call.md), at the gaps [`stanza_base_call_gaps`](options/stanza_base_call_gaps.md) selects. The run, jump and guard rules defer to it there. It yields to `ZA0001` beside a multi-line statement, to `ZA0016` and `ZA0015` above a comment and to `ZA0054` in a body of two statements |
| The blank line below the guard clauses that open a block | [ZA0012](rules/ZA0012-Separate-the-guard-clauses.md), where it is on; it leaves a gap that another row of this table owns to that owner, and the gap above a jump to `ZA0013` where that rule asks for it |
| The blank lines above and below a checked stanza, a guard chain with the bindings it reads, anywhere in a block | [`ZA0023`](rules/ZA0023-Separate-a-checked-stanza.md), where it is on. The rules that own the gap below the opening guards, below the last import and above a jump keep it |
| The blank line above a chain of narrowing assertions and the bindings it checks | [`ZA0024`](rules/ZA0024-Separate-a-narrowing-assertion-stanza.md), unless the gap also ends a guard chain that `ZA0023` separates. |
| The blank lines around a group of operations through a selected receiver, where a neighboring group holds two or more operations | [ZA0010](rules/ZA0010-Separate-receiver-groups.md), where it is on, after the rules that own the same gap; [ZA0064](rules/ZA0064-Keep-a-receiver-group-together.md) owns the gaps inside a group |
| A blank line between two elements of a delimited list, such as the arguments of a call or the elements of a tuple | the pair for that list when an element spans more than one line, such as [ZA0151](rules/ZA0151-Separate-multi-line-arguments.md) and [ZA0152](rules/ZA0152-Keep-multi-line-arguments-together.md) for arguments, and its single-line tight rule otherwise, such as [ZA0153](rules/ZA0153-Keep-single-line-arguments-together.md) |
| A blank line between two units of a construct with rules of its own, such as accessors | the rules for that construct, such as [ZA0101](rules/ZA0101-Separate-multi-line-accessors.md) and [ZA0102](rules/ZA0102-Keep-multi-line-accessors-together.md) for multi-line accessors and [ZA0103](rules/ZA0103-Keep-single-line-accessors-together.md) for single-line ones |
| A blank line between a closing brace and the clause keyword that continues it | [ZA0201](rules/ZA0201-Separate-clause-keywords.md) and [ZA0202](rules/ZA0202-Keep-clause-keywords-adjacent.md) |
| Whitespace between the braces of an empty body | [ZA0205](rules/ZA0205-Collapse-empty-blocks.md) |
| The blank line in a container of two single-line units, unless a conditional directive can change the count | [ZA0054](rules/ZA0054-Keep-the-two-units-of-a-container-together.md) |
| The blank lines of a loose run of statements, except a gap another rule asks for or a container where a conditional directive can change the runs | [ZA0052](rules/ZA0052-Gather-a-run-of-loose-statements.md), where it is on; it leaves a container of two units to `ZA0054` where that rule is on |
| The blank lines of a loose run of members, on the same terms | [ZA0053](rules/ZA0053-Gather-a-run-of-loose-members.md), where it is on; a file splits between the two, with its top-level statements to `ZA0052` and the members below them to `ZA0053` |
| A blank line between two single-line neighbors of one run, which the separating rules read as one run and ask nothing of | [ZA0055](rules/ZA0055-Keep-a-run-of-statements-together.md) for statements and [ZA0056](rules/ZA0056-Keep-a-run-of-members-together.md) for members, where each is on. They read a [kept run](../Terms.md), and leave a gap with a comment, a directive or a multi-line unit to its owner |
| How many blank lines in a row stand anywhere in C# code, including beside a comment or a directive | [ZA0051](rules/ZA0051-Collapse-extra-blank-lines.md), where it is on; the owner of the gap decides whether the gap holds a blank line, and this rule decides how many |
| The blank line between two neighboring guard clauses | [ZA0057](rules/ZA0057-Keep-guard-clauses-together.md), where it is on |
| The blank line between a binding and the guard clause below it that tests what it binds | [ZA0058](rules/ZA0058-Keep-a-guard-with-its-binding.md), where it is on |
| The blank lines between the single-line seeds of a name and the loop below that builds it | [ZA0063](rules/ZA0063-Keep-an-accumulator-with-its-loop.md), where it is on |
| The blank line between a lone single-line binding and the `return` or `throw` below it that uses what it binds | [ZA0059](rules/ZA0059-Keep-a-jump-with-its-binding.md), where it is on |
| The blank line between a binding and the assertion below it that narrows it | [ZA0060](rules/ZA0060-Keep-a-narrowing-assertion-with-its-binding.md), where it is on |
| The blank line between a stanza-opening initialization and its first single-line call or call chain on that local | [ZA0062](rules/ZA0062-Keep-an-initialization-with-its-calls.md), where it is on |
| The blank lines inside a group of operations through a selected receiver | [ZA0064](rules/ZA0064-Keep-a-receiver-group-together.md), where it is on |
| The blank lines between adjacent single-name bindings that each read the one above | [ZA0061](rules/ZA0061-Keep-dependent-bindings-together.md), where it is on |
| The blank line between a private field and the property below it that alone uses it | [ZA0065](rules/ZA0065-Keep-a-backing-field-with-its-property.md), where it is on |
| The break between an expression body's arrow and its expression | [ZA0305](rules/ZA0305-Break-the-expression-off-the-signature-line.md) |
| The space before a trailing comment on a code line | [ZA0953](rules/ZA0953-Separate-a-trailing-comment-from-the-code.md) |
| The elements of a documentation comment | [ZA0901](rules/ZA0901-Lay-out-a-documentation-comment.md), [ZA0902](rules/ZA0902-Mark-documentation-paragraphs.md), [ZA0903](rules/ZA0903-Remove-documentation-padding.md), [ZA0904](rules/ZA0904-Lay-out-the-items-of-a-documentation-list.md), [ZA0913](rules/ZA0913-Order-the-elements-of-a-documentation-comment.md) and [ZA0914](rules/ZA0914-Order-the-elements-of-a-documentation-list.md) |
| An attribute list and the next list or the declaration below it | [ZA0701](rules/ZA0701-Keep-an-attribute-with-its-declaration.md); it leaves a gap that holds a comment or a directive as written, and skips `[assembly:]` and `[module:]` lists, which no declaration holds; [ZA0702](rules/ZA0702-Join-neighboring-attribute-lists.md), where it is on, joins two lists across the gap, blank line included |
| A documentation comment and the declaration it documents | [ZA0905](rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md) |
| The whitespace inside a documentation tag | [ZA0906](rules/ZA0906-Collapse-the-whitespace-inside-a-tag.md) |
| An element that holds nothing, written as a self-closing tag | [ZA0909](rules/ZA0909-Write-an-empty-element-as-a-self-closing-tag.md) in a documentation comment and [ZA2010](../markup/rules/ZA2010-Write-an-empty-markup-element-as-a-self-closing-tag.md) in markup |
| A comment marker and the text it touches, in a markup comment, a `//` comment or a `/* */` block | [ZA2007](../markup/rules/ZA2007-Separate-a-markup-comment-marker-from-its-text.md), [ZA0951](rules/ZA0951-Separate-a-single-line-comment-marker-from-its-text.md) and [ZA0952](rules/ZA0952-Separate-a-delimited-comment-marker-from-its-text.md) |
| Two markup elements inside a raw string literal | [ZA2001](../markup/rules/ZA2001-Separate-multi-line-markup-elements.md), [ZA2002](../markup/rules/ZA2002-Keep-multi-line-markup-elements-together.md), [ZA2003](../markup/rules/ZA2003-Keep-single-line-markup-elements-together.md) and [ZA2006](../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) |
| A comment or processing instruction that leads the second of two single-line markup elements | [ZA2004](../markup/rules/ZA2004-Separate-a-commented-markup-element.md) takes precedence over `ZA2003` |
| The blank lines inside a markup element, beside its start tag and its end tag | [ZA2005](../markup/rules/ZA2005-Remove-markup-element-padding.md), where it is on; no other markup rule judges them |
| Two closing braces of nested containers | the .NET SDK's [`IDE2002`](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/ide2002), when `csharp_style_allow_blank_lines_between_consecutive_braces_experimental` is `false`; no Stanza rule owns the gap, since [`ZA0203`](rules/ZA0203-Remove-brace-padding.md) skips the pair |
| Two opening braces of nested containers | nothing: the rules leave it as it is |

## One class, two owners

The blank line after the fields belongs to [ZA0002](rules/ZA0002-Separate-declaration-runs.md),
and the blank line after the properties belongs to [ZA0017](rules/ZA0017-Separate-member-groups.md).
The [ZA0017 page](rules/ZA0017-Separate-member-groups.md) shows the class before and after.

## One run of statements, several owners

The declaration, invocation, assertion, await, yield, event subscription, assignment and local function rules each own the runs of their own kind.
Where two of them ask for one gap, the one with the lower ID reports it, and the other reports it only where the lower is off:
[ZA0002](rules/ZA0002-Separate-declaration-runs.md), [ZA0004](rules/ZA0004-Separate-invocation-runs.md),
[ZA0005](rules/ZA0005-Separate-assertion-runs.md), [ZA0006](rules/ZA0006-Separate-await-runs.md),
[ZA0007](rules/ZA0007-Separate-yield-runs.md), [ZA0008](rules/ZA0008-Separate-event-subscription-runs.md),
[ZA0009](rules/ZA0009-Separate-assignment-runs.md) and [ZA0011](rules/ZA0011-Separate-local-function-runs.md).

[ZA0003](rules/ZA0003-Separate-same-type-declaration-runs.md) yields to every other [grouping rule](../Terms.md),
whatever its ID, so it reports a gap that another grouping rule owns only where that rule is [off](../Terms.md).

Where [`stanza_assignment_targets`](options/stanza_assignment_targets.md) is `split`,
a run of assignments also ends where the target kind changes between neighbors that write through different roots.
`ZA0009` owns that gap as it owns the others of its runs.

Where [`stanza_declaration_shapes`](options/stanza_declaration_shapes.md) is `split`,
a run of declarations also ends where a deconstruction meets an ordinary declaration.
`ZA0002` owns that gap where it is on. Under `merge`, `ZA0003` lets a deconstruction that uses only `var` join other `var` declarations.

Where [`stanza_declaration_typing`](options/stanza_declaration_typing.md) is `merge`, a run of declarations holds `var` and typed declarations together,
so `ZA0002` asks for no gap where one meets the other.

Where [`stanza_local_function_modifiers`](options/stanza_local_function_modifiers.md) is `split`,
a run of local functions also ends where a `static` one meets a non-`static` one, and `ZA0011` owns that gap.

The await rule also changes what the invocation rule reads: where `ZA0006` is on, an awaited call is an await statement whatever method it calls,
and an awaited call of an assertion root stays an assertion.

While `ZA0004`, `ZA0010` or `ZA0064` is on, a call on a receiver that [`stanza_receiver_roots`](options/stanza_receiver_roots.md) selects
joins the run of that receiver whatever method it calls, awaited or not.
The rules that read runs all read that state, so they agree on which run each statement belongs to.

A declaration on its own, directly above a run, takes its blank line from the rule of that run, and stays tight against the run when that rule is off.
It gets none above it when it is the first unit of its container or a blank line that no other rule keeps already stands between it and the run.
A declaration that a [kept group](../Terms.md) joins to the unit above it is no declaration on its own.

A single fix of the gap below such a declaration writes the gap above it too, so the fix order writes one text.
A Fix All writes each gap from its own diagnostic.

Where two grouping rules ask for the gaps on either side of one unit, and a run crosses one gap to reach the other,
the lower gap is reported once the upper one holds its blank line.
A blank line in the crossed gap could leave the unit alone and end the ask for the other gap, and the fix order would choose the text.

A gap directly below a [waiting gap](../Terms.md#rules-and-pairs) waits with it.
An upper gap that no fix can write or that a pragma silences holds nothing back.
The gather rules read a waiting gap as tight, and a gap a grouping rule reports as holding its blank line.

## A blank line inside a run

A blank line between two single-line neighbors of one run has no owner among the separating rules, which write the gaps around a run.
[ZA0055](rules/ZA0055-Keep-a-run-of-statements-together.md) and [ZA0056](rules/ZA0056-Keep-a-run-of-members-together.md) own it where they are on.
They read a [kept run](../Terms.md): [ZA0003](rules/ZA0003-Separate-same-type-declaration-runs.md) over [ZA0002](rules/ZA0002-Separate-declaration-runs.md) for declarations, the fields of a type among them, and [ZA0018](rules/ZA0018-Separate-modifier-groups.md) over [ZA0017](rules/ZA0017-Separate-member-groups.md) for members.

Their fix writes the blank lines the grouping rules then ask for and leaves a blank line that sets two [sections](../Terms.md) apart.
They decline a [move](../Terms.md) except for [ZA0055 on a selected receiver](rules/ZA0055-Keep-a-run-of-statements-together.md).

While `ZA0055` or `ZA0056` reports a run, the grouping rules and `ZA0010`, `ZA0012` to `ZA0014`, `ZA0023` and `ZA0024`
wait at a gap whose blank line that fix writes.
They wait too where the run that asks for the gap shares a unit with the joined run, so the join lands first.

The gather rules, [ZA0052](rules/ZA0052-Gather-a-run-of-loose-statements.md) and [ZA0053](rules/ZA0053-Gather-a-run-of-loose-members.md), leave a container to `ZA0055` or `ZA0056` while that rule has a run in it,
and leave a blank line that rule keeps as a section break or [declines](../Terms.md) as written.

## The boundary of a kept group

A separating rule that asks for a blank line inside a [kept group](../Terms.md) asks for it above the first unit of the group instead.
No blank line is written when the group opens its block, a comment or a directive interrupts the upper gap,
or another keep or run rule owns that gap.

The rules that read runs, stanzas and loose gaps read a kept group as its keeper leaves it, before any fix.
A gap inside the group reads as tight and a [displaced border](../Terms.md#rules-and-pairs) above the group as blank, so no fix order changes what they read.

Receiver [separation](rules/ZA0010-Separate-receiver-groups.md) and [keeping](rules/ZA0064-Keep-a-receiver-group-together.md) are not an opposite pair:
the separator owns the gaps around a group and the keeper the gaps inside it, so both can be enabled.
While `ZA0061` or `ZA0064` is on, a blank line between two [sections](../Terms.md) of its group stays
when [ZA0052](rules/ZA0052-Gather-a-run-of-loose-statements.md) or [ZA0055](rules/ZA0055-Keep-a-run-of-statements-together.md) would otherwise remove it,
whether or not `ZA0010` is on.

## A keep rule and the other owners of its gap

- A keep rule claims the gap where it is on. Separating rules yield it, including [ZA0001](rules/ZA0001-Separate-multi-line-constructs.md) beside a multi-line unit,
  [ZA0002](rules/ZA0002-Separate-declaration-runs.md) below a run of declarations
  and [ZA0017](rules/ZA0017-Separate-member-groups.md) beside a run of members.
- [ZA0054](rules/ZA0054-Keep-the-two-units-of-a-container-together.md) owns the gap between a container's only two single-line units where it is on.
- A [run rule](#a-blank-line-inside-a-run) owns each blank line it removes, for members as for statements.
- A comment or a directive in the gap leaves it to its owner, and a pragma that silences a keep rule at the gap hands the gap to the next owner.

## Pairs and their default halves

The [default half](../Terms.md) owns the gap unless a file [enables](../Terms.md) only the other half,
or enables the other half from a stronger source, as [When a pair judges one gap](#when-a-pair-judges-one-gap) says.

The table holds for the analyzer, where no level enables a markup rule,
and for [`stanza-markup`](../../dotnet/src/Nickelony.Stanza.Markup/README.md), which takes the same default halves.
The tool has no levels, so a file that enables both halves of a markup pair gets the default half.
Where a file enables neither half, the tool applies
[ZA2001](../markup/rules/ZA2001-Separate-multi-line-markup-elements.md) unless the file disables it,
and applies neither half of the markup slash pair.

| Gap or construct | Halves | Default half |
| --- | --- | --- |
| Multi-line accessors | [ZA0101](rules/ZA0101-Separate-multi-line-accessors.md) and [ZA0102](rules/ZA0102-Keep-multi-line-accessors-together.md) | `ZA0102` |
| Multi-line switch sections | [ZA0111](rules/ZA0111-Separate-multi-line-switch-sections.md) and [ZA0112](rules/ZA0112-Keep-multi-line-switch-sections-together.md) | `ZA0111` |
| Multi-line switch expression arms | [ZA0121](rules/ZA0121-Separate-multi-line-switch-expression-arms.md) and [ZA0122](rules/ZA0122-Keep-multi-line-switch-expression-arms-together.md) | `ZA0121` |
| Multi-line initializer members | [ZA0131](rules/ZA0131-Separate-multi-line-initializer-members.md) and [ZA0132](rules/ZA0132-Keep-multi-line-initializer-members-together.md) | `ZA0132` |
| Multi-line collection elements | [ZA0141](rules/ZA0141-Separate-multi-line-collection-elements.md) and [ZA0142](rules/ZA0142-Keep-multi-line-collection-elements-together.md) | `ZA0142` |
| Multi-line arguments | [ZA0151](rules/ZA0151-Separate-multi-line-arguments.md) and [ZA0152](rules/ZA0152-Keep-multi-line-arguments-together.md) | `ZA0152` |
| Multi-line parameters | [ZA0161](rules/ZA0161-Separate-multi-line-parameters.md) and [ZA0162](rules/ZA0162-Keep-multi-line-parameters-together.md) | `ZA0162` |
| Multi-line declarators | [ZA0171](rules/ZA0171-Separate-multi-line-declarators.md) and [ZA0172](rules/ZA0172-Keep-multi-line-declarators-together.md) | `ZA0172` |
| A closing brace and the clause keyword after it | [ZA0201](rules/ZA0201-Separate-clause-keywords.md) and [ZA0202](rules/ZA0202-Keep-clause-keywords-adjacent.md) | `ZA0202` |
| Multi-line markup elements | [ZA2001](../markup/rules/ZA2001-Separate-multi-line-markup-elements.md) and [ZA2002](../markup/rules/ZA2002-Keep-multi-line-markup-elements-together.md) | `ZA2001` |
| The arrow of an expression body | [ZA0306](rules/ZA0306-Keep-the-arrow-on-the-signature-line.md) and [ZA0307](rules/ZA0307-Put-the-arrow-on-the-line-after-the-signature.md) | `ZA0306` |
| The slash of a self-closing tag | [ZA0907](rules/ZA0907-Separate-the-slash-of-a-self-closing-tag.md) and [ZA0908](rules/ZA0908-Keep-the-slash-of-a-self-closing-tag-tight.md) | `ZA0908` |
| The comma after the last element of a property or list pattern | [ZA0196](rules/ZA0196-Add-a-trailing-pattern-comma.md) and [ZA0197](rules/ZA0197-Remove-the-trailing-pattern-comma.md) | `ZA0196` |
| The comma after the last element of any other eligible list | [ZA0198](rules/ZA0198-Add-a-trailing-comma.md) and [ZA0199](rules/ZA0199-Remove-the-trailing-comma.md) | `ZA0198` |
| The slash of a self-closing markup element | [ZA2008](../markup/rules/ZA2008-Separate-the-slash-of-a-self-closing-markup-element.md) and [ZA2009](../markup/rules/ZA2009-Keep-the-slash-of-a-self-closing-markup-element-tight.md) | `ZA2008` |
| A test for `null` | [ZA0651](rules/ZA0651-Use-a-pattern-for-a-null-check.md) and [ZA0652](rules/ZA0652-Use-an-equality-operator-for-a-null-check.md) | `ZA0651` |
| Neighboring attribute lists | [ZA0702](rules/ZA0702-Join-neighboring-attribute-lists.md) and [ZA0703](rules/ZA0703-Split-an-attribute-list.md) | `ZA0703` |

## When a pair judges one gap

- A file that enables one half of a pair makes that half the owner. The other half reports nothing over the gap.
- Where both halves are enabled, the gap still gets one owner, so it is reported once.
  The owner is the half whose line comes from the stronger source.
- The sources rank in the order Roslyn reads a severity: the `.editorconfig` that covers the file first,
  then a global config, and the compilation options last.
- A [level](Presets.md) file is a global config, and so is the top section of a `.globalconfig`.
  A section of a `.globalconfig` for a file path ranks with the `.editorconfig`.
- A rule's own `.editorconfig` line takes the gap from the half that a level enables, at every `StanzaSeverity`.
- Where both lines come from the same source, the default half owns the gap.
- In the analyzer, a file that enables neither half leaves the gap to the default half,
  which reports it only when that rule is on.
  At the default [level](Presets.md), no line enables a half,
  so a pair reports its default half when the Recommended level holds it, and nothing otherwise.
- A pragma over the owner hands the gap to the other half only when the file enables a half of the pair.
  Otherwise no rule reports the gap.
- A single-line [tight rule](../Terms.md) covers only gaps where neither unit spans more than one line,
  so it never shares a gap with a separating rule.
- A rule without a partner owns its gap alone.
- The blank-line cap, [ZA2006](../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md), shares its gaps with the markup tight rules
  as [`stanza_markup_max_blank_lines`](options/stanza_markup_max_blank_lines.md) says.
- Where [ZA2004](../markup/rules/ZA2004-Separate-a-commented-markup-element.md) is on,
  [ZA2003](../markup/rules/ZA2003-Keep-single-line-markup-elements-together.md) leaves it the gap above a leading comment or processing instruction.
  The cap still cuts a longer run there back to the cap.
- A rule that defers a gap to its owner reports the gap itself where that owner is off.
  For example, the grouping rules defer a gap beside a multi-line unit to [ZA0001](rules/ZA0001-Separate-multi-line-constructs.md).

## A comment or a directive in a gap

- A comment directly above the second unit travels with it.
- The plain comments that open a file are its header, and [ZA0022](rules/ZA0022-Separate-the-file-header.md) separates them from the first import, namespace or assembly attribute.
  A directive between them keeps the gap as written, as it does elsewhere, and a directive above them is skipped.
- A comment above a type leads that type, so no gap lies above it.
- A documentation comment travels with its declaration however many blank lines stand between them.
  A separating rule writes its blank line above the comment, and a tight rule removes the blank line above it,
  though `ZA0054` keeps a gap that holds a comment.
- [ZA0015](rules/ZA0015-Separate-a-documented-sibling.md) writes the blank line above a documentation comment that stands directly above a single-line declaration, where it is on.
- [ZA0016](rules/ZA0016-Separate-a-commented-sibling.md) writes it above any other comment.
  A run of comments that holds a documentation comment is the documentation comment's.
  The grouping and import rules defer to the rule of the comment there.
- C# documents only declarations, so a documentation comment above an import directive, a namespace,
  a statement other than a local function or a list element is a plain comment, and ZA0016's.
  A blank line below it parts it from the unit, as it parts a `//`.
- The single-line tight rule of a delimited list leaves that gap to ZA0016 and keeps the blank line above the comment.
  With [`stanza_commented_sibling_scope`](options/stanza_commented_sibling_scope.md) set to `blocks`,
  ZA0016 stays out of every list and the tight rule removes that blank line.
- [ZA0054](rules/ZA0054-Keep-the-two-units-of-a-container-together.md) leaves a gap that holds a comment as it is,
  so the rule of the comment writes the blank line above it in a container of exactly two units that ZA0054 judges.
  The scope never changes that, because it reaches only lists.
- A pragma that silences ZA0016 over a gap in a list hands the gap back to the tight rule,
  and under `blocks` a pragma over the tight rule leaves the list as written.
- Where the rule of the comment is off, the grouping and import rules judge that gap by their own terms,
  and a tight rule removes the blank line above the comment.
- A comment with a blank line between it and the unit keeps the gap as written, and so does a directive in the gap,
  except that `ZA0202` and `ZA0203` remove the blank lines before the comment.
- A comment or a directive in a gap ends a loose run for [ZA0052](rules/ZA0052-Gather-a-run-of-loose-statements.md) and [ZA0053](rules/ZA0053-Gather-a-run-of-loose-members.md), which gather only gaps that hold nothing but whitespace.
  It ends a kept run for [ZA0055](rules/ZA0055-Keep-a-run-of-statements-together.md) and [ZA0056](rules/ZA0056-Keep-a-run-of-members-together.md) in the same way, so a blank line above a comment stays.
- A region marker in the gap ends a run for the grouping rules,
  because [ZA0401](rules/ZA0401-Separate-a-region-marker.md) writes a blank line beside it.
  Where ZA0401 is off, the run reaches across the marker.
- An `#if` or an `#endif` in the gap ends a run for the grouping rules in the same way,
  because [ZA0402](rules/ZA0402-Separate-a-conditional-block.md) writes a blank line above the `#if` and below the `#endif`.
  Where ZA0402 is off, the run reaches across the directive.
- A `#pragma warning disable` that opens a suppression block, or the `#pragma warning restore` that closes it, ends a run in the same way,
  because [ZA0403](rules/ZA0403-Separate-a-suppression-block.md) writes a blank line above the `disable` and below the `restore`.
  Where ZA0403 is off, the run reaches across the directive.
- A directive of a block whose padding key says `padded` ends a run on the inside too, in the same way.
  A directive of a `tight` block keeps only the outside gaps, and [ZA0404](rules/ZA0404-Remove-directive-block-padding.md) removes the blank lines inside it.
- A commented sibling in the gap ends a run for the grouping rules,
  because [ZA0016](rules/ZA0016-Separate-a-commented-sibling.md) or [ZA0015](rules/ZA0015-Separate-a-documented-sibling.md) writes a blank line above it.
- A documentation comment ends a run whatever blank lines stand between the comment and its declaration.
  Where the rule of the comment is off, the run reaches across the comment.
- A declaration that a commented sibling splits off from its run stands alone, so no grouping rule sets it apart from the unit after it.
- The same gaps end the [stanza](../Terms.md) that [ZA0013](rules/ZA0013-Separate-a-jump-statement.md) reads above a jump,
  and so does a directive, which also keeps the gap above the jump as written.
  A comment between the statements of the stanza counts as one of its lines where the rule of the comment is off.
- The blank line [ZA0012](rules/ZA0012-Separate-the-guard-clauses.md) asks for below the guards ends that stanza as well, where it is on.
- A gap beside a base call that [ZA0014](rules/ZA0014-Separate-the-base-call.md) asks for ends a run and a stanza, where it is on,
  so the rules that read them agree on one owner for the gap in every fix order.
  A pragma that silences ZA0014 at the gap leaves it inside the run.
- A blank line inside disabled text separates nothing, so a run reaches across it.

## A blank line a fix leaves behind

- A rule judges the gap as it stands, so a blank line that one fix writes stays when another fix changes the unit beside it.
- [ZA0302](rules/ZA0302-Use-an-expression-body-for-a-single-line-member.md) or [ZA0205](rules/ZA0205-Collapse-empty-blocks.md) can make a multi-line unit single-line,
  and the blank lines that stand beside it stay,
  because a rule removes a blank line between single-line members only where a project enables it.
- [ZA0054](rules/ZA0054-Keep-the-two-units-of-a-container-together.md) removes a blank line between single-line members in a container of exactly two units,
  [ZA0053](rules/ZA0053-Gather-a-run-of-loose-members.md) in a loose run,
  and [ZA0056](rules/ZA0056-Keep-a-run-of-members-together.md) in a run the grouping rules read as one.
  These rules skip the container where a conditional directive can change the count or the runs.
- [ZA0302](rules/ZA0302-Use-an-expression-body-for-a-single-line-member.md) and [ZA0304](rules/ZA0304-Use-an-expression-body-for-a-single-line-value-member.md) write the blank lines
  [ZA0001](rules/ZA0001-Separate-multi-line-constructs.md) asks for beside the member they collapse, where that rule is on, so the fix order writes one text.
  They do the same for [ZA0101](rules/ZA0101-Separate-multi-line-accessors.md) beside an accessor.
- Beside a multi-line accessor they collapse, `ZA0302` and `ZA0304` remove the blank lines that
  [ZA0102](rules/ZA0102-Keep-multi-line-accessors-together.md) would remove, where it owns the gap.
- [ZA0205](rules/ZA0205-Collapse-empty-blocks.md) does it for `ZA0001` where it joins a block to the line of its header,
  and for the multi-line rule of the list where the block stands in a list unit.
- [ZA0601](rules/ZA0601-Remove-the-else-after-a-jump.md) and [ZA0602](rules/ZA0602-Merge-nested-if-statements.md) write the blank lines `ZA0001` asks for above and below the multi-line chain or pair they rewrite,
  where `ZA0001` is on.
  `ZA0601` also writes the one between the branch and the statements it frees, where a neighbor of that gap spans lines.
- Both leave a single-line chain tight, and every gap where `ZA0001` is off or a pragma silences it,
  so the text does not depend on which rule fixes first.
- Where these fixes write a blank line for a multi-line rule,
  they move a sibling that shares a line with the unit down to a line of its own, as that rule would.
- [ZA0207](rules/ZA0207-Remove-redundant-braces.md) takes the blank lines below a closing brace it drops, when an `else` or the `while` of a `do` follows.
  [ZA0201](rules/ZA0201-Separate-clause-keywords.md) and [ZA0202](rules/ZA0202-Keep-clause-keywords-adjacent.md) then settle on the same text in either order.
  A blank line before an `else` that never had a brace stays.
