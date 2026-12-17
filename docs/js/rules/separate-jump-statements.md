# separate-jump-statements

**Level: stanza.**
By default, adds a blank line above a `return`, `throw`, `break` or `continue` when the [stanza](../../Terms.md) above it spans two or more lines.

```ts
// Before
function close(id) {
	const order = load(id);
	validate(order);
	order.close();
	return order;
}

// After
function close(id) {
	const order = load(id);
	validate(order);
	order.close();

	return order;
}
```

- The stanza is the statements directly above the jump that no blank line separates and no other enabled rule asks to separate.
  A statement that spans several lines is a stanza of several lines, and an import above the first statement ends the stanza.
- A comment line between the statements counts as a line of the stanza, and a comment directly above the jump moves with it.
- A jump that opens its block and a labeled `break` or `continue` are left alone.
- The `break` that closes a `case` is not judged, because it ends the section and not the logic above it.
- Where [`separate-guard-clauses`](separate-guard-clauses.md) also asks for the gap, the guard rule reports it.
- [`keep-two-units-together`](keep-two-units-together.md) wins the gap when both statements qualify for the two-unit rule.
  With that rule disabled, [`returnGaps`](#settings) can separate a return that shares no value with the first statement.
- This rule removes no blank line. [`keep-jump-with-binding`](keep-jump-with-binding.md) can remove one below a lone binding.

## Settings

```js
export default [{ settings: { stanza: { returnGaps: 'multiline' } } }];
```

`returnGaps` changes only a `return` with a value. The default, `multiline`, separates it from a stanza of two or more lines.
Both `multiline-or-unrelated` and `unrelated` also separate it from a single line when they share no value.
Any other setting value is an error.

```ts
// Before with multiline-or-unrelated and keep-two-units-together disabled
function finish(result) {
	audit();
	return result;
}

// After with multiline-or-unrelated and keep-two-units-together disabled
function finish(result) {
	audit();

	return result;
}
```

The rule compares the paths that statements on the preceding line read or bind with the paths the return reads.
Two paths match when they start at the same binding and every member of the shorter path matches in order from the start.
For example, `order` matches `order.total` in either direction, but `order.id` and `order.total` share no value.

- A declaration or an assignment can supply a value. Both `const { result } = load();` and `result = load();` stay tight above `return result;`.
- A call contributes its name and the values in its arguments.
  So `order.refresh();` stays tight above `return order;` but takes a blank line above `return order.total;`.
- An index or a call ends a path. For `items[i].label`, the rule reads `items` and `i`.
  It infers no aliases or side effects.
- A captured name counts, but a shadowing parameter, a TypeScript type and a name the return only assigns do not.
  A member such as `this.result` or `this.#result` counts where `this` has the same meaning, including inside an arrow function.
- JSX component names and expressions in props count. For example, `<UI.Card total={order.total} />` reads `UI.Card` and `order.total`.
  An HTML tag such as `<div />` reads no variable.

Only `unrelated` leaves a longer stanza tight when every statement is a single-line call directly on the name the return hands back.
An awaited call counts. A chain, an optional call, a computed method, a different receiver or `return result.value;` still takes a blank line.

```ts
// Unchanged with unrelated
async function finish(result) {
	await result.refresh();
	result.normalize();
	return result;
}
```

Another rule can still ask for a blank line, as [`separate-invocation-runs`](separate-invocation-runs.md) does after repeated calls to one method.

## C# counterpart

[ZA0013 - Separate a jump statement](../../csharp/rules/ZA0013-Separate-a-jump-statement.md).

## Rust counterpart

[`separate-jump-statements`](../../rust/rules/separate-jump-statements.md).

## Lua counterpart

[`separate-jump-statements`](../../lua/rules/separate-jump-statements.md).
