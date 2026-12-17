# stanza_markup_enabled

Controls whether a markup file takes part in a run of [`stanza-markup`](../../../dotnet/src/Nickelony.Stanza.Markup/README.md).
Default: `true`.
Read by stanza-markup alone.

| Value         | Effect                                                        |
| ------------- | ------------------------------------------------------------- |
| `true`        | the file is laid out like every other file its profile claims |
| `false`       | the file is taken out of the run                              |
| anything else | the file stays in the run, and the tool reports a warning     |

A section glob that ends in `/**` takes every file under that directory out of the run.
A `**/` needs a directory before the name, so `[**/Generated/**]` misses a `Generated` directory beside the `.editorconfig`.
This example skips a third-party directory and every directory named `Generated`, the one beside the file included:

```ini
[3rdParty/**]
stanza_markup_enabled = false

[Generated/**]
stanza_markup_enabled = false

[**/Generated/**]
stanza_markup_enabled = false
```

A file named on the command line that this key disables is skipped with a [note](../../markup/Markup-behavior.md#failures-and-warnings).
