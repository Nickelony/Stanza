# ZA3024 - separate-narrowing-assertion-stanzas

**Level: opt-in.**
Separates a chain of narrowing assertions and the bindings it checks from the statement above.

```python
# Before
def ship(order_id):
    audit(order_id)
    order = find(order_id)
    assert order is not None
    send(order)

# After
def ship(order_id):
    audit(order_id)

    order = find(order_id)
    assert order is not None
    send(order)
```

- Each check must be a single-line `assert` that narrows a name in a form [`ZA3060`](ZA3060-keep-assertion-with-binding.md) reads.
  A run that includes an ordinary assertion or a call that `assertion-roots` lists stays in the assert phase of a test.
- [`ZA3023`](ZA3023-separate-checked-stanzas.md) judges a chain that includes a guard,
  such as a call that `guard-roots` lists, even if an assertion comes first.
  It owns a gap shared by the end of a guard chain and the start of an assertion stanza.
- The stanza includes the contiguous bindings above the assertions that they read.
  A comment ends the chain and stays with the statement below it.
- The rule judges the body of a function or compound statement, and leaves module and class bodies alone.
  It asks for no blank line below the chain or at the start of a body.
- Turn on `ZA3060` to keep the bindings with the assertions.
  Where [`ZA3061`](ZA3061-keep-dependent-bindings-together.md) keeps a longer group together, the blank line goes above it.

## C# counterpart

[ZA0024 - Separate a narrowing assertion stanza](../../csharp/rules/ZA0024-Separate-a-narrowing-assertion-stanza.md).

## JS counterpart

[`separate-narrowing-assertion-stanzas`](../../js/rules/separate-narrowing-assertion-stanzas.md).

## Lua counterpart

[`separate-narrowing-assertion-stanzas`](../../lua/rules/separate-narrowing-assertion-stanzas.md).
