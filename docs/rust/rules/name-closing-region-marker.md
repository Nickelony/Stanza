# name-closing-region-marker

**Level: stanza.**
Copies the whole name of a `// #region` comment, such as `Fields (mutable)`, to its `// #endregion` comment.

```rust
// Before
// #region Fields (mutable)
static mut COUNT: u32 = 0;
// #endregion

// After
// #region Fields (mutable)
static mut COUNT: u32 = 0;
// #endregion Fields (mutable)
```

- An unnamed region is left alone.
- A different name on the `#endregion` is replaced, and the rewritten marker is spelled `// #endregion`.
- Everything after `#endregion` reads as the name and is replaced, a note such as `// old` included,
  apart from a trailing `// stanza:` comment, which a rename keeps after the new name.
- A trailing `// stanza: ignore`, as in `// #endregion // stanza: ignore`, silences as a comment of its own on that line does.
  A trailing `// stanza: ignore-file` silences nothing, nor does a malformed directive such as `// stanza: ignor`.
- Nested regions pair each `#endregion` with the innermost open `#region`.
- A marker is read as [`separate-region-markers`](separate-region-markers.md) reads it, with or without the `#`.
- A closing marker of an empty region that [`remove-empty-regions`](remove-empty-regions.md) removes is not renamed.
- A region whose marker stands between fields, arms or elements, or between the doc comments or attributes of an item and the item,
  is not renamed, as [`separate-region-markers`](separate-region-markers.md) says.
- A `// stanza: ignore` comment on the closing marker, or among the comments inside the region directly above it, keeps the marker as written.
  Another paired marker ends that run of comments.
  A comment above the opening marker does not.
- A bare `// stanza: ignore` above an empty region keeps the region and lets this rule name its closing marker,
  as a bare `eslint-disable-next-line` does in Stanza for JS.
- `rustfmt` keeps comments as written, so it keeps the fix.

## C# counterpart

[ZA0405 - Name the closing region directive](../../csharp/rules/ZA0405-Name-the-closing-region-directive.md).

## Python counterpart

[ZA3405 - name-closing-region-marker](../../python/rules/ZA3405-name-closing-region-marker.md).

## JS counterpart

[`name-closing-region-marker`](../../js/rules/name-closing-region-marker.md).

## Lua counterpart

[`name-closing-region-marker`](../../lua/rules/name-closing-region-marker.md).
