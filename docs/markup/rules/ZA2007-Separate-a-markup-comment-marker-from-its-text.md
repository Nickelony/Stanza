# ZA2007 - Separate a markup comment marker from its text

**Suggestion, off by default in the analyzer and on in `stanza-markup`.**
Puts a space between a markup comment marker, `<!--` or `-->`, and the text it touches.

```csharp
// Before
// language=xml
const string Project = """
	<Project>
	  <!--Groups every property of the build.-->
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <!-- Groups every property of the build. -->
	</Project>
	""";
```

- A comment under `xml:space="preserve"` or inside an [XHTML `<pre>`](../Markup-behavior.md#what-it-leaves-alone) stays as written.
- Under a [profile](../Markup-behavior.md#profiles) that skips property elements,
  the tool leaves a comment inside one alone; the analyzer never skips property elements, so it still reports there.
- An empty comment is left alone, because it has no text to separate from its markers.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- The [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule unless the file [disables](../../Terms.md) it.
