# ZA0306 - Keep the arrow on the signature line

**Suggestion, off by default.**
Moves an arrow that opens a line of its own up onto the signature line,
and leaves the expression on the line after it, one indent step deeper.

```csharp
// Before
private static Kind Pick(bool first)
	=> first ? Kind.One : Kind.Two;

// After - with ZA0305 enabled
private static Kind Pick(bool first) =>
	first ? Kind.One : Kind.Two;
```

- The expression gets a line of its own while [`ZA0305`](ZA0305-Break-the-expression-off-the-signature-line.md) is on, as it is at the `stanza` level.
  Where `ZA0305` is off, the expression joins the signature line.
- The rule measures no width.
- A comment beside the arrow keeps it where it is.
- A multi-line expression is left alone.
- [`ZA0307`](ZA0307-Put-the-arrow-on-the-line-after-the-signature.md) places the arrow the other way;
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
