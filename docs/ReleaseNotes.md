# DirtTown Toolkit v0.5.0

Create a site from a grayscale heightmap, inspect deposits in cross-section and add objectives in the same project. For an existing site, edit missions or optimize its TOML separately.

## Download and run

1. Download **DirtTownToolkit-0.5.0-win-x64.zip** below. The source archives are for developers.
2. Install the [Windows x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and extract the complete ZIP.
3. Run **DirtTown.Toolkit.App.exe**. Press **F1** for the guide or open **examples/demo/demo.json** to try a small map.

The Windows build is unsigned. To verify the download, compare the output of `Get-FileHash .\DirtTownToolkit-0.5.0-win-x64.zip -Algorithm SHA256` with the attached SHA256SUMS.txt.

## Included

- Map Generator with 2D and 3D previews, depth slices, geological cross-sections and stamp diagnostics.
- Material Editor with a 16-slot site palette and mod export.
- Mission Editor with 23 task types and support for existing site files.
- Map Optimizer for compatible paint and sculpt strokes.
- Command-line tools, five-minute project recovery and an offline reference.

## Compatibility

Disc mode works without game assets. Hybrid users should keep their local calibration or texture catalog. Custom materials require [Dirt Town Mod Loader](https://github.com/veilednet/DirtTownModLoader) and a separate material mod. Close the site in the game editor and back up the complete site folder before changing a map.

This is an unofficial community tool by Qsage, released under MIT.
