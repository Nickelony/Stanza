# keep-member-runs-together

**Level: opt-in.**
Removes the blank lines inside a run of single-line items, fields or variants that the enabled group rules read as one.

```rust
// Before
const FIRST: u8 = 1;

const SECOND: u8 = 2;

const THIRD: u8 = 3;

// After
const FIRST: u8 = 1;
const SECOND: u8 = 2;
const THIRD: u8 = 3;
```

- The rule has no list of kinds. It reads the runs of [`separate-item-groups`](separate-item-groups.md)
  and [`separate-visibility-groups`](separate-visibility-groups.md) that are on.
  Where the visibility rule is on, two items of one kind with another visibility are two runs.
- The fields of a `struct` and the variants of an `enum` are one run while
  [`separate-multi-line-fields-and-variants`](separate-multi-line-fields-and-variants.md) is on.
- The rule judges nothing in a body whose rules are all off.
- The rule removes a blank line only between two single-line members with no comment between them.
  A comment, a doc comment, a trailing comment or a multi-line member ends the run, and so does a `use` declaration.
- A blank line between two sections stays as written, a section being two members or more of one run with no blank line between them.
  A lone member beside a section joins it, and so do two lone members.
  A lone member between two sections keeps both its blank lines.
- The rule never removes a blank line another enabled rule asks for, so the blank lines around a run stay or are written.
- A body of two members belongs to [`keep-two-units-together`](keep-two-units-together.md) while that rule is on.
- `rustfmt` adds no blank line between items, so it keeps the fix.

## C# counterpart

[ZA0056 - Keep a run of members together](../../csharp/rules/ZA0056-Keep-a-run-of-members-together.md).

## Python counterpart

[ZA3056 - keep-member-runs-together](../../python/rules/ZA3056-keep-member-runs-together.md).

## JS counterpart

[`keep-member-runs-together`](../../js/rules/keep-member-runs-together.md).
