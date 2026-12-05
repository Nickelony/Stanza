# ZA2006 - Collapse extra blank lines between markup elements

**Suggestion, off by default in the analyzer and on in `stanza-markup`.**
Keeps no more blank lines in a [gap](../../Terms.md) between two neighboring elements of a [container](../../Terms.md) than [`stanza_markup_max_blank_lines`](../../csharp/options/stanza_markup_max_blank_lines.md) allows.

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

- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- The cap applies to any gap, including one between two single-line elements.
- [`stanza_markup_max_blank_lines`](../../csharp/options/stanza_markup_max_blank_lines.md) says how the cap shares a gap with a [tight rule](../../Terms.md).
- A comment is never removed.
- A comment that trails the earlier element on its line, or sits directly above the later one,
  goes with that element, so the cap counts the blank lines between the two elements.
- A gap that holds any other comment is left alone.
- At `0`, the rule reports nothing.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies the cap unless the file [disables](../../Terms.md) this rule.
