# keep-two-units-together

**Level: stanza.**
Removes the blank line between the only two units of a container when each spans a single line.

```ts
// Before
function field(x) {
	const next = decode(x);

	return next.y;
}

// After
function field(x) {
	const next = decode(x);
	return next.y;
}
```

- With only two units, neither has a neighbor outside the pair to be separated from,
  so while this rule is enabled no other rule asks for anything there, and the one present is padding.
- While this rule is disabled, the [keep rules](../../../js/eslint-plugin/docs/Rule-map.md#rules-that-keep-a-pair-together),
  [`separate-checked-stanzas`](separate-checked-stanzas.md), [`separate-narrowing-assertion-stanzas`](separate-narrowing-assertion-stanzas.md)
  and [`separate-receiver-groups`](separate-receiver-groups.md) can judge the gap.
  [`separate-jump-statements`](separate-jump-statements.md#settings) can also separate an unrelated return with a value.
  The other rules leave the gap as written. The C# rules all judge it then.
- A container is a file, a block, a switch case, a class body, a static block, an interface body, a type literal or a `declare module` block.
- A comment between the two units, a trailing comment included, keeps the blank line.
- When either unit spans several lines, [`separate-multi-line-constructs`](separate-multi-line-constructs.md) asks for the blank line
  unless the [gap is joined](../../../js/eslint-plugin/docs/Quirks.md#gaps-where-no-rule-inserts-a-blank-line) or a [keep rule](../../../js/eslint-plugin/docs/Rule-map.md#rules-that-keep-a-pair-together) claims it.
- The rule skips a container that holds a function declaration, an import, a directive or a shebang, because other rules own those gaps.
  The comments that open a file are no unit here: the rule counts the two units below them.

## C# counterpart

[ZA0054 - Keep the two units of a container together](../../csharp/rules/ZA0054-Keep-the-two-units-of-a-container-together.md).

## Rust counterpart

[`keep-two-units-together`](../../rust/rules/keep-two-units-together.md).

## Lua counterpart

[`keep-two-units-together`](../../lua/rules/keep-two-units-together.md).
