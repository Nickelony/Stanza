# ZA2001 - Separate multi-line markup elements

**Suggestion, off by default in the analyzer and on in `stanza-markup`.**
Adds the missing blank line between two neighboring elements of a [container](../../Terms.md) when either of the two spans more than one line.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <ItemGroup>
	    <PackageReference Include="a" />
	  </ItemGroup>
	  <ItemGroup>
	    <PackageReference Include="b" />
	  </ItemGroup>
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <ItemGroup>
	    <PackageReference Include="a" />
	  </ItemGroup>

	  <ItemGroup>
	    <PackageReference Include="b" />
	  </ItemGroup>
	</Project>
	""";
```

- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML;
  a markup file goes to the [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool instead.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule unless the file [disables](../../Terms.md) it,
  and reports nothing when the file [enables](../../Terms.md) only its [tight rule](../../Terms.md), [`ZA2002`](ZA2002-Keep-multi-line-markup-elements-together.md).
- This rule is the [default half](../../Terms.md) of the pair in the tool and the analyzer,
  so it owns the gap where both halves are enabled from one source.
- Set [`stanza_markup_scope`](../../csharp/options/stanza_markup_scope.md) to `containers` to count only elements with child elements as multi-line.
- List element names in [`stanza_markup_separated_elements`](../../csharp/options/stanza_markup_separated_elements.md) to give a single-line element,
  such as `<Separator />`, the blank lines of a multi-line one.
- Elements that share a line are left as written, because the rule cannot tell what indentation a split needs.
- A comment that trails the first element on its line stays with it,
  and a comment directly above the second element travels with that element, so the new blank line goes above the comment.
  Between two single-line elements, [`ZA2004`](ZA2004-Separate-a-commented-markup-element.md) writes that blank line.
- No [level](../../csharp/Presets.md) enables the rule, so in the analyzer only its own severity line does, the line `stanza-markup` reads too.
- In the tool, while a [reprint](../../Terms.md) is on, this rule writes no blank line inside any `<member>`, as [`stanza_markup_doc_reprint`](../../csharp/options/stanza_markup_doc_reprint.md) says.
