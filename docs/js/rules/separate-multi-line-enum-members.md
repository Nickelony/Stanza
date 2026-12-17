# separate-multi-line-enum-members

**Level: stanza.**
Adds a blank line between neighboring enum members when either spans more than one line.

```ts
// Before
enum Flag {
	Read = 1,
	Write = 2,
	Both = Read |
		Write,
}

// After
enum Flag {
	Read = 1,
	Write = 2,

	Both = Read |
		Write,
}
```

- A member spans several lines when its initializer wraps, even if its name stands alone on the first line.
- A comment directly above the enum member moves with it, so the blank line goes above the comment.
- The rule leaves enum members that share a line as written.
- [`keep-single-line-enum-members-together`](keep-single-line-enum-members-together.md) removes the blank line between two single-line enum members.

## C# counterpart

None. C# has no list rule for enum members.

## Rust counterpart

[`separate-multi-line-fields-and-variants`](../../rust/rules/separate-multi-line-fields-and-variants.md).
