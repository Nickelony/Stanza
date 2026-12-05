# ZA2003 - Keep single-line markup elements together

**Suggestion, off by default.**
Removes the blank line between two neighboring elements of a [container](../../Terms.md) when neither of them spans more than one line.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <PackageReference Include="a" />

	  <PackageReference Include="b" />
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <PackageReference Include="a" />
	  <PackageReference Include="b" />
	</Project>
	""";
```

- This rule judges a [gap](../../Terms.md) only when neither neighboring element spans more than one line,
  so it can be [enabled](../../Terms.md) alongside [`ZA2001`](ZA2001-Separate-multi-line-markup-elements.md) and [`ZA2002`](ZA2002-Keep-multi-line-markup-elements-together.md).
- A wrapped [leaf](../../Terms.md) spans more than one line,
  so this rule leaves its gap alone under either scope, and a blank line already there stays.
  See [`stanza_markup_scope`](../../csharp/options/stanza_markup_scope.md).
- This rule removes the blank line above a comment that stands directly above the later element.
  Where [`ZA2004`](ZA2004-Separate-a-commented-markup-element.md) is enabled too, that rule writes nothing there.
- [`stanza_markup_max_blank_lines`](../../csharp/options/stanza_markup_max_blank_lines.md) says how this rule and the blank-line cap share a gap.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- Only a file that enables this rule gets it from [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md).
