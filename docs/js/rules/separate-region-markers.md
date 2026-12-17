# separate-region-markers

**Level: stanza.**
Writes a blank line on each side of a `// #region` or a `// #endregion` comment,
except beside a bracket or the header of the block that holds it, or another marker.

```ts
// Before
function total(items: number[]) {
	let sum = 0;
	// #region Loop
	for (const item of items) {
		sum += item;
	}
	// #endregion
	return sum;
}

// After
function total(items: number[]) {
	let sum = 0;

	// #region Loop

	for (const item of items) {
		sum += item;
	}

	// #endregion

	return sum;
}
```

- A marker is a `//` comment that stands alone on its line and starts with `region` or `endregion`, with or without the `#`.
  VS Code folds the same comments.
  A `/* #region */` comment, a marker that trails code and marker text inside a string or a template are not markers.
- The rule judges the markers that pair: each `#endregion` closes the innermost open `#region`,
  so an opening marker with no closing one is left alone.
- A marker that pairs with none is an ordinary comment, so it moves with a paired marker below it and the blank line goes above it.
- A marker beside another marker gets no blank line, so the two markers of an empty region stay tight.
  A marker beside the opening or closing comment of a [suppression block](separate-suppression-blocks.md) gets none either,
  and a blank line already there stays as written.
- A suppression comment that pairs with none is an ordinary comment, so it moves with the marker.
- A marker directly below an opening bracket, a `${`, the colon of a `case` or a statement label gets no blank line above it.
  The head of an `if`, a loop or a `with` that has no braces, and a braceless `else` or `do`, counts as a header too.
- A marker directly above a closing bracket gets no blank line below it, because no unit stands there.
- A marker at the start of a file gets no blank line above it, and one at the end gets none below it.
- A comment directly above a marker moves with it, so the blank line goes above the comment.
- A blank line this rule writes beside a paired marker counts as written for its gap,
  so [`separate-commented-siblings`](separate-commented-siblings.md) asks for none there while this rule is on.
  Turn this rule off to give those gaps back.
- A gap where the rule writes only the line below an opening marker stays with the rules that judge it,
  so another rule still writes its own blank line above the comments.
  A blank line below an opening marker does not stand in for that line.
- While [`remove-empty-regions`](remove-empty-regions.md) is on, a marker beside an empty region is judged as if the region were gone,
  and that rule writes the blank line when it removes the region.
- An empty region that a directive keeps from [`remove-empty-regions`](remove-empty-regions.md) is padded like any other:
  a blank line goes above its `// #region` and below its `// #endregion`, and none between the two markers.

```ts
// Before
const a = 1;
// #region Names
const b = 2;
// #endregion
const c = 3;

// After
const a = 1;

// #region Names
const b = 2;
// #endregion

const c = 3;
```

## Options

| Option | Default | Effect |
| --- | --- | --- |
| `regionPadding` | `"padded"` | `"padded"` writes a blank line inside a region, below `#region` and above `#endregion`. `"tight"` writes only the ones outside it. |

The second example above runs with `"tight"`, and the rule leaves a blank line inside a region as written under either value.

## C# counterpart

[ZA0401 - Separate a region marker](../../csharp/rules/ZA0401-Separate-a-region-marker.md),
whose padding setting is [`stanza_region_padding`](../../csharp/options/stanza_region_padding.md).
C# also has [ZA0404](../../csharp/rules/ZA0404-Remove-directive-block-padding.md), which removes the blank lines inside a `tight` region.
No JS rule does: [`remove-suppression-block-padding`](remove-suppression-block-padding.md) removes them inside a suppression block only.

## Python counterpart

[ZA3401 - separate-region-markers](../../python/rules/ZA3401-separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.

## Rust counterpart

[`separate-region-markers`](../../rust/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.

## Lua counterpart

[`separate-region-markers`](../../lua/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.
