# Working with formatters

The rules edit lines, so whichever tool writes the file last decides its layout.

## Run order

For a solution that uses the packages and CSharpier, run [`stanza-format --all`](Format-command-reference.md#scope) from the solution directory.
It keeps the files it formats inside the repository and leaves out the fixes of [listed rules](Format-command-reference.md#listed-rules).

Run the commands below by hand from the solution directory only when all these conditions hold.

- The solution and every project and file it references lie inside the repository.
- The repository contains no symbolic links or junctions.
- [`stanza_format_report_only`](options/stanza_format_report_only.md) lists no rules. Only `stanza-format` reads that setting.

```text
dotnet format analyzers --severity info --exclude-diagnostics ZA0301 ZA0302 ZA0303 ZA0304 ZA0305 ZA0306 ZA0307
dotnet format style --severity info --exclude-diagnostics IDE0130
dotnet csharpier format .
dotnet format analyzers --severity info --diagnostics ZA0301 ZA0302 ZA0303 ZA0304 ZA0305 ZA0306 ZA0307
dotnet csharpier format .
dotnet format analyzers --severity info --exclude-diagnostics ZA0301 ZA0302 ZA0303 ZA0304 ZA0305 ZA0306 ZA0307
```

[`stanza-format`](../../dotnet/src/Nickelony.Stanza.Format/README.md) runs the passes in this order.
Its [command reference](Format-command-reference.md#layout) names the oldest CSharpier it supports.

- The first command applies every fix but the body shapes, and the second the IDE style fixes, so CSharpier lays out the code they write.
- The second leaves out `IDE0130`, because its fix changes a namespace declaration to match the file's directory,
  and `dotnet format` stops with `Changing document properties is not supported` on such a fix.
- The body-shape rules, [`ZA0301`](rules/ZA0301-Use-a-block-body-for-a-multi-line-member.md) to `ZA0307`,
  judge how many lines a member spans, so they run on what CSharpier wrote.
  A body-shape rule that runs before it judges a layout about to change, so a second pass flips the member back.
- CSharpier runs again because a block body that ZA0301 writes keeps the expression's continuation lines where they were.
- The last command runs the fixes again, which put back the blank lines CSharpier drops.

Leave out the whitespace pass of `dotnet format`, as `dotnet format analyzers` does,
because it lays out some code differently from CSharpier, such as a property whose type spans lines.

CSharpier is optional.
`stanza-format --layout whitespace` runs that pass in CSharpier's place, and `--layout none` runs the rule passes alone;
the [`--layout` section](Format-command-reference.md#layout) says which one a run uses by default.

A rule that disagrees with CSharpier falls into one of two groups:

- Most write a blank line that CSharpier removes.
  `stanza-format` writes the line back in its last step and its check ignores it, so the `stanza` level keeps those rules,
  and the `csharpier` value of [`StanzaFormatter`](Presets.md#which-formatter-value) disables them for a team that also runs CSharpier alone.
- A few can never settle, because CSharpier writes back what they change or they have no fix, so no level enables them.

[ZA0305](#arrow-expressions) disagrees only when the widths differ, as its section below says.

## Layout that CSharpier undoes

Each entry names its rules, and the option value it depends on, if any.
The `csharpier` overlay disables the linked rules of the Stanza level.
It leaves `ZA0402` on, because that rule disagrees with CSharpier only under `padded`.
An opt-in rule such as `ZA0197` stays off unless a project enables it.

Under CSharpier, `stanza-format` refuses a rule that has a fix when it is listed in [`stanza_format_report_only`](options/stanza_format_report_only.md)
while the layout its entry describes applies, so `ZA0402` under `tight` may be listed.

- **Lists** (collection elements, arguments, parameters, tuple elements, declarators):
  CSharpier re-prints the list and drops its blank lines,
  so the [separating rules](../Terms.md) for a list disagree with it:
  [`ZA0141`](rules/ZA0141-Separate-multi-line-collection-elements.md), [`ZA0151`](rules/ZA0151-Separate-multi-line-arguments.md),
  [`ZA0161`](rules/ZA0161-Separate-multi-line-parameters.md) and [`ZA0171`](rules/ZA0171-Separate-multi-line-declarators.md).
- **The accessor [gap](../Terms.md)**: CSharpier drops the blank line between accessors whatever their shape,
  so the separating accessor rule, [`ZA0101`](rules/ZA0101-Separate-multi-line-accessors.md), disagrees with it.
- **A commented sibling in a list** ([`ZA0016`](rules/ZA0016-Separate-a-commented-sibling.md)):
  CSharpier drops the blank line the rule writes above a comment, `///` included,
  in an argument, parameter, tuple, declarator, array initializer or accessor list.
  It keeps the line among statements, members, enum members, object initializers, switch arms and switch sections.
- **A commented import directive** ([`ZA0016`](rules/ZA0016-Separate-a-commented-sibling.md)):
  the rule judges the import directives under either value of [`stanza_commented_sibling_scope`](options/stanza_commented_sibling_scope.md),
  where CSharpier sorts the directives and drops the blank line above a commented `using`.
- **Import groups** ([`ZA0020`](rules/ZA0020-Separate-the-import-groups.md)):
  CSharpier removes every blank line between the groups of `using` directives, so the rule disagrees with it.
- **The blank line inside a padded conditional block** (`ZA0402` with [`stanza_conditional_block_padding`](options/stanza_conditional_block_padding.md) set to `padded`):
  between members CSharpier drops the blank line above an `#elif`, an `#else` and an `#endif` that a member follows.
  It keeps the blank line below each directive, and every blank line among statements.
- **Before a clause keyword**: CSharpier drops the blank line before a keyword such as `else`,
  so the separating rule for clause keywords, [`ZA0201`](rules/ZA0201-Separate-clause-keywords.md), disagrees with it.
- **The arrow on the line after the signature** ([`ZA0307`](rules/ZA0307-Put-the-arrow-on-the-line-after-the-signature.md)):
  CSharpier moves `=>` back to the end of the signature line, so the rule disagrees with it.
- **The trailing comma of a list pattern** ([`ZA0197`](rules/ZA0197-Remove-the-trailing-pattern-comma.md)):
  CSharpier restores the comma this rule removes from a list pattern it breaks across lines.
  It keeps the removal in a property pattern.
- **The trailing comma** ([`ZA0199`](rules/ZA0199-Remove-the-trailing-comma.md)):
  CSharpier writes back the comma the rule removes, as [the entry for `ZA0198`](#layout-that-agrees-with-csharpier) says,
  so the rule and the formatter undo each other.
- **The slash of a self-closing markup element** ([`ZA2009`](../markup/rules/ZA2009-Keep-the-slash-of-a-self-closing-markup-element-tight.md)):
  CSharpier writes `<Compile Include="a.cs" />` when it formats a project file, so the tight rule disagrees with it.
- **A line past the width** ([`ZA1001`](rules/ZA1001-Shorten-a-long-line.md)):
  CSharpier wraps code to its own print width, so the report-only rule would measure a width the formatter owns.

The rule [`ZA0141`](rules/ZA0141-Separate-multi-line-collection-elements.md) adds the blank line shown in the After part of the example.
CSharpier formats both versions to the same text, so the rule and the formatter undo each other.

```csharp
// Before
var handlers = new IHandler[]
{
	new ConfigurationHandler(
		ConfigurationSectionKind.Application),
	new ValidationHandler(
		ConfigurationSectionKind.Application),
};

// After the rule
var handlers = new IHandler[]
{
	new ConfigurationHandler(
		ConfigurationSectionKind.Application),

	new ValidationHandler(
		ConfigurationSectionKind.Application),
};
```

## Layout that agrees with CSharpier

- **[Tight rules](../Terms.md) of a list**: they agree with CSharpier, so they can be [enabled](../Terms.md) without their separating rules.
- **Switch sections, switch expression arms, object initializer members, region markers, conditional blocks, suppression blocks and jump statements**:
  CSharpier keeps the blank lines the separating rules write.
- **Brace padding and empty blocks**: CSharpier already writes what these rules ask for.
- **Attribute lists** ([`ZA0701`](rules/ZA0701-Keep-an-attribute-with-its-declaration.md)): CSharpier removes the blank lines between attribute lists
  and between the last list and its declaration, as the rule does.
- **Joined and split attribute lists** ([`ZA0702`](rules/ZA0702-Join-neighboring-attribute-lists.md), [`ZA0703`](rules/ZA0703-Split-an-attribute-list.md)):
  CSharpier neither joins nor splits a list, so it keeps a joined list that fits its print width and the lists ZA0703 writes on lines of their own.
  [`stanza_max_line_length`](options/stanza_max_line_length.md) says to keep the limit equal to that width.
- **The line of an attribute list**: CSharpier moves each list of a type, a member, an accessor, a local function or an enum member
  to a line of its own, so `[A] [B] void M()` becomes three lines.
  It keeps the lists of a lambda on their line.
- **Directive block padding** ([`ZA0404`](rules/ZA0404-Remove-directive-block-padding.md)):
  CSharpier writes no blank line inside a region marker, a conditional block or a suppression block,
  and it keeps those it finds, except above an `#elif`, an `#else` or an `#endif` that a member follows.
  The removal stays.
- **Switch label padding** ([`ZA0204`](rules/ZA0204-Remove-switch-label-padding.md)): CSharpier keeps a blank line below a label as written, so it leaves the removal in place.
- **The trailing comma** ([`ZA0198`](rules/ZA0198-Add-a-trailing-comma.md)):
  CSharpier writes the comma in a list this rule judges when it breaks the list across lines and drops the comma when it joins the list.
- **The trailing comma of a pattern** ([`ZA0196`](rules/ZA0196-Add-a-trailing-pattern-comma.md)):
  CSharpier writes the comma in a list pattern it breaks across lines and drops it from one it joins.
  It keeps a property pattern's comma as written while the pattern spans lines and drops it when it joins the pattern.
- **The closing conditional directive** ([`ZA0406`](rules/ZA0406-Name-the-closing-conditional-directive.md)):
  CSharpier leaves the comment after an `#endif` as written.
- **Extra blank lines** ([`ZA0051`](rules/ZA0051-Collapse-extra-blank-lines.md)):
  CSharpier cuts each run to one blank line, so the rule agrees with it at the default cap and disagrees at a cap above `1`.
- **Documentation comments**: CSharpier leaves them as written.
- **Markup element padding and the spaced slash** ([`ZA2005`](../markup/rules/ZA2005-Remove-markup-element-padding.md), [`ZA2008`](../markup/rules/ZA2008-Separate-the-slash-of-a-self-closing-markup-element.md)):
  CSharpier removes the blank lines beside the tags of an element and writes the space before a slash when it formats a project file.

## Fixes that open work

In the IDE, apply individual argument fixes before body fixes,
because the width of the call can decide whether a block becomes an expression body.
Naming the arguments of a call with [`ZA0501`](rules/ZA0501-Name-the-arguments-of-a-call.md) can push an expression body past the width that [`ZA0305`](rules/ZA0305-Break-the-expression-off-the-signature-line.md) measures.
Writing an empty element as a self-closing tag with [`ZA0909`](rules/ZA0909-Write-an-empty-element-as-a-self-closing-tag.md) shortens its line,
so [`ZA0901`](rules/ZA0901-Lay-out-a-documentation-comment.md) can wrap the comment again.

Where a run crosses one of the gaps that two grouping rules ask for on either side of a unit, [the lower gap waits for the upper one](Which-rule-owns-which-gap.md#one-run-of-statements-several-owners).

A second [pass](../Terms.md) settles what the first one leaves.

## Arrow expressions

[ZA0305](rules/ZA0305-Break-the-expression-off-the-signature-line.md) breaks a long expression body at the arrow.
When [`stanza_max_line_length`](options/stanza_max_line_length.md) is narrower than the formatter's print width,
the formatter rejoins the lines ZA0305 breaks, so disable ZA0305 in that case.

## Documentation XML

[`stanza_markup_doc_reprint`](options/stanza_markup_doc_reprint.md) lays out a member body as text,
but CSharpier lays out a body line that starts with an element as a child element, so the two never agree on that line.
List each file the [reprint](../Terms.md) rewrites in `.csharpierignore`, so `stanza-markup` alone lays it out.

## IDE style rules

The built-in IDE style rules write code too:

- `csharp_style_expression_bodied_*` set to `true` prefers expression bodies,
  the opposite of ZA0301 and ZA0303 for a multi-line member.
- `csharp_prefer_braces = true` makes ZA0207 report nothing,
  and `csharp_prefer_braces = false` makes ZA0206 report nothing.
- `csharp_prefer_braces = when_multiline`, or no value, leaves both ZA0206 and ZA0207 reporting.
- `csharp_preserve_single_line_blocks = false` makes ZA0205 report nothing.
- `csharp_style_allow_embedded_statements_on_same_line_experimental = false` makes `IDE2001` move an empty block body below its header,
  but CSharpier writes it on the header's line, as in `for (...) { }`.
  Under CSharpier, write the body as `;` on its own line or as a block that holds a comment, which both keep.
- `IDE0045` and `IDE0046` ask for the opposite of [ZA1007](rules/ZA1007-Break-up-a-long-ternary-chain.md),
  and that page says how to silence them.
