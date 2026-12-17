# separate-multi-line-tail-expressions

**Level: opt-in.**
Adds a blank line above the expression that ends a block and gives its value, the implicit return, when it spans several lines.

```rust
// Before
fn label(code: u32) -> String {
    let name = lookup(code);
    match name {
        Some(name) => name,
        None => String::new(),
    }
}

// After
fn label(code: u32) -> String {
    let name = lookup(code);

    match name {
        Some(name) => name,
        None => String::new(),
    }
}
```

- The value of a block is its last expression with no semicolon, where something uses it.
- The body of a function that returns something other than `()` and the body of a closure use it.
  So do a block that is an initializer or an argument, and a block, `if` or `match` whose own value is used.
- The last expression of a function with no return type, or of a loop body, is a statement,
  which [`separate-multi-line-constructs`](separate-multi-line-constructs.md) judges.
  A loop and an `if` with no `else` give no value, so they are statements too, and a `return` is a jump.
- A single-line value stays tight against the statement above it.
- Nearly every function ends in a value, so the gap is a rule of its own, which no level turns on.
- [`separate-multi-line-constructs`](separate-multi-line-constructs.md) leaves the gap between a single-line statement and a multi-line value to this rule.
  It still sets a multi-line statement apart from the value below it.
- A comment directly above the value moves with it, so the blank line goes above the comment.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

None. C# has no implicit return. The nearest rule is
[ZA0013 - Separate a jump statement](../../csharp/rules/ZA0013-Separate-a-jump-statement.md),
which [`separate-jump-statements`](separate-jump-statements.md) ports for an explicit `return`.

## Python counterpart

None. A Python function returns a value only through `return`. The nearest rule is
[ZA3013 - separate-jump-statements](../../python/rules/ZA3013-separate-jump-statements.md).

## JS counterpart

None. A JS block returns a value only through `return`. The nearest rule is
[`separate-jump-statements`](../../js/rules/separate-jump-statements.md).
