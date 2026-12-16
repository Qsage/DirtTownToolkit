# Changelog

## 0.5.0 · 2026-12-16

First combined release of the four Windows workspaces.

- Map Generator exports terrain, geology, material masks, spawns and project missions. The preview includes cross-sections, depth slices and brush diagnostics.
- Material Editor exports custom definitions as a separate Dirt Town Mod Loader package and checks the site palette.
- Mission Editor supports 23 objective kinds, a project color preview and standalone site editing.
- Map Optimizer checks the expanded operation sequence before writing a new file.
- Project edits stay in memory between workspaces. A five-minute recovery timer protects pending project changes.
- Help opens the offline guide with F1. The Windows package includes a launcher, command-line tools and a sample project.

### Upgrading from the beta

Keep your previous local calibration folder if you use Hybrid. Select its `catalog.json` under **Brush Settings** or use **Disc fallback**. Both GUI and CLI can now run fallback with a missing texture catalog. The public package excludes game-derived brush files.

Back up projects and sites before upgrading. Existing Toolkit JSON schema version 1 is retained.
