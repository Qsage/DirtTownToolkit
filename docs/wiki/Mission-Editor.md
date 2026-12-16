# Mission Editor

## Choose the save target

| Entry point | Map background | Where Save writes |
| --- | --- | --- |
| Open a JSON project, then **Mission Editor** | Top-down material colors from Map Generator | Shared project JSON |
| **Open site missions** and select an existing TOML | Matching preview JPG beside the TOML | Standalone site TOML |
| **File → Import missions into project** | Current project terrain | Replaces supported mission rows after confirmation |

Project import leaves terrain and external dependencies behind. Check the coordinates when the two maps differ in size. To work with a finished site, first close it in the game editor and make a copy of its whole directory.

For `north_quarry.toml`, keep `north_quarry.preview.jpg` beside the map. The editor also checks variants of the internal site name. A 1280 × 720 preview uses its center square. Missing previews still allow geometry editing. Coordinates increase rightward along X and downward along Z.

## Build a delivery objective

1. Click **+ New Mission**. Give it a title and a brief, then click **+ New Task** and select `fill`.
2. Choose a material present on the site, for example `quartz_gravel`. Enter **55** for tonnes and **35000** for payment.
3. Use **Move** to position the rectangle over the delivery area. Use **Resize** to adjust the footprint. Leave enough room to approach and tip.
4. In **Progress text (sheet)** enter `Delivered quartz gravel: {}`. The braces mark the position of the progress value. Use **Completion text (bill)** for the message shown on completion.
5. Save. For a JSON project, return to **Map Generator** and generate the site. Test the objective with a small delivery before sharing.

For a `level` task, a share of **95** in the interface is written as `0.95` in the TOML. Fields such as tolerance accept both `.15` and `0.15`. See the [complete task reference](Task-Reference.md).

## Work in the viewport

| Control | Action |
| --- | --- |
| Q / W / E / R | Select, move, rotate or resize |
| F / double-click a task in the tree | Fit the whole map / frame one task |
| Mouse wheel / left drag on empty space | Zoom / pan |
| Shift during a transform | Snap to configured increments |
| F2 / Ctrl+D in the tree | Rename / duplicate a supported item |
| Delete / Esc | Delete the selection / cancel the current transform |
| Ctrl+Z / Ctrl+Y | Undo / redo |

Global tasks have no editable footprint. Adjust the grid, labels and snapping under **Settings → Mission editor settings**.

## Road guidance and sales

Select a mission, activate **Road** with **T**, then click two distinct points inside the map. The guidance stores `from`, `to`, `width`, `window`, `from_reach` and `to_reach`. Select the road node to edit its handles. Removing guidance leaves the mission intact.

The Road tool creates mission guidance only. Draw physical roads in the game editor. A `sold` task tracks sales. It does not create an automatic feeder and truck route. Automated loadouts, parking polygons and rail construction are outside this release.

## Save an existing site safely

The writer checks the edited recipe by reloading it. If the site changed in another program, reload the latest copy before continuing. Keep **Save as** destinations in the same folder as the original map. A changed site gets a backup during normal in-place saving.

Keep at least one task in each retained mission. Existing mission reordering, transfers of existing tasks between missions and changes to an existing task kind can be rejected. For a new objective kind, add a replacement task first. Some structural edits reset undo history after saving.
