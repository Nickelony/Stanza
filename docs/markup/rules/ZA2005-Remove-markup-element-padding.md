# ZA2005 - Remove markup element padding

**Suggestion, off by default.**
Removes the blank lines between the start tag of an element and its first item, and between its last item and its end tag.

```csharp
// Before
// language=xml
const string Project = """
	<Project>

	  <PropertyGroup>
	    <TargetFramework>net8.0</TargetFramework>

	  </PropertyGroup>
	</Project>
	""";

// After
// language=xml
const string Project = """
	<Project>
	  <PropertyGroup>
	    <TargetFramework>net8.0</TargetFramework>
	  </PropertyGroup>
	</Project>
	""";
```

- An item is an element, a comment or a processing instruction. A comment at the edge of an element keeps its text and its place.
- A comment that stands on the line of a tag belongs to that tag, so the padding is measured from the end of the comment.
- A blank line between two elements is not padding. [`ZA2001`](ZA2001-Separate-multi-line-markup-elements.md) to [`ZA2004`](ZA2004-Separate-a-commented-markup-element.md) and [`ZA2006`](ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) own it.
  The blank-line cap and the scope of those rules do not change this one: every blank line beside a tag goes.
- An element with text of its own stays as written, because the whitespace is part of its content.
  That covers text, a CDATA section and a reference such as `&#10;`, beside the child elements or instead of them.
  An element inside such text is judged by its own content.
- A subtree under `xml:space="preserve"` keeps its padding.
  `xml:space="default"` reopens it except inside an [XHTML `<pre>`](../Markup-behavior.md#what-it-leaves-alone).
- Under a [profile](../Markup-behavior.md#profiles) that skips property elements, the tool leaves everything inside one alone;
  the analyzer never skips property elements, so it still reports there.
- The analyzer reads only the raw string literals that [`stanza_markup_literals`](../../csharp/options/stanza_markup_literals.md) picks, by default those marked as XML.
  No [level](../../csharp/Presets.md) enables the rule, so there only its own severity line does, the line `stanza-markup` reads too.
- Unlike `ZA2001`, the [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md) tool applies this rule only where a file [enables](../../Terms.md) it.
- CSharpier removes this padding when it formats a project file, so the rule agrees with it.
- In the tool, while a [reprint](../../Terms.md) is on, this rule removes nothing inside any `<member>`, as [`stanza_markup_doc_reprint`](../../csharp/options/stanza_markup_doc_reprint.md) says.
  [`ZA0903`](../../csharp/rules/ZA0903-Remove-documentation-padding.md) removes the padding of a reprinted body.
