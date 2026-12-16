# Troubleshooting and recovery

## Recover an interrupted session

1. Open **File → Open recovery folder**. The location is `%LOCALAPPDATA%\DirtTownToolkit\Recovery`.
2. Copy the most recent relevant `.toolkit.json` to a safe location. Use **Open project** and check its source paths, mission list and materials.
3. Use **Save as** to give the recovered project a permanent location. Validate before exporting.

Every five minutes Toolkit attempts a recovery copy for a changed project when it can commit the current fields. A busy operation or invalid edit can delay it. Saving normally or choosing **Don't save** clears that session's recovery copy. Standalone site edits use their own save and backup workflow.

A normal overwrite of a native Toolkit project retains the preceding version as `.bak`. To restore it, close the project, keep the current file separately and copy the backup to a new JSON filename in the original folder.

## Diagnose a problem

| Symptom | What to check |
| --- | --- |
| Windows requests a runtime | Install **.NET 10 Desktop Runtime x64**. Extract all files from the win-x64 ZIP before launching. |
| A panel is too narrow | Use **Settings → Reset panel sizes** and check **Interface scale**. |
| The heightmap looks gray but fails validation | Convert to non-interlaced 8-bit or 16-bit grayscale PNG with one channel. Remove indexed color, alpha and transparency. |
| Masks no longer line up | Check the source crop, rotation and X/Z flips. Refresh the preview and run Analyze brushes. |
| Destination already exists | Choose a new parent for generation or a new TOML filename for optimization. |
| Hybrid cannot find a catalog | Select the local JSON or TOML and keep the referenced PNGs alongside it. Try **Use Disc fallback**. |
| Crossing geological boundaries | Inspect depth slices. Confirm that the deeper boundary never passes above the shallower one. |
| Too many stamps | Remove small disconnected regions or increase the depth step. Batch size changes row count only. |
| Palette exceeds 16 | Free optional slots. Check terrain IDs and the materials referenced by `fines`. |
| The game cannot find a material | Compare the site palette with the material ID in the mod, verify the loader and remove duplicate mod installations. |
| Mission preview is blank | For a site, check the matching `.preview.jpg`. For a project, check the heightmap and refresh the map preview. |
| Mission save is rejected | Check for an external edit, an empty mission, a changed task kind or a task moved between existing missions. |

## Report a reproducible issue

Include the version from **Help → About Toolkit**, Windows and game versions, the workspace, steps, expected result and actual result. Copy relevant lines with **Copy log**. Replace personal paths and use a minimal synthetic project where possible. Leave game files, proprietary maps and private recovery copies out of public reports.
