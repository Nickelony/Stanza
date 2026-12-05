# stanza_markup_max_blank_lines

Controls the most blank lines a [gap](../../Terms.md) between two markup elements may keep.
Default: `1`.
Read by [`ZA2006`](../../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) and the markup [tight rules](../../Terms.md) of the analyzer,
on the literals that [`stanza_markup_literals`](stanza_markup_literals.md) picks, and by stanza-markup.

| Value                                           | Effect                                                                                    |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------- |
| `0`                                             | no cap: a gap is never cut back, and an enabled tight rule removes every blank line in it |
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

A tight rule that a file [enables](../../Terms.md) owns its whole gap,
whatever the cap says, and removes every blank line in it.
[ZA2002](../../markup/rules/ZA2002-Keep-multi-line-markup-elements-together.md) or [ZA2003](../../markup/rules/ZA2003-Keep-single-line-markup-elements-together.md) owns a gap,
as [`stanza_markup_scope`](stanza_markup_scope.md) decides.
Where a `#pragma` silences a tight rule over a literal, the cap takes the gaps that rule would have owned there.

[ZA2006](../../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md) cuts every other gap above the cap back to the cap,
and its page states which gaps the cap reaches and when the tool applies it.
