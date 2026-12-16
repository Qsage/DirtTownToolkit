# Brushes and geology

## Work from the surface down

**Base Layers** builds the ground from bottom to top. **Geology** describes deposits from shallow to deep. For example, enter sand with a constant thickness of 1 m followed by quartz gravel with a constant thickness of 2 m. The lower boundaries are 1 m and 3 m. Toolkit paints the 3 m target first and restores the shallow metre with sand.

| Depth mode | Meaning of the input | Example |
| --- | --- | --- |
| `constant` | Add **High** to the previous depth | Add 2 m beneath 1 m of sand |
| `thickness_map` | Add the local thickness sampled between Low and High | A lens that tapers from 3 m to zero |
| `depth_map` | Set the cumulative depth below the surface | End a deposit 8 m below ground |
| `boundary` | Subtract the sampled boundary elevation from the local surface elevation | A 95 m boundary under a 100 m surface gives 5 m depth |
| `bedrock` | Extend to the bottom of the column | Use only as the deepest enabled layer |

**Crossing geological boundaries** means a deeper layer ends above the previous boundary at some location. Inspect **Geology depth slice** and **Geology cross-section**. For a variable thickness added beneath an existing deposit, choose `thickness_map`. An absolute `depth_map` must account for every shallower layer.

## Reduce noise before increasing the budget

On a `thickness_map` layer, compare **Geology raw thickness** with **Geology thickness**. Raise the intensity threshold to reject faint background values. Smoothing reduces local depth changes. Minimum connected area removes isolated patches, and minimum thickness clears thin remnants. Set a filter to zero to disable it. Start with **Apply to layer** before applying a preset to all enabled thickness maps.

Under **Brush Settings**, the generation preset changes a different set of controls.

| Preset | Sample spacing | Depth step | Min–max radius | Finite levels | Allowed underfill |
| --- | --- | --- | --- | --- | --- |
| High detail | 0.25 m | 0.25 m | 0.5–20 m | No preset cap | 0 m |
| Balanced | 0.5 m | 0.25 m | 1–20 m | 8 | 0.1 m |
| Complex / noisy | 0.5 m | 0.5 m | 1–20 m | 12 | 0.1 m |
| Fast | 1 m | 0.5 m | 2–20 m | 8 | 0.2 m |

The sample step sets the horizontal calculation grid. Zero follows the automatic surface grid. The depth step rounds vertical targets and may increase to meet the level cap. Underfill applies only to already painted cells with finite targets. Check **Geology depth error (m)** after analysis. The exported game cell size stays at 0.25 m.

## Choose a brush source

- **Disc** is the simplest starting point. Set **Brush engine** to `legacy`, **Surface strategy** to `disc` and clear **Hybrid geology**. No extra files are required.
- **Legacy Hybrid** uses a calibrated `catalog.json`. If you have a local calibration from an earlier version, select the JSON in **Calibrated catalog.json (legacy Hybrid)**. Keep its `masks` subfolder intact. A blank path also checks `BrushLibrary/catalog.json` beside the running program.
- **Texture Hybrid** uses a local `brushes.toml` and its square grayscale PNGs. Select `texture` and point **Original brushes.toml** to that file. This model is experimental. Test falloff and taper on a small map first.

Choose `hybrid` for surface paint or enable **Hybrid geology** separately. The generation presets request Hybrid geology. Without a local catalog you can apply the remaining preset settings with that option off.

**Use Disc fallback** temporarily bypasses Hybrid, texture placement and Radius First. It applies to validation, brush analysis and generation. It leaves your saved brush choices intact. To keep the change across sessions, edit the project settings directly.

## Understand the counters

**Stamps** count individual brush placements across the map. **Batches** count recipe rows that hold multiple compatible placements. A larger batch can reduce the TOML file size while leaving the stamp count unchanged.

When you reach the stamp budget, check which material and depth pass consumed it. Try removing isolated features, increasing the depth step or using **Radius First** for a broad deposit. Recheck narrow features after every change. Use [Map Optimizer](Map-Optimizer.md) to reduce rows in an existing file.
