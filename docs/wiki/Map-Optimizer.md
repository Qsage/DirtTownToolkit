# Map Optimizer

Use the optimizer when a map contains long runs of brush operations. It combines compatible adjacent rows and verifies that expanding the output yields the same sequence of supported operations.

## Optimize a copy

1. Close the site in the game editor. Copy the entire site folder to a working location.
2. Open **Map Optimizer**. Choose the original **Source TOML** and a new **Destination TOML** in an existing folder.
3. Start with **Maximum points per batch** set to 1024. The allowed range is 1–65536.
4. Leave **Optimize sculpt operations** on to include supported sculpt tools. Clear it for a paint-only comparison.
5. Enable **Rename map to destination filename** when you want the internal name to follow the new file. For `north_quarry_opt.toml`, that becomes `north_quarry_opt`.
6. Click **Optimize**. Read the before and after file sizes, paint and sculpt row counts, and point totals. Inspect the copy in game.

Only the TOML is written. Keep the referenced PNGs and other assets with it. If you rename the site, check its folder name and preview JPG too.

## Why some rows stay separate

Suppose a recipe paints gravel twice, then sand, then gravel again. The first two rows may merge if their brush settings and groups match. The sand row keeps the final gravel operation in place. Merging across it could change which material ends up on top.

A change of group, brush, radius, thickness or other relevant parameters starts a new batch. Unknown fields, unsupported tools, comments between strokes and multiline rows also prevent merging. Existing well-batched output, including the demo, may barely change in size.

**Recipe equivalence verified** means the optimizer checked operation order and values. Check game performance and visual results separately. If the generator hits a stamp budget before it writes a file, adjust [brush placement](Brushes-and-Geology.md) first.
