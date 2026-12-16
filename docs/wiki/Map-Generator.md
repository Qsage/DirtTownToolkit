# Map Generator

## Prepare a heightmap

Export a **non-interlaced grayscale PNG** at 8 or 16 bits per channel. Prefer 16-bit for slopes. Remove the alpha channel from the heightmap. A gray-looking RGB image still has three channels. Convert it to grayscale before exporting. Keep height and mask images aligned to the same crop.

Choose **New project** and work down the Project panel.

| Section | What to set |
| --- | --- |
| General | Name, world size, settling and spawn positions |
| Heightmap | Source image, elevation range, rotation and flips |
| Base Layers | Ground stack from bottom to top |
| Geology | Deposits from shallow to deep |
| Material Masks | Surface paint in priority order |
| Brush Settings | Placement method, sample spacing and stamp budget |

## Choose the world scale

Use lowercase ASCII letters, digits and underscores, for example `north_quarry`. Avoid reserved Windows device names. The image resolution and world size are separate controls.

| Side length | Cells along one side | Cell size |
| --- | --- | --- |
| 128 m | 512 | 0.25 m |
| 256 m | 1,024 | 0.25 m |
| 512 m | 2,048 | 0.25 m |
| 1,024 m | 4,096 | 0.25 m |

Set **Minimum height** and **Maximum height** to the elevations represented by black and white. A midpoint intensity with limits 40 m and 240 m maps to approximately 140 m. Rotation and flips apply to the associated masks too.

Spawn X and Z are fractions of the map side. On a 1,024 m site, X = 0.25 and Z = 0.5 place the spawn at 256 m, 512 m. Yaw uses degrees. Leave settling off during early tests if the game spends too long loading the map.

## Build the ground

Start with at least one base layer. A simple stack is rock at the bottom with dirt above. Enter positive thickness and density. Moisture ranges from 0 to 1. Add [geology](Brushes-and-Geology.md) if you want excavatable deposits.

In **Material Masks**, add a grayscale PNG, choose a material and set the threshold. At 0.5, pixels at or above half intensity qualify before filtering. Use `paint`, `gray`, `precise` and `any` for the kind, source, distribution and curve. Set both elevation bounds together or leave both blank. Use slope in degrees to exclude steep or flat ground.

The last enabled matching mask wins. For a gravel road crossing a grass-colored dirt mask, place the gravel mask later in the list. **Taper** allows edge falloff. **Paint to bedrock** fills the ground column instead of using a fixed paint depth.

## Inspect and export

Click **Refresh preview** after changing inputs. In 3D, drag with the left mouse button to orbit and the right or middle button to pan. Scroll to zoom. In 2D, drag to pan.

The first preview shows raw surface masks. Run **Analyze brushes** to check the placement result after priority and terrain filters. Red marks missing coverage or depth. Cyan marks spill. The preview is sampled, so review critical boundaries in the game too.

Use **Validate** to find missing images, unsupported active options and material dependencies. Then choose an output parent and press **Generate**. Toolkit writes a new site folder and refuses to replace an existing one. See [Troubleshooting](Troubleshooting.md) if generation stops.
