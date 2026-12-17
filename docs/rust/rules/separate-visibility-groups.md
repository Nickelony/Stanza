# separate-visibility-groups

**Level: stanza.**
Separates a run of two or more neighboring items of one kind and one visibility from the items beside it.

```rust
// Before
impl Total {
    pub fn new() -> Self { Self(0) }
    pub fn add(&mut self) {}
    fn check(&self) {}
    fn log(&self) {}
}

// After
impl Total {
    pub fn new() -> Self { Self(0) }
    pub fn add(&mut self) {}

    fn check(&self) {}
    fn log(&self) {}
}
```

- The visibilities are none, `pub`, `pub(crate)`, `pub(super)` and `pub(in path)`. `pub(self)` is the same as none.
- Each mix of kind and visibility is its own group, so `pub fn` items never run with private ones.
- The kinds are those of [`separate-item-groups`](separate-item-groups.md), which also runs at the Stanza level.
- The imports are left to [`separate-import-section`](separate-import-section.md) and [`separate-import-groups`](separate-import-groups.md).
- The rule needs no setting for the order of the groups, because a fix writes a blank line and never moves an item.
- `rustfmt` keeps a blank line between items and adds none, so it keeps the fix.
  It writes a short body such as `{ Self(0) }` over three lines, and then [`separate-multi-line-constructs`](separate-multi-line-constructs.md) sets the item apart too.

## C# counterpart

[ZA0018 - Separate modifier groups](../../csharp/rules/ZA0018-Separate-modifier-groups.md).

## Python counterpart

None. Python has no modifiers, and a decorated method is a definition.

## JS counterpart

[`separate-modifier-groups`](../../js/rules/separate-modifier-groups.md).
