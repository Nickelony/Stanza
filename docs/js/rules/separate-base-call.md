# separate-base-call

**Level: stanza.**
Adds a blank line below an opening `super` call, above a closing one or both,
so the call to the parent stands apart from the member's own work.

```ts
// Before
class Panel extends Widget {
	constructor(options) {
		super(options);
		this.title = options.title;
		this.size = options.size;
	}

	dispose() {
		this.timer.dispose();
		this.stream.dispose();
		super.dispose();
	}
}

// After
class Panel extends Widget {
	constructor(options) {
		super(options);

		this.title = options.title;
		this.size = options.size;
	}

	dispose() {
		this.timer.dispose();
		this.stream.dispose();

		super.dispose();
	}
}
```

- The [`baseCallGaps`](#options) option selects which of these gaps the rule judges.
- A base call is a statement that calls through a chain that starts at `super`,
  such as `super(options);`, `super.render();`, `await super.load();` or `super.items.clear();`.
  An assignment such as `super.value = 1;` is no call, and neither is a call that passes `super.value` as an argument.
- The rule judges the block body of a constructor, a method, a getter, a setter and an object method.
  An arrow function and a nested block such as an `if` body are left alone, because a base call there is not the call the member extends.
- The opening call is the first statement below the guard clauses that open the body.
  [`separate-guard-clauses`](separate-guard-clauses.md) can ask for a blank line above it.
  This rule asks for one below it when the opening call is selected.
- The closing call is the last statement of the body. When selected, it takes a blank line above it.
  A base call alone in its body has no gap to set apart.
- `return super.load();` is a jump, so [`separate-jump-statements`](separate-jump-statements.md) judges the gap above it.
- A body of two single-line statements stays tight whether or not [`keep-two-units-together`](keep-two-units-together.md) is enabled, as its page says.
- A comment directly above the statement below the call moves with it, so the blank line goes above the comment.
- The guards are read as `separate-guard-clauses` reads them, by the [`guardRoots`](separate-guard-clauses.md#settings) setting, whether or not that rule is enabled.
- The rule has no tight counterpart; leave it disabled to keep base calls tight.

## Options

| Option | Default | Effect |
| --- | --- | --- |
| `baseCallGaps` | `"both"` | `"opening"` separates only the opening call from what follows. `"closing"` separates only the closing call from what precedes it. `"both"` selects both gaps. |

For example, `['error', { baseCallGaps: 'opening' }]` leaves the gap above a closing call to the other rules.
When the two calls are adjacent below a guard, either choice selects the gap between them.

## C# counterpart

[ZA0014 - Separate the base call](../../csharp/rules/ZA0014-Separate-the-base-call.md).
