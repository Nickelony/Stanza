# ZA1102 - Use a valid Stanza value

**Warning, on by default.**
Reports a value that a known `stanza_` key does not accept.
It is a [report-only rule](../../Terms.md), so it has no code fix.

```ini
// Before - the parameter limit falls back to its default
[*.cs]
stanza_max_parameters = abc

// After - set the intended limit by hand
[*.cs]
stanza_max_parameters = 5
```

- The message names the key, the value and the reason the reader rejects it.
  Search the `.editorconfig` and `.globalconfig` files for the key.
  The option page says what the reader uses instead.
- The check covers the settings that reach a C# file, including keys that only a tool applies.
  A later setting can replace a value before the check sees it, and `unset` clears it.
  A section that matches no C# file leaves its values to the tool that reads it.
- [ZA1101](ZA1101-Use-a-known-Stanza-key.md) reports an unknown key.
  Neither check judges a standard key such as `max_line_length` or a severity setting.
- A list reserves `none` in any case only as the whole value, ignoring surrounding spaces.
  Among other entries it must meet the same conditions as any entry.
  For example, `None,` names an element, but `None, ZA0206` contains an invalid diagnostic ID.
- A list with several invalid entries reports the first.
  A valid entry still applies where the reader skips a bad one.
  An invalid ID in the list of [listed rules](../Format-command-reference.md#listed-rules) stops `stanza-format`.
- The rule reports each distinct key and invalid value once per compilation,
  at the first token of the first source file by path where the report is visible.
  It skips generated files and first tokens hidden by `#line hidden`, a generated declaration or a `#pragma warning disable` that covers `ZA1102`.
- The check belongs to `Stanza.Configuration` and runs at every [level](../Presets.md).
  Set `dotnet_diagnostic.ZA1102.severity = none` to turn it off.
