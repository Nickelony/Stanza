# ZA2009 - Keep the slash of a self-closing markup element tight

**Suggestion, off by default.**
Removes the whitespace before the slash of an element that closes itself.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <Compile Include="a.cs" />
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <Compile Include="a.cs"/>
	</Project>
	""";
```

- [`ZA2008`](ZA2008-Separate-the-slash-of-a-self-closing-markup-element.md) writes the spaced form instead;
  [the pair table](../../csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- A slash [gap](../../Terms.md) that spans a line stays as written.
- Markup that [`ZA2008`](ZA2008-Separate-the-slash-of-a-self-closing-markup-element.md) leaves as written stays as written here.
- CSharpier writes the spaced form when it formats a project file, so this rule undoes the formatter.
  Leave it off in a project that runs CSharpier on markup.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule only where a file [enables](../../Terms.md) it.
