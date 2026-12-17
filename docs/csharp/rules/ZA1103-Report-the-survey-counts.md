# ZA1103 - Report the survey counts

**Suggestion, on by default.**
Experimental, and silent unless [`stanza_survey`](../options/stanza_survey.md) is `true`.
A 1.x release may change the key and the shape of the report.
Reports each file it reads, how many places in it already follow each counted rule and how many calls each receiver has.
It is a [report-only rule](../../Terms.md), so it has no code fix, and it is no finding of any rule.

```ini
// Before - the key is off, so the rule reports nothing
[*.cs]
stanza_survey = false

// After - set by hand, so each file reports itself and its counts
[*.cs]
stanza_survey = true
```

- Each file reports `stanza_survey file`, a file with no counted place too, so the messages name every file the analyzers read.
  A file that turns off the key a global config turns on reports `stanza_survey off` instead.
- Each other message holds one count: `stanza_survey followed ZA0001 3` says that three gaps in the file hold the blank line `ZA0001` asks for,
  and `stanza_survey receiver db 12` says that twelve call statements start from `db`.
- Receiver names are case-sensitive. For example, `db` and `Db` have separate counts.
- A file with no followed place for a rule reports no line for it.
- The counted rules are the single rules `ZA0001`, `ZA0002`, `ZA0004`, `ZA0007`, `ZA0009`, `ZA0010`,
  `ZA0013`, `ZA0017`, `ZA0019`, `ZA0051`, `ZA0203`, `ZA0206` and `ZA0951`.
  A rule that is half of a [pair](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) never counts.
- The rule reports at the start of the file, so the severity lines of an `.editorconfig` reach it,
  and ahead of any `#line` directive, so the log names the file itself.
- In a file with a `#line hidden` directive, the error log drops the report, so the survey leaves the file out.
- Roslyn runs no analyzer on a generated file, so such a file reports no message, `stanza_survey file` included.
  A file that does not set the key costs one read of the key.
- The rule is in `Stanza.Configuration`, so `dotnet_analyzer_diagnostic.category-Stanza.Layout.severity` leaves it alone.
  `dotnet_diagnostic.ZA1103.severity = none` turns it off whatever the key says.
- The rule sits outside the [levels](../Presets.md), like a configuration check, so every level leaves it on.
  The key is experimental, so a project reads the counts from an `ErrorLog` and nowhere else.
