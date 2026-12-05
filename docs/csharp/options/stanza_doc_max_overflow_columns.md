# stanza_doc_max_overflow_columns

Controls how many columns a documentation line may stand over its width at a low cost,
which [`stanza_doc_max_line_length`](stanza_doc_max_line_length.md) sets.
Default: `4`.
Read by the documentation layout rules, such as [`ZA0901`](../rules/ZA0901-Lay-out-a-documentation-comment.md),
and by the stanza-markup [reprint](../../Terms.md).

| Value                                           | Effect                                                                  |
| ----------------------------------------------- | ----------------------------------------------------------------------- |
| `0`                                             | a line stands over the width only when every break costs more           |
| a number from 1 to 1000                         | a line may stand over it by that many columns at the low cost           |
| below zero, above 1000, absent, or not a number | the default; the tool also reports a warning for a value it cannot read |

The example uses `stanza_max_line_length = 32` and `stanza_doc_min_tail_words = 3`,
with one tab of indentation,
which leaves 24 content columns as [`stanza_doc_max_line_length`](stanza_doc_max_line_length.md) measures them:

```csharp
// 4 (default) - the second line stands 2 columns over the width, which keeps the clause whole
	/// <returns>
	/// Binds the options from
	/// the configuration section,
	/// which the host reads
	/// at startup.
	/// </returns>

// 0 - no line may stand over the width, so the clause is split where it fits
	/// <returns>
	/// Binds the options
	/// from the configuration
	/// section, which the host
	/// reads at startup.
	/// </returns>
```

- The limit applies to each line on its own.
- The wrapper spends overflow only to avoid a [penalty](../../Terms.md):
  a line shorter than [`stanza_doc_min_line_words`](stanza_doc_min_line_words.md),
  a tail or fragment shorter than [`stanza_doc_min_tail_words`](stanza_doc_min_tail_words.md),
  or a [weak line end word](stanza_doc_weak_line_end_words.md).
- An unbreakable token may exceed the width whatever this key says.
