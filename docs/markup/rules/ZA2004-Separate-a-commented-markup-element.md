# ZA2004 - Separate a commented markup element

**Suggestion, off by default.**
Adds a blank line above the comment that stands directly above a single-line element of a [container](../../Terms.md),
so the comment stays with the element it describes.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <PackageReference Include="a" />
	  <!-- The second package. -->
	  <PackageReference Include="b" />
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <PackageReference Include="a" />

	  <!-- The second package. -->
	  <PackageReference Include="b" />
	</Project>
	""";
```

- The rule judges a [gap](../../Terms.md) only when neither neighboring element spans more than one line.
  The [scope](../../csharp/options/stanza_markup_scope.md) and [listed elements](../../csharp/options/stanza_markup_separated_elements.md)
  decide which gaps count as multi-line and fall outside this rule.
- A comment or processing instruction counts, and it has to stand on the line directly above the element, with no blank line between them.
- The blank line goes above the first line of a run of comment lines, never between the comment and the element.
- The rule stays quiet for the first child of a container, for a gap that already holds a blank line,
  and for a comment that trails the earlier element on its line.
  A comment on its own line below that trailing comment still fires.
- Where a file [enables](../../Terms.md) this rule and [`ZA2003`](ZA2003-Keep-single-line-markup-elements-together.md),
  this rule owns the gap above a leading comment or processing instruction. `ZA2003` keeps the other single-line elements together.
  A `#pragma` that silences `ZA2004` over a literal lets `ZA2003` remove the blank line there.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- Unlike `ZA2001`, the [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule only where a file enables it.
- In the tool, while a [reprint](../../Terms.md) is on, this rule writes no blank line inside any `<member>`, as [`stanza_markup_doc_reprint`](../../csharp/options/stanza_markup_doc_reprint.md) says.
