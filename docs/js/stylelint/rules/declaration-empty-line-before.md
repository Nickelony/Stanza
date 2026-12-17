# declaration-empty-line-before

Asks for a blank line above an ordinary declaration that follows a rule, an at-rule or a custom property,
and for none when the declaration opens the block.

```js
'declaration-empty-line-before': ['always', { except: ['first-nested'], ignore: ['after-comment', 'after-declaration', 'inside-single-line-block'] }]
```

```css
/* Before */
.card {
	color: red;
	.title {
		font-weight: bold;
	}
	margin: 0;
}

/* After */
.card {
	color: red;

	.title {
		font-weight: bold;
	}

	margin: 0;
}
```

| Option | Effect |
| --- | --- |
| `always` | An ordinary declaration has a blank line above it. |
| `except: ['first-nested']` | The fix removes a blank line above an ordinary declaration directly after the opening brace. |
| `ignore: ['after-comment']` | A declaration directly below a comment is not judged, so the comment stays attached. |
| `ignore: ['after-declaration']` | The gap between ordinary declarations stays as written. |
| `ignore: ['inside-single-line-block']` | A declaration of a block written on one line is not judged. |

An ordinary declaration takes a blank line even after an at-rule without a block.

```scss
/* Before */
.card {
	@include focus;
	color: red;
}

/* After */
.card {
	@include focus;

	color: red;
}
```

- The rule leaves the gap above a custom property such as `--accent` alone.
  An ordinary declaration below it gets a blank line.
- In a template, a standalone `${...}` is a declaration of its own, in the middle of a block or at its end,
  so it follows a block with a blank line, and the declaration below it stays as written.
- `stylelint-config-standard` removes the blank line between ordinary declarations, and this config leaves it.
- The fix inserts or removes the blank line and never moves a declaration.
- The [Stylelint page](https://stylelint.io/user-guide/rules/declaration-empty-line-before) owns the meaning of each option.
