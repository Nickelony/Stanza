# stanza_region_padding

Controls whether [`ZA0401`](../rules/ZA0401-Separate-a-region-marker.md) also writes a blank line inside a region, below `#region` and above `#endregion`.
Default: `padded`.
Read by [`ZA0401`](../rules/ZA0401-Separate-a-region-marker.md), and by [`ZA0404`](../rules/ZA0404-Remove-directive-block-padding.md), which removes the blank lines inside a `tight` region.

| Value         | Effect                                                                      |
| ------------- | --------------------------------------------------------------------------- |
| `padded`      | a blank line stands on each side of `#region` and of `#endregion`           |
| `tight`       | a blank line stands above `#region` and below `#endregion`, and none inside |
| anything else | as `padded`                                                                 |

```csharp
// Before
private int _total;
#region Fields
private int _count;
#endregion
private int _sum;

// After
private int _total;

#region Fields

private int _count;

#endregion

private int _sum;

// After with tight
private int _total;

#region Fields
private int _count;
#endregion

private int _sum;
```

- `tight` leaves the blank lines inside a region to [`ZA0404`](../rules/ZA0404-Remove-directive-block-padding.md), which removes them where it is on.
- The exceptions of [`ZA0401`](../rules/ZA0401-Separate-a-region-marker.md), such as a brace, a switch label or another directive beside a marker, apply to both values.
- [`stanza_conditional_block_padding`](stanza_conditional_block_padding.md) and [`stanza_suppression_block_padding`](stanza_suppression_block_padding.md) choose the same for the other directive blocks.
- CSharpier keeps a blank line inside a region as written, so both values survive it.
