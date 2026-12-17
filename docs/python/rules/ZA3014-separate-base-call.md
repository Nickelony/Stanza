# ZA3014 - separate-base-call

**Level: stanza.**
Adds a blank line below an opening `super()` call, above a closing one or both,
so the base call stands apart from the work of the method.

```python
# Before
class Timer(Base):
    def start(self):
        super().start()
        self.ticks = 0
        self.running = True
        log("started")

# After
class Timer(Base):
    def start(self):
        super().start()

        self.ticks = 0
        self.running = True
        log("started")
```

```python
# Before
class Timer(Base):
    def stop(self):
        self.running = False
        self.ticks = 0
        super().stop()

# After
class Timer(Base):
    def stop(self):
        self.running = False
        self.ticks = 0

        super().stop()
```

- The [`base-call-gaps`](#options) option selects which of these gaps the rule judges.
- A base call is a statement that calls a member through a chain that starts at a `super()` call,
  such as `super().start()`, `await super().start()`, `super(Timer, self).start()` or `super().items.clear()`.
- An assignment such as `value = super().load()` is a declaration, and a returned base call is a jump that [`ZA3013`](ZA3013-separate-jump-statements.md) owns.
  A call that passes `super()` as an argument, and an explicit parent call such as `Base.start(self)`, are no base calls.
- The rule judges function bodies and leaves the body of an `if`, a loop or any other block alone.
- The opening call is the first statement below the docstring and the guard clauses that open the body,
  as [`ZA3012`](ZA3012-separate-guard-clauses.md) reads them, including the helpers that `guard-roots` lists.
  The rule asks for a blank line below the call when the opening call is selected.
- The closing call is the last statement. When selected, it takes a blank line above it.
  A base call alone in its body has no gap to set apart.
- The first statement stays against a function docstring, unless [`ZA3801`](ZA3801-separate-docstring-from-body.md) is enabled,
  which writes the blank line below it.
- A body of exactly two single-line statements belongs to [`ZA3054`](ZA3054-keep-two-units-together.md).
- A comment directly above the statement below the call moves with it, so the blank line goes above the comment.
- [`ZA3012`](ZA3012-separate-guard-clauses.md) asks for a blank line below the guards.
  If a selected closing call follows the guards directly, this rule asks for the same gap.
  The first rule in the [owner order](../../../py/docs/Rule-map.md#one-owner-per-gap) reports it, and the fixed text is the same.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `base-call-gaps` | `"both"` | Selects both gaps, only the gap below the opening call (`"opening"`) or only the one above the closing call (`"closing"`). |
| `guard-roots` | `[]` | The patterns that make a bare call a guard, so the opening base call may follow it. |

For example, `base-call-gaps = "opening"` leaves the gap above a closing call to the other rules.
When the two calls are adjacent below a guard, either choice selects the gap between them.

A pattern is a shell-style glob that matches the dotted path of the callee or any name along it, as the [configuration page](../Configuration.md#patterns) says.

## C# counterpart

[ZA0014 - Separate the base call](../../csharp/rules/ZA0014-Separate-the-base-call.md).

## JS counterpart

[`separate-base-call`](../../js/rules/separate-base-call.md).
