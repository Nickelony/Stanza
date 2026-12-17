# stanza_markup_scope

Controls which markup elements count as multi-line for the [gap](../../Terms.md) rules.
Default: `all` in the analyzer, and the profile's own scope in the tool.
Read by the markup gap rules of the analyzer, such as [`ZA2001`](../../markup/rules/ZA2001-Separate-multi-line-markup-elements.md),
on the literals that [`stanza_markup_literals`](stanza_markup_literals.md) picks, and by stanza-markup.

| Value         | Effect                                                                               |
| ------------- | ------------------------------------------------------------------------------------ |
| `all`         | an element is multi-line when it spans more than one line, whatever it holds         |
| `containers`  | an element is multi-line when it spans more than one line and holds element children |
| anything else | `all` in the analyzer; the tool uses the profile's own scope and reports a warning   |

`containers` is the narrower reading:
an element without element children, a [leaf](../../Terms.md), never counts as multi-line.
The two values part ways on a wrapped leaf, a leaf that spans more than one line:

```xml
<!-- all - the wrapped <PackageReference> spans two lines, so the gap needs a blank line -->
<ItemGroup>
  <PackageReference
    Include="a" />

  <PackageReference Include="b" />
</ItemGroup>

<!-- containers - neither leaf counts as multi-line, so no blank line is added between them -->
<ItemGroup>
  <PackageReference
    Include="a" />
  <PackageReference Include="b" />
</ItemGroup>

<!-- containers with ZA2003 enabled - the blank line stays, because the wrapped leaf spans two lines -->
<ItemGroup>
  <PackageReference
    Include="a" />

  <PackageReference Include="b" />
</ItemGroup>
```

- A gap counts as multi-line when either of its two neighboring elements does.
- The [pair](../../Terms.md) [`ZA2001`](../../markup/rules/ZA2001-Separate-multi-line-markup-elements.md) (separating) and [`ZA2002`](../../markup/rules/ZA2002-Keep-multi-line-markup-elements-together.md) (tight) owns a multi-line gap.
- Between single-line elements, [`ZA2004`](../../markup/rules/ZA2004-Separate-a-commented-markup-element.md)
  owns the gap above a leading comment or processing instruction where the rule is on.
- Any other gap falls to [`ZA2003`](../../markup/rules/ZA2003-Keep-single-line-markup-elements-together.md),
  the [single-line tight rule](../../Terms.md), unless one of its elements spans more than one line.
- A gap that no rule owns keeps its blank lines,
  apart from the cap in [`stanza_markup_max_blank_lines`](stanza_markup_max_blank_lines.md).
- [`stanza_markup_profile`](stanza_markup_profile.md) decides which files a run reads and how each one is laid out.
