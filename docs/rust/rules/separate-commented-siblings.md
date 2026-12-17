# separate-commented-siblings

**Level: stanza.**
Adds a blank line above a plain comment that leads a single-line statement or item, so a comment introduces a group.

```rust
// Before
open();
// Write the body.
write();

// After
open();

// Write the body.
write();
```

- The rule asks for the gap only when both neighbors span one line, because [`separate-multi-line-constructs`](separate-multi-line-constructs.md) owns the others.
- A plain comment is a `//` or `/* */` comment, a `////` or `/***` banner included.
  A doc comment documents its item and leads no group,
  but one that documents nothing is a plain comment, as [`separate-documented-siblings`](separate-documented-siblings.md) says.
- Several plain comments can share a line, as in `/* a */ /* b */`. The blank line goes above them.
- A run of comments that holds the doc comment of an item belongs to `separate-documented-siblings`,
  so this rule leaves it alone, whether or not that rule is on.
- A `// stanza: ignore` comment silences a rule and leads no group.
- A paired `// #region` or `// #endregion` marker is a unit of its own, which [`separate-region-markers`](separate-region-markers.md) judges.
- A comment separated from the unit below by a blank line is not leading it.
- A comment that trails the unit above stays with it.
- The rule judges the statements of a block and the items of a file, a `mod`, an `impl`, a `trait` or an `extern` block.
  The fields of a `struct` and the variants of an `enum` keep their comments tight, so a comment above one adds no blank line.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0016 - Separate a commented sibling](../../csharp/rules/ZA0016-Separate-a-commented-sibling.md).

## Python counterpart

[ZA3016 - separate-commented-siblings](../../python/rules/ZA3016-separate-commented-siblings.md).

## JS counterpart

[`separate-commented-siblings`](../../js/rules/separate-commented-siblings.md).

## Lua counterpart

[`separate-commented-siblings`](../../lua/rules/separate-commented-siblings.md).
