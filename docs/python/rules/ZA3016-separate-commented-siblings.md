# ZA3016 - separate-commented-siblings

**Level: stanza.**
Adds a blank line above a comment that leads a single-line statement, so a comment introduces a group.

```python
# Before
open_file()
# Reads the file.
read_file()

# After
open_file()

# Reads the file.
read_file()
```

- The rule asks for the gap only when both neighbors are one line each, because [`ZA3001`](ZA3001-separate-multi-line-constructs.md) owns the others.
- A comment separated from the unit below by a blank line is not leading it.
- A comment that trails the unit above stays with it, and so does a comment indented deeper than the unit below, as at the end of an `if` body.
- The gap below the file header is left to [`ZA3022`](ZA3022-separate-file-header.md),
  so a comment that leads a suppression block below the header takes no blank line from this rule.
- A [tool directive](../../../py/docs/Quirks.md#comments) does not lead a group:
  `# type: ignore`, `# noqa`, `# pragma: no cover`, `# pylint: disable=...`, `# fmt: off`, `# isort: skip`, `# mypy: ...`, `# pyright: ...`
  and similar comments annotate the line below and stay adjacent.
- A paired `# region` or `# endregion` marker leads nothing while [`ZA3401`](ZA3401-separate-region-markers.md) is on,
  and neither does a marker of an empty region that [`ZA3407`](ZA3407-remove-empty-regions.md) removes.
  Otherwise a marker is a comment like any other.
- While [`ZA3403`](ZA3403-separate-suppression-blocks.md) or [`ZA3404`](ZA3404-remove-suppression-block-padding.md) is on,
  a comment below the closing comment of a suppression block leads its own group, so the blank line goes below the closing comment.
- A class body is judged too, so a commented attribute stands apart from the attribute above it.

## C# counterpart

[ZA0016 - Separate a commented sibling](../../csharp/rules/ZA0016-Separate-a-commented-sibling.md),
which leaves the documentation comments of declarations to [ZA0015](../../csharp/rules/ZA0015-Separate-a-documented-sibling.md).
Python has no documentation comment above a unit, because a docstring sits in its body, so this rule counts every comment.

## JS counterpart

[`separate-commented-siblings`](../../js/rules/separate-commented-siblings.md),
which leaves a JSDoc block to [`separate-documented-siblings`](../../js/rules/separate-documented-siblings.md), a rule Python has no counterpart for.

## Rust counterpart

[`separate-commented-siblings`](../../rust/rules/separate-commented-siblings.md).

## Lua counterpart

[`separate-commented-siblings`](../../lua/rules/separate-commented-siblings.md).
