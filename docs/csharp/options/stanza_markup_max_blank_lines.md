# stanza_markup_max_blank_lines

Controls the most blank lines a [gap](../../Terms.md) between two markup elements may keep.
Default: `1`.
Read by [`ZA2006`](../../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) and the markup [tight rules](../../Terms.md) of the analyzer,
on the literals that [`stanza_markup_literals`](stanza_markup_literals.md) picks, and by stanza-markup.

| Value                                           | Effect                                                                                    |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------- |
| `0`                                             | no cap. A tight rule still removes every blank line in a gap it owns                       |
| a number from 1 to 1000                         | the gap keeps at most that many                                                           |
| below zero, above 1000, absent, or not a number | the default; the tool also reports a warning for a value it cannot read                   |

```csharp
// Before - three blank lines between the two elements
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

// After - the cap of one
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

An absent or invalid cap uses the markup default even if [`stanza_max_blank_lines`](stanza_max_blank_lines.md) sets a different cap for C#.

A tight rule that a file [enables](../../Terms.md) removes every blank line in a gap it owns, whatever the cap says.
[`stanza_markup_scope`](stanza_markup_scope.md) says which gaps each rule owns.
Where [ZA2004](../../markup/rules/ZA2004-Separate-a-commented-markup-element.md) keeps a gap above a comment, the cap still applies.
Where a `#pragma` silences a tight rule over a literal, the cap takes the gaps that rule would have owned there.

A file that enables both halves from one source leaves the gap to the [default half](../../Terms.md),
so [ZA2002](../../markup/rules/ZA2002-Keep-multi-line-markup-elements-together.md) gives way to [ZA2001](../../markup/rules/ZA2001-Separate-multi-line-markup-elements.md),
and the cap cuts what that gap holds above the cap, as [ZA2006](../../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) does for any other gap.

That rule cuts every other gap above the cap back to the cap,
and its page states which gaps the cap reaches and when the tool applies it.
