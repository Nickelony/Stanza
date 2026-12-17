# ZA0404 - Remove directive block padding

**Suggestion, off by default.**
Removes the blank lines directly inside the markers of a region, a conditional block or a suppression block whose padding key says `tight`,
below the opening marker and above the closing one.

```csharp
// Before
var options = Load();

#pragma warning disable CS0618

var legacy = options.OldSetting;

#pragma warning restore CS0618

Apply(legacy);

// After
var options = Load();

#pragma warning disable CS0618
var legacy = options.OldSetting;
#pragma warning restore CS0618

Apply(legacy);
```

A conditional block loses the blank lines on both sides of an `#elif` and an `#else` as well:

```csharp
// Before
private int _total;

#if TRACE

private int _trace;

#else

private int _other;

#endif

private int _sum;

// After
private int _total;

#if TRACE
private int _trace;
#else
private int _other;
#endif

private int _sum;
```

A region keeps its inside while its key says `padded`:

```csharp
// Before
#region Fields

private int _count;

#endregion

// After - with tight regions
#region Fields
private int _count;
#endregion
```

- Each kind reads its own key: [`stanza_region_padding`](../options/stanza_region_padding.md),
  [`stanza_conditional_block_padding`](../options/stanza_conditional_block_padding.md) and [`stanza_suppression_block_padding`](../options/stanza_suppression_block_padding.md).
- The separating rules read the same keys, so a kind is padded by [`ZA0401`](ZA0401-Separate-a-region-marker.md),
  [`ZA0402`](ZA0402-Separate-a-conditional-block.md) or [`ZA0403`](ZA0403-Separate-a-suppression-block.md), or tightened by this rule, and no rule contests a gap with another.
- This rule reads only the keys, so it removes the blank lines of a `tight` kind whether or not the separating rule is on.
- The blank lines outside the block stay, because the separating rule owns them.
- A gap that holds a comment, a documentation comment included, stays as written, and so does a gap beside another directive.
- Only a paired block in active code is judged, and a conditional block or a suppression block must stand between units
  as [`ZA0402`](ZA0402-Separate-a-conditional-block.md) and [`ZA0403`](ZA0403-Separate-a-suppression-block.md) require.
  A `disable` with no `restore`, a block inside an argument list and a directive in disabled text keep their gaps.
- An empty region belongs to [`ZA0407`](ZA0407-Remove-empty-regions.md), which removes it with the blank lines around it.
- Every blank line of the gap goes, so [`ZA0051`](ZA0051-Collapse-extra-blank-lines.md) has nothing to cap there.
- CSharpier never writes these blank lines, so the removal agrees with it, as [Working with formatters](../Working-with-formatters.md#layout-that-agrees-with-csharpier) says.
