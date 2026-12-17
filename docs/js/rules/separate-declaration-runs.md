# separate-declaration-runs

**Level: stanza.**
Separates a run of two or more neighboring declarations of one kind from the statements beside it.

```ts
// Before
const limit = 3;
const retries = 5;
let attempts = 0;
log(attempts);

// After
const limit = 3;
const retries = 5;

let attempts = 0;
log(attempts);
```

- A declaration is a `const`, `let`, `var`, `using` or `await using` statement, or a `type` alias.
- Declarations group by kind, so `const` and `let` are two runs. An `export` and a `declare` modifier make a kind of their own.
- A lone declaration stays tight against the statement below it, unless that statement starts a run of another rule.
- A declaration that awaits, such as `const data = await load();`, is a declaration, and [`separate-await-runs`](separate-await-runs.md) leaves it alone.

## Settings

`declarationShapes` defaults to `'split'`.
Array patterns such as `const [a, b] = pair;`, object patterns such as `const { a, b } = pair;` and plain names form separate runs.
With `'merge'`, declarations of one kind can share a run across shapes.
The C# and Python settings split two ways, destructuring from ordinary declarations, where this rule tells array patterns from object patterns too.

- A React hook such as `const [state, setState] = useState();` is an array pattern.
- Under `'split'`, a declaration whose declarators mix shapes forms no run with its neighbors.
- The keyword distinguishes `const`, `let` and `var`, and a type annotation makes no kind,
  so `const a: number = 1;` and `const b = 2;` share a run.
- The keep-run rule reads the same keys.

```js
export default [{ settings: { stanza: { declarationShapes: 'split' } } }];
```

## C# counterpart

[ZA0002 - Separate declaration runs](../../csharp/rules/ZA0002-Separate-declaration-runs.md)
and [ZA0003 - Separate same-type declaration runs](../../csharp/rules/ZA0003-Separate-same-type-declaration-runs.md).

## Rust counterpart

[`separate-declaration-runs`](../../rust/rules/separate-declaration-runs.md).

## Lua counterpart

[`separate-declaration-runs`](../../lua/rules/separate-declaration-runs.md).
