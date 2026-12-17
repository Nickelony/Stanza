# keep-backing-field-with-property

**Level: opt-in.**
Removes blank lines between a private field and the adjacent accessors that alone use it.

```ts
// Before
class Item {
	#value = 0;

	get size() { return this.#value; }

	set size(n) { this.#value = n; }
}

// After
class Item {
	#value = 0;
	get size() { return this.#value; }
	set size(n) { this.#value = n; }
}
```

- A `#field` or a TypeScript `private` field must stand directly above a getter or setter that uses it.
  The field and accessor must both be static or both belong to the instance.
  The rule skips fields with computed keys and fields marked `declare`.
- An adjacent matching setter or getter joins the group when it uses the field too.
  The order can go either way. A second accessor that never uses the field stays outside the group.
- The rule reads direct uses through `this` or, for a static field, the class name.
  Accessor keys must be names or literals. Decorators travel with the member.
- A matching access elsewhere in the class, including in an initializer, constructor or nested class, prevents the join.
  So does a matching access through another object or inside a nested function that can rebind `this`.
- A JSX tag that uses the field name as a member, such as `<this._view.Widget />` for `_view`, prevents the join
  even when the tag uses another receiver.
- The rule checks the written keys without a type checker. A matching destructuring key or a dynamic key
  can hide a use of a TypeScript `private` field, so the rule skips it. It cannot see reflection or uses outside the class.
- Comments and directives in a gap protect it. A comment above the first accessor prevents the group from forming.
- A [displaced separation](../../../js/eslint-plugin/docs/Rule-map.md#rules-that-keep-a-pair-together) moves above the field.
  [`keep-two-units-together`](keep-two-units-together.md) owns the gap in a class of two single-line members while enabled.

## C# counterpart

[ZA0065 - Keep a backing field with its property](../../csharp/rules/ZA0065-Keep-a-backing-field-with-its-property.md).
