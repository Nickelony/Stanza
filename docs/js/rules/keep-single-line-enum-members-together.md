# keep-single-line-enum-members-together

**Level: stanza.**
Removes the blank line between two single-line enum members.

```ts
// Before
enum Flag {
	Read = 1,

	Write = 2,
}

// After
enum Flag {
	Read = 1,
	Write = 2,
}
```

- A member spans several lines when its initializer wraps, even if its name stands alone on the first line.
- A comment in the gap, including a trailing comment, keeps the blank line.
- A multi-line enum member keeps its blank lines.
  [`separate-multi-line-enum-members`](separate-multi-line-enum-members.md) adds them where they are missing.

## C# counterpart

None. C# has no list rule for enum members.
