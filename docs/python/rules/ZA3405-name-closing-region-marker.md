# ZA3405 - name-closing-region-marker

**Level: stanza.**
Copies the whole name of a `# region` comment, such as `Fields (mutable)`, to its `# endregion` comment.

```python
# Before
# region Fields (mutable)
count = 0
# endregion

# After
# region Fields (mutable)
count = 0
# endregion Fields (mutable)

# Unchanged - an unnamed region has no name to copy
# region
count = 0
# endregion
```

- A different name on the `# endregion` is replaced.
- A pair that [`ZA3401`](ZA3401-separate-region-markers.md) leaves to the formatter keeps its closing name.
- The name stops at the first tool directive on the `# region` line, such as `# noqa`, `# type:` or `# fmt:`, spaced or glued to the name,
  and the text after it is not copied: `# region Fields # noqa # a note` names `# endregion Fields`.
- Any other text is copied, a `#` note included: `# region Fields # a note` names `# endregion Fields # a note`.
- The text after the keyword is the name, so a closing marker keeps only a separate note: whitespace, then a `#`.
  `# endregion C#` is renamed, and `# endregion Fields # done` stays.
- Nested regions pair each `# endregion` with the innermost open `# region`.
- A marker is read as [`ZA3401`](ZA3401-separate-region-markers.md) reads it, with or without the space after the `#`.

## C# counterpart

[ZA0405 - Name the closing region directive](../../csharp/rules/ZA0405-Name-the-closing-region-directive.md).

## JS counterpart

[`name-closing-region-marker`](../../js/rules/name-closing-region-marker.md).

## Rust counterpart

[`name-closing-region-marker`](../../rust/rules/name-closing-region-marker.md).

## Lua counterpart

[`name-closing-region-marker`](../../lua/rules/name-closing-region-marker.md).
