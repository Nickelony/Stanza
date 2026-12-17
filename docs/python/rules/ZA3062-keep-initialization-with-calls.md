# ZA3062 - keep-initialization-with-calls

**Level: opt-in.**
Removes the blank line between a standalone initialization
and the single-line call or call chain on that name directly below it.

```python
# Before
def start():
    log()

    item = Item()

    item.first()
    item.second()

# After
def start():
    log()

    item = Item()
    item.first()
    item.second()

# Unchanged - the initialization is part of the preceding stanza
def start():
    log()
    item = Item()

    item.first()
    item.second()
```

```python
# Before
def start():
    log()

    item = Item()

    item.open().first()

# After
def start():
    log()

    item = Item()
    item.open().first()
```

- The initialization assigns a call, optionally awaited, to one plain name,
  and the statement below calls a method on that name, optionally awaited.
  Only calls link the chain, so a subscript or an attribute such as `item.child.first()` keeps the gap.
- A chain longer than one call keeps the gap
  when a call at any link matches `assertion-roots` or `guard-roots`,
  as `result.expect().to_equal(5)` does, an awaited link included.
- The bound name never counts on its own.
  A pattern without a dot is tested against the called names only.
- A dotted pattern such as `*.that` is tested against the path that starts at the bound name and runs up to each link,
  which is `item.a.that` in `item.a().that()`. [Patterns](../Configuration.md#patterns) owns the glob syntax.
- The initialization opens a body or follows a blank line, a blank line that another rule writes in the same fix included.
- A function docstring is no statement, so an initialization right below one opens the body,
  whatever the gap between them holds: blank lines, a comment or a joined `;`.
- A multi-line initialization, a multi-line call or chain,
  or a comment or a directive between them keeps the gap.
- A comment or a directive above the initialization keeps the gap, and so does a rule that keeps a run,
  such as [`ZA3055`](ZA3055-keep-statement-runs-together.md), when it would remove the blank line above.
- Only the first gap is removed. The invocation run rules judge later calls.
- A blank line another rule asks for inside the pair moves above it, as the [rule map](../../../py/docs/Rule-map.md#separation-a-keep-rule-displaces) says.

## C# counterpart

[ZA0062 - Keep an initialization with its calls](../../csharp/rules/ZA0062-Keep-an-initialization-with-its-calls.md).

## JS counterpart

[`keep-initialization-with-calls`](../../js/rules/keep-initialization-with-calls.md).

## Rust counterpart

[`keep-initialization-with-calls`](../../rust/rules/keep-initialization-with-calls.md).

## Lua counterpart

[`keep-initialization-with-calls`](../../lua/rules/keep-initialization-with-calls.md).
