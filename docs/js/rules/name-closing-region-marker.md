# name-closing-region-marker

**Level: stanza.**
Copies the whole name of a `// #region` comment, such as `Fields (mutable)`, to its `// #endregion` comment.

```ts
// Before
// #region Fields (mutable)
let count = 0;
// #endregion

// After
// #region Fields (mutable)
let count = 0;
// #endregion Fields (mutable)
```

- An unnamed region is left alone.
- A different name on the `#endregion` is replaced.
- The name stops at the first tool directive that starts a comment, such as `// eslint-disable-line`, `// @ts-ignore` or `/* istanbul ignore next */`,
  and the text after it is not copied: `// #region Fields // @ts-ignore // a note` names `// #endregion Fields`.
- A directive glued to the name is part of it: `// #region Fields// @ts-ignore` names `// #endregion Fields// @ts-ignore`.
- Any other text is copied, a `//` note included: `// #region Fields // a note` names `// #endregion Fields // a note`.
- The text after the keyword is the name, so a closing marker keeps only a separate note: whitespace, then `//` or `/*`.
  `// #endregion C#` is renamed, and `// #endregion Fields // done` stays.
- Nested regions pair each `#endregion` with the innermost open `#region`.
- A marker is read as [`separate-region-markers`](separate-region-markers.md) reads it, with or without the `#`.

## C# counterpart

[ZA0405 - Name the closing region directive](../../csharp/rules/ZA0405-Name-the-closing-region-directive.md).

## Python counterpart

[ZA3405 - name-closing-region-marker](../../python/rules/ZA3405-name-closing-region-marker.md), which copies the name of a `# region` comment to its `# endregion` comment.

## Rust counterpart

[`name-closing-region-marker`](../../rust/rules/name-closing-region-marker.md).

## Lua counterpart

[`name-closing-region-marker`](../../lua/rules/name-closing-region-marker.md).
