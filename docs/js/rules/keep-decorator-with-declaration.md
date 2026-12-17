# keep-decorator-with-declaration

**Level: minimal.**
Removes the blank lines between two decorators, and between the last decorator and what it decorates.

```ts
// Before
@Component({ selector: 'app-root' })

@Injectable()

export class AppComponent {}

// After
@Component({ selector: 'app-root' })
@Injectable()
export class AppComponent {}
```

- The rule judges the decorators of a class, a member, an accessor and a parameter, at any depth.
- If a comment sits between two decorators or below the last one, the rule reports nothing, and the gap stays as written.
- A comment that trails a decorator on its line is not in the gap.
- A directive for the next line that trails a decorator is in the gap:
  `eslint-disable-next-line` or `oxlint-disable-next-line` in either kind of comment,
  or `deno-lint-ignore` in a line comment.
  It keeps the blank line and still points at the line below it.
- The rule reports at the start of a decorator,
  so a directive above the decorator, or `eslint-disable-line` on its first line, silences it.
  A `/* eslint-disable */` that trails the decorator starts after the report, so it does not.
- A decorator on the line of what it decorates has no gap to judge.
- The blank lines lie inside one unit, so the rule stands outside the [owner order](../../../js/eslint-plugin/docs/Rule-map.md#one-owner-per-gap),
  and a decorator on its own line still makes the unit multi-line for the other rules.
- Prettier removes the same blank lines, so the rule matters for a project that runs no formatter.

## C# counterpart

[ZA0701 - Keep an attribute with its declaration](../../csharp/rules/ZA0701-Keep-an-attribute-with-its-declaration.md).

## Python counterpart

[ZA3701 - keep-decorator-with-definition](../../python/rules/ZA3701-keep-decorator-with-definition.md).

## Rust counterpart

[`keep-attribute-with-item`](../../rust/rules/keep-attribute-with-item.md).
