# name-closing-region-marker

**Level: stanza.**
Copies the whole name of a `--#region` comment, such as `Fields (mutable)`, to its `--#endregion` comment.

```lua
-- Before
--#region Helpers (private)
local function clamp(x) return x end
--#endregion

-- After
--#region Helpers (private)
local function clamp(x) return x end
--#endregion Helpers (private)
```

- An unnamed region is left alone.
- A different name on the `#endregion` is replaced, and the marker keeps its own spelling up to `#endregion`.
- Everything after `#endregion` reads as the name and is replaced, a note such as `-- old` included,
  apart from a trailing comment that opens with `-- stanza:`.
- A trailing `-- stanza:` comment is no part of the name, and a rename keeps it after the new name.
  A trailing `-- stanza: ignore` silences the gap as a comment of its own would,
  while a trailing `-- stanza: ignore-file` or a misspelled one such as `-- stanza: ignor` silences nothing.
- A `-- stanza ignore` comment with no colon reads as part of the name, so a rename replaces it.
- Nested regions pair each `#endregion` with the innermost open `#region`.
- A marker is read as [`separate-region-markers`](separate-region-markers.md) reads it.
- A closing marker of an empty region that [`remove-empty-regions`](remove-empty-regions.md) removes is not renamed.
- A region whose marker stands between the fields of a table, or between a doc comment and its statement, is not renamed,
  as [`separate-region-markers`](separate-region-markers.md) says.
- A `-- stanza: ignore` comment on the closing marker, or among the comments inside the region directly above it, keeps the marker as written.
  Another paired marker ends that run of comments.
- StyLua keeps comments as written, so it keeps the fix.

## C# counterpart

[ZA0405 - Name the closing region directive](../../csharp/rules/ZA0405-Name-the-closing-region-directive.md).

## Python counterpart

[ZA3405 - name-closing-region-marker](../../python/rules/ZA3405-name-closing-region-marker.md).

## JS counterpart

[`name-closing-region-marker`](../../js/rules/name-closing-region-marker.md).

## Rust counterpart

[`name-closing-region-marker`](../../rust/rules/name-closing-region-marker.md).
