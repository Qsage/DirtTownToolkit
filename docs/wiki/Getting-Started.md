# Getting started

## Run the Windows build

Install the **.NET 10 Desktop Runtime for Windows x64** from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Extract the entire win-x64 ZIP and launch **DirtTown.Toolkit.App.exe**. Leave the DLLs, `mission-materials.toml` and `Guide.html` beside it. The SDK is only needed for building from source.

## Generate the 128 m demo

1. In **Map Generator**, click **Open project** and browse to `examples/demo/demo.json`. Keep `heightmap.png` and `mask.png` beside it.
2. Switch the preview from **Heightmap** to **Target material**. Toggle **2D view** to inspect the gravel mask from above.
3. Choose **Geology cross-section**. The two constant layers place 1 m of sand over 2 m of quartz gravel. Their lower boundaries are 1 m and 3 m below the surface.
4. Click **Analyze brushes**. Compare **Calculated coverage** and **Errors**. This step uses the generator and may take longer than the initial preview.
5. Click **Validate**. Pick a writable **Output parent directory** without an existing `toolkit_demo` child. Click **Generate** or press **F5**.
6. Click **Open output folder**. Check for `toolkit_demo.toml` and `heightmap.png`. The demo uses a 512 × 512 game grid with 0.25 m cells.

For the standard game installation, copy the complete `toolkit_demo` directory into `%APPDATA%\Dirt Town\4004380\sites\` while the site is closed. The expected location is `sites\toolkit_demo\toolkit_demo.toml`. Avoid nesting a second directory with the same name.

## Save your work

**Ctrl+S** saves the editable JSON. The demo uses the legacy input format, so the first save asks for a new filename. Try `my_quarry.json`, then change **General → Map name** to `my_quarry` before generating a second site. Renaming a project file alone leaves the site name unchanged.

Moving among the project editors keeps changes in memory. **Generate** reads current edits. **Open site missions** starts a standalone TOML session where Save targets that site. The optimizer always takes a separate input and output file.

| Shortcut | Action |
| --- | --- |
| Ctrl+O | Open an input for the current workspace |
| Ctrl+S / Ctrl+Shift+S | Save / Save as |
| F5 | Generate or optimize |
| Esc | Cancel the running operation |
| F1 | Open this guide |

Drag a panel edge to resize it. Use **Settings → Reset panel sizes** or adjust **Interface scale** if a control is hard to reach.

Next, [create a map from your own images](Map-Generator.md) or [add a mission](Mission-Editor.md).
