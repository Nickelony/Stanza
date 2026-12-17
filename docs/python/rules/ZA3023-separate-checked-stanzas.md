# ZA3023 - separate-checked-stanzas

**Level: opt-in.**
Separates a guard chain and the bindings it checks from neighboring statements.

```python
# Before
async def start(session, session_id):
    service = CartService(session)
    cart = await service.get_cart(session_id)
    if cart is None:
        return None
    publish(cart)

# After
async def start(session, session_id):
    service = CartService(session)

    cart = await service.get_cart(session_id)
    if cart is None:
        return None

    publish(cart)

# Unchanged - the chain has no guard
def start():
    log()
    cart = load()
    assert cart is not None
    publish(cart)
```

The examples run the rule alone. At the `stanza` level, [`ZA3058`](ZA3058-keep-guard-with-binding.md)
keeps the guard with its binding even when [`ZA3001`](ZA3001-separate-multi-line-constructs.md) would separate them.

- A checked stanza is a chain of guards and the bindings directly above it whose names the chain reads.
  A binding the chain does not read stays above the stanza.
- A guard is an `if` without `else` whose body is one jump, or a call that `guard-roots` lists.
  The value a guard returns does not matter.
- A narrowing `assert` can join a guard chain, even as its first check.
  [`ZA3024`](ZA3024-separate-narrowing-assertion-stanzas.md) judges a chain of narrowing assertions alone.
  A run that holds any other assert or a call that `assertion-roots` lists is the assert phase of a test and does not count.
- No blank line goes at the start or at the end of a body.
  [`ZA3013`](ZA3013-separate-jump-statements.md) owns a jump below the stanza while it is enabled and applies there.
- A comment breaks a chain and stays with the statement it heads.
- [`ZA3012`](ZA3012-separate-guard-clauses.md) owns the lower border of a chain that opens a body,
  and [`ZA3019`](ZA3019-separate-import-section.md) the gap below an import, while they are enabled.
- The rule judges the body of a function and of a compound statement such as `if`, `for` or `try`, at module level too.
  It leaves the statements of a module and of a class body alone.
- When a keep rule such as [`ZA3061`](ZA3061-keep-dependent-bindings-together.md) keeps the bindings above the stanza
  together, the upper blank line goes above the whole kept group.
- Enable the binding keep rules to remove blank lines inside the stanza.

## C# counterpart

[ZA0023 - Separate a checked stanza](../../csharp/rules/ZA0023-Separate-a-checked-stanza.md).

## JS counterpart

[`separate-checked-stanzas`](../../js/rules/separate-checked-stanzas.md).

## Rust counterpart

[`separate-checked-stanzas`](../../rust/rules/separate-checked-stanzas.md).

## Lua counterpart

[`separate-checked-stanzas`](../../lua/rules/separate-checked-stanzas.md).
