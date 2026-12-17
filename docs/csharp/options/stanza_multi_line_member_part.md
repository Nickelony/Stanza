# stanza_multi_line_member_part

Controls which parts of a member make it multi-line for the body-shape rules,
and whether the arrow counts toward width.
Default: `either`.
Read by the body-shape rules
[`ZA0301`](../rules/ZA0301-Use-a-block-body-for-a-multi-line-member.md),
[`ZA0302`](../rules/ZA0302-Use-an-expression-body-for-a-single-line-member.md),
[`ZA0303`](../rules/ZA0303-Use-a-block-body-for-a-multi-line-value-member.md),
[`ZA0304`](../rules/ZA0304-Use-an-expression-body-for-a-single-line-value-member.md) and
[`ZA0305`](../rules/ZA0305-Break-the-expression-off-the-signature-line.md).

| Value         | Effect                                                                                                | Counts the arrow |
| ------------- | ----------------------------------------------------------------------------------------------------- | ---------------- |
| `body`        | a member is multi-line when its expression body spans more than one line, whatever the signature does | no               |
| `signature`   | a member is multi-line when its signature does, whatever the expression body does                     | yes              |
| `either`      | a member is multi-line when its signature or its expression body does                                 | yes              |
| `both`        | a member is multi-line when its signature and its expression body each span more than one line        | no               |
| anything else | as `either`                                                                                           | yes              |

Where the arrow counts, its space and `=>` must fit on the line the arrow lands on,
for the body-shape rules that measure a width, such as [`ZA0302`](../rules/ZA0302-Use-an-expression-body-for-a-single-line-member.md) and [`ZA0305`](../rules/ZA0305-Break-the-expression-off-the-signature-line.md).

The body-shape rules that give a member a block body ask for one of each member this key marks as multi-line.

The code below holds three expression-bodied methods that wrap in different places.
Under `either`, ZA0301 asks for a block body on every one of them.
`body` leaves `WrappedSignature` as an expression body, `signature` leaves `WrappedBody`,
and `both` leaves `WrappedSignature` and `WrappedBody` as expression bodies and asks for a block body only on `Both`.

```csharp
internal sealed class C
{
	internal int WrappedSignature(
		int first,
		int second
	) => first + second;

	internal int WrappedBody(int first) =>
		first
		+ first;

	internal int Both(
		int first,
		int second
	) =>
		first
		+ second;
}
```
