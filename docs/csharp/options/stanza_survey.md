# stanza_survey

**Experimental.** Makes the analyzers report, for each file, the counts a survey of a codebase reads.
It sits in no [level](../Presets.md), and a 1.x release may change the key, its values and the shape of the report.
Default: `false`.
Read by [`ZA1103`](../rules/ZA1103-Report-the-survey-counts.md), which writes the counts.

| Value         | Effect                                                         |
| ------------- | -------------------------------------------------------------- |
| `true`        | `ZA1103` names the file and reports its counts                 |
| `false`       | `ZA1103` reports nothing for the file                          |
| anything else | as `false`, so nothing is counted                              |

With the key on, each file reports a line that names it,
one line for every counted rule that has a followed place, and one for every receiver:

```text
stanza_survey file
stanza_survey followed ZA0001 3
stanza_survey receiver db 12
```

- `file` names a file the analyzers read, so a survey measures the lines of that file and of no other.
  Roslyn runs no analyzer on a file it treats as generated, so such a file never names itself.
- A file whose own config turns the key off while a global config turns it on, as the build of a survey does,
  reports `stanza_survey off` and nothing else, so the survey can say which project leaves files out.
- `followed` counts the places in the file that already follow a rule, such as a gap that already holds the blank line `ZA0001` asks for.
  A place the rule reports is not followed, so the places of a rule are its findings and its followed places added.
- Only a rule that is not half of a [pair](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) counts,
  because the findings of one half are the places that follow the other.
- A rule counts its places whether or not it is on, and reads the severities of the file for the rules it defers to,
  so run the survey with the rules on that the proposal would decide between.
- `receiver` counts the call statements of the file by the name their chain starts from, such as `db` for `db.Users.Add(x)`.
  It reads no [`stanza_receiver_roots`](stanza_receiver_roots.md) and names only the identifier.
- A file that names `GeneratedCode` or `CompilerGenerated` reports nothing, not even `file`, so the survey leaves the whole file out.
- The counts reach an `ErrorLog` as the message text of each diagnostic, which [`ZA1103`](../rules/ZA1103-Report-the-survey-counts.md) reports at the start of the file.
  A file with a `#line hidden` directive keeps no report in the log, so the survey leaves it out.
