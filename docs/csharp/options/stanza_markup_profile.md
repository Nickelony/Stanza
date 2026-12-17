# stanza_markup_profile

Controls the layout profile a markup file uses when extension-based selection is not enough.
Default: the profile that claims the file's extension unless `--profile` selects one.
Read by stanza-markup alone.

| Value                    | Effect                                                                |
| ------------------------ | --------------------------------------------------------------------- |
| a profile name, any case | the tool uses that profile unless `--profile` selects one             |
| anything else            | the tool ignores the key and reports a warning                        |
| absent                   | `--profile` wins if given, and the extension decides otherwise        |

- The [profiles table](../../markup/Markup-behavior.md#profiles) lists the profiles,
  the extensions each claims and the layout policy each one applies.
- [`stanza_markup_scope`](stanza_markup_scope.md) overrides the profile's scope even under `--profile`.
  An absent or invalid scope leaves the profile's own scope in force.
- Naming a file on the command line lays it out with the profile this key sets,
  even when no profile claims its extension.
- A directory scan collects only the files that a profile claims by extension,
  or that a matching section names a profile for.
- `--profile` overrides this key for every collected file,
  and it narrows a directory scan to the files that profile claims by extension.
- Under `--profile`, an invalid value of this key still warns.

To include another extension, name a profile for it in a matching section:

```ini
[*.template]
stanza_markup_profile = xml
```
