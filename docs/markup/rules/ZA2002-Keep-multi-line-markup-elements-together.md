# ZA2002 - Keep multi-line markup elements together

**Suggestion, off by default.**
Removes the blank line between two neighboring elements of a [container](../../Terms.md) when either of them spans more than one line.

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

- The [separating rule](../../Terms.md) is [`ZA2001`](ZA2001-Separate-multi-line-markup-elements.md);
  [the pair table](../../csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- Under [`containers`](../../csharp/options/stanza_markup_scope.md) scope, a wrapped [leaf](../../Terms.md) is not multi-line,
  so this rule leaves its [gap](../../Terms.md) alone unless the element on the other side is multi-line.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule only where a file [enables](../../Terms.md) it
  but not [`ZA2001`](ZA2001-Separate-multi-line-markup-elements.md), which then reports nothing over the same gaps.
- [`stanza_markup_max_blank_lines`](../../csharp/options/stanza_markup_max_blank_lines.md) says how this rule and the blank-line cap share a gap.
