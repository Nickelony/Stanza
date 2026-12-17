# ZA2008 - Separate the slash of a self-closing markup element

**Suggestion, off by default.**
Puts exactly one space before the slash of an element that closes itself.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <Compile Include="a.cs"/>
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <Compile Include="a.cs" />
	</Project>
	""";
```

- [`ZA2009`](ZA2009-Keep-the-slash-of-a-self-closing-markup-element-tight.md) writes the tight form instead;
  [the pair table](../../csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- A project that runs both from one source gets this rule's shape, because it is the default half.
- The [gap](../../Terms.md) is judged only when it stays on one line.
  A slash on a line of its own is the wrapped layout of the tag and stays as written.
  A tag whose attributes wrap still takes the space when the slash follows the last attribute, so `d="2"/>` becomes `d="2" />`.
- A tag with no attribute takes the space too, so `<None/>` becomes `<None />`.
- The rule skips tags in [preserved space](../Markup-behavior.md#what-it-leaves-alone), including those inside an XHTML `<pre>`.
  Text, comments, attributes and entities are never touched, because only the whitespace before the slash changes.
- Under a [profile](../Markup-behavior.md#profiles) that skips property elements, the tool leaves a tag inside one alone;
  the analyzer never skips property elements, so it still reports there.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule only where a file [enables](../../Terms.md) it.
- CSharpier writes the spaced form when it formats a project file, so the rule agrees with it.
- In the tool, while a [reprint](../../Terms.md) is on, this rule changes no tag inside any `<member>`, as [`stanza_markup_doc_reprint`](../../csharp/options/stanza_markup_doc_reprint.md) says.
  [`ZA0907`](../../csharp/rules/ZA0907-Separate-the-slash-of-a-self-closing-tag.md) writes the slash of a reprinted body.
