<p align="center">
  <img src="docs/assets/toolkit.png" width="96" height="96" alt="">
</p>
<p align="center">
  <a href="https://www.virustotal.com/gui/file/482f0a712ffeda4bee0658c9e2d56b57b820754c16663fc330ddb1ee0f23dd98">
    <img src="https://img.shields.io/badge/VirusTotal-0%2F66-brightgreen?style=flat-square&logo=virustotal&logoColor=white" alt="VirusTotal: 0/66">
  </a>
</p>

<h1 align="center">DirtTown Toolkit</h1>
<p align="center"><strong>Build a Dirt Town site from a heightmap, paint its materials and give players a job to do.</strong></p>
<p align="center">
  <a href="https://github.com/Qsage/DirtTownToolkit/releases/latest"><strong>Download for Windows x64</strong></a> &nbsp; · &nbsp;
  <a href="docs/wiki/Getting-Started.md">Quick start</a> &nbsp; · &nbsp;
  <a href="docs/wiki/Home.md">User guide</a> &nbsp; · &nbsp;
  <a href="CHANGELOG.md">Changelog</a>
</p>

DirtTown Toolkit is an unofficial desktop editor for **Dirt Town**. Start with a grayscale heightmap from Gaea, QGIS or another terrain tool. Keep your source images, adjust the layer stack and check the result before exporting a playable site. You can also open an existing map to edit its missions or reduce its TOML size.

## Choose a workspace

| Workspace | What you can do | Output |
| --- | --- | --- |
| [Map Generator](docs/wiki/Map-Generator.md) | Preview terrain in 2D and 3D, inspect geology in cross-section and check brush coverage. | Site TOML + 16-bit heightmap |
| [Material Editor](docs/wiki/Material-Editor.md) | Define a material, preview its surface and pile, and manage the 16-slot site palette. | Dirt Town Mod Loader ZIP or folder |
| [Mission Editor](docs/wiki/Mission-Editor.md) | Place objectives on the map, set rewards and edit 23 task types. | Project missions or an existing site TOML |
| [Map Optimizer](docs/wiki/Map-Optimizer.md) | Combine compatible paint and sculpt strokes while preserving operation order and groups. | A separate, verified TOML file |

## Try the included map

1. Install the **Windows x64 .NET 10 Desktop Runtime** from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Download the **win-x64 ZIP** from [Releases](https://github.com/Qsage/DirtTownToolkit/releases).
2. Extract the whole archive to a writable folder and run **DirtTown.Toolkit.App.exe**.
3. Choose **Open project** and select [examples/demo/demo.json](examples/demo/demo.json). In the preview, switch to **Geology cross-section** to see the sand layer above quartz gravel.
4. Click **Validate**, choose an **Output parent directory** and press **F5**. Open the new `toolkit_demo` folder to find `toolkit_demo.toml` and `heightmap.png`.

Press **F1** for the offline guide. Use **Ctrl+S** to save the editable project separately. Keep its source PNGs alongside the JSON.

> [!IMPORTANT]
> Close the site in the game editor and back up its folder before editing an existing TOML. The game editor can overwrite external changes.

## Before sharing a map

- **Disc** works out of the box. Hybrid placement needs a [local brush catalog](docs/wiki/Brushes-and-Geology.md). Game brushes and calibrated masks are excluded from the release.
- Custom materials require a separate mod and [Dirt Town Mod Loader](https://github.com/veilednet/DirtTownModLoader). Share the material mod alongside your site.
- Mission road guidance describes an objective. Build physical roads, parking areas and railways in the game editor.
- Coverage is an estimate. Check terrain, mission triggers and mod dependencies in the game.

## Build from source

On Windows, install the **.NET 10 SDK** and run `build-and-run.bat`. The first restore downloads dependencies from NuGet.

```powershell
dotnet build DirtTownToolkit.slnx -c Release
dotnet run --project src/DirtTown.Toolkit.App -c Release --no-build
```

See [CLI examples](docs/wiki/Command-Line.md) for automation and the [release guide](docs/ReleaseGuide.md) for tests, packaging and GitHub Wiki export.

## Dirt Town assets

Credit for the original Dirt Town brushes goes to **Skyturns**, the developer of Dirt Town. The brush textures, brush definitions and binary masks derived from those brushes belong to Dirt Town.

Skyturns has given DirtTown Toolkit permission to include the brushes and masks with credit. These assets may be used **only to create maps for Dirt Town**. The Toolkit's [MIT License](LICENSE) covers the code and excludes these assets.

## Feedback and license

For a bug report, include your Toolkit version, game build, steps to reproduce and the relevant lines from **Activity**. Remove private paths and proprietary files. See [Troubleshooting](docs/wiki/Troubleshooting.md) for common fixes.

Toolkit code is available under the [MIT License](LICENSE). See [third-party notices](docs/ThirdPartyNotices.md). This community project is independent of the developers of Dirt Town.

## Windows SmartScreen notice

DirtTown Toolkit is currently distributed without a digital signature. Windows may display an unknown publisher warning when launching the application. The source code, SHA-256 checksums, and VirusTotal scan results are publicly available for verification.
