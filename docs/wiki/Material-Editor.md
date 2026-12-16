# Material Editor

A material definition tells the game how a material behaves. The site palette lists the material IDs a map can use. A custom ore needs both a definition in a mod and a reference on the map.

## Create a material

1. Open your map project and switch to **Material Editor**.
2. Use **Load base TOML** to read your own local material registry. Select a similar material and click **Duplicate**, or use **+ New** to start with a blank definition.
3. Assign a unique ID such as `quarry_gold`. Keep this exact spelling in the palette, layers, masks and mission objectives.
4. Adjust the colors and inspect **Surface**, **Pile** and **Sphere**. Drag with the left mouse button to orbit. Release to render at full quality. Lighting and appearance are approximations.
5. Save the project with **Ctrl+S**. To reuse an existing material, **Import custom** accepts custom TOML, a compatible patch or a mod ZIP containing one manifest.

## Fit the site palette

Toolkit reserves ten of the sixteen slots in an explicit palette. The locked slots reflect the tested working set used by this editor. Six slots remain for other stock or custom IDs.

```toml
[site]
materials = [
    "sand", "gravel", "asphalt", "ice", "snow", "rock",
    "roadmix", "concrete", "topsoil", "dirt",
    "quartz", "quartz_gravel", "quarry_gold"
]
```

This example uses 13 slots. When editing a TOML manually, replace the materials array inside the existing `[site]` table. Keep its other fields.

- Choose **Add / remove** to toggle the selected material. **Clear optional** keeps the ten protected IDs. **Default set** can fill optional slots again.
- Check **Apply this palette to generated maps** to write the array on export. **Copy site palette** puts the array on the clipboard.
- Include every material used by active layers, geology and masks. Watch for `fines` references to other materials. An overflow blocks export until you free enough slots. Toolkit keeps optional entries visible so you can decide which ones to remove.

## Export the mod separately

Click **Export mod…**, provide a unique mod ID, a display name and a version, then choose **ZIP package** or **Mod folder**. A mod ID such as `quarry_materials` identifies the package and can contain several material definitions.

The ZIP contains `mods/quarry_materials/mod.toml` and `README.txt`. Its manifest appends custom definitions to `materials/materials.toml` through `[[site_edit]]`. The base registry stays local.

Install [Dirt Town Mod Loader](https://github.com/veilednet/DirtTownModLoader) and follow the package instructions. Install one copy of the mod, either the ZIP or the extracted mod directory. Restart the game and test a small patch before using the material across a large map. If it is missing, compare the registered ID with the exported palette and check the loader log.

Next, [paint a mask](Map-Generator.md) with the new ID or [use it in an objective](Mission-Editor.md).
