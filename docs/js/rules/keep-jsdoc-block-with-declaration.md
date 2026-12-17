# keep-jsdoc-block-with-declaration

**Level: minimal.**
Removes the blank lines between a JSDoc block and the declaration it documents.

```ts
// Before
/** Reads the options from a file. */

export function load(path: string) {}

// After
/** Reads the options from a file. */
export function load(path: string) {}
```

The rule judges a function, a class, a variable declaration, an interface, a type alias, an enum, a namespace
and an `export` of any of them.
It judges any `export default`, `export default foo;` and `export default { a: 1 };` included.
It judges the members of a class, an interface, a type literal and an enum, and the properties of an object literal, too:

```ts
// Before
class Reader {
	/** The path of the file. */

	readonly path: string;

	/** Reads the next line. */


	next() {}
}

// After
class Reader {
	/** The path of the file. */
	readonly path: string;

	/** Reads the next line. */
	next() {}
}
```

- A JSDoc block is a `/**` comment. A `/*` or `//` comment, a `/*!` banner and a `/***` banner are left as written.
  So is a tool directive behind the two stars, such as `/** @ts-ignore */`, which no rule of JS Stanza reads as a JSDoc block.
- A block above a decorator is judged, because the decorator belongs to the declaration.
  A block below a decorator is left alone, as [`ZA0905`](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md)
  leaves a comment that follows an attribute list.
- If another comment stands among the blank lines, the rule reports nothing, as `ZA0905` does.
- A block that carries a file-level tag names the file and documents no declaration, so the rule leaves it alone,
  and [`separate-file-header`](separate-file-header.md) reads it at the top of a file as the header.
  The tags are `@file`, `@fileoverview`, `@overview`, `@license`, `@copyright`, `@preserve`, `@module` and `@packageDocumentation`.
- A tag counts only at the start of a line of the comment, after optional whitespace and a `*`.
  A tag in mid-line, an inline `{@link}` and an address such as `a@copyright.org` are no tags, so the rule judges such a block.
- A block in the head of a `for` loop is left alone, because no documentation tool reads a block there.
- A block above a statement that is no declaration documents nothing, so the rule leaves it.
  A call, an assignment, an import, a directive such as `'use strict'`, an export list and a `case` all count.
- A block above a closing brace, or at the end of a file, documents nothing either.
- A block that trails code on its first line is a trailing comment, not a lead, and is left alone.
- The rule removes only blank lines, and a line that holds spaces counts as one.
  The blank line above the block belongs to the rules that judge that gap.
- While the rule is enabled, the other rules read a block as leading its declaration.
  So a rule that adds a blank line writes it above the block, as it does above any comment, and every fix settles in one pass.
- A disable comment above the block silences the rule, and the other rules then read the gap as written.
- An empty region between the block and its declaration that [`remove-empty-regions`](remove-empty-regions.md) removes is no comment in the gap.
  That rule's fix takes the blank lines with the region, so this rule reports nothing there.
- No rule writes a blank line below a JSDoc block, so the rule has no pair and no owner order.
- Prettier keeps the blank lines of the result, so a format never writes one back.

```ts
// Unchanged - a comment in the gap
/** Reads the options from a file. */

// Falls back to the defaults.
export function load() {}

// Unchanged - a block with a file-level tag
/** @license MIT */

export function load() {}

// Unchanged - a block that documents nothing
/** Starts the run. */

start();
```

## C# counterpart

[ZA0905 - Keep a documentation comment with its declaration](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md).

## Python counterpart

[ZA3905 - keep-docstring-with-body](../../python/rules/ZA3905-keep-docstring-with-body.md), the docstring below a function head.

## Rust counterpart

[`keep-doc-comment-with-item`](../../rust/rules/keep-doc-comment-with-item.md).

## Lua counterpart

[`keep-doc-comment-with-declaration`](../../lua/rules/keep-doc-comment-with-declaration.md).
