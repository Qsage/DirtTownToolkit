# DirtTown Toolkit

Choose the workflow that matches what you have on disk. A project JSON holds editable settings and references to source images. A site TOML holds the recipe the game runs.

| I have… | Start here |
| --- | --- |
| A fresh install | [Generate the included demo](Getting-Started.md) |
| A heightmap and masks | [Create a site](Map-Generator.md) |
| Geological layers or a local brush catalog | [Tune depth, coverage and stamp count](Brushes-and-Geology.md) |
| A custom material | [Export a mod and set the site palette](Material-Editor.md) |
| A map that needs objectives | [Add or edit missions](Mission-Editor.md) |
| A mission parameter to look up | [Browse all 23 task kinds](Task-Reference.md) |
| A large TOML recipe | [Optimize an existing map](Map-Optimizer.md) |
| A repeatable build process | [Run the CLI](Command-Line.md) |
| An error or a lost edit | [Troubleshoot and recover a project](Troubleshooting.md) |

## What travels with a map

Keep the JSON, PNG inputs and optional local catalogs in your working folder. Give players the exported site directory and any required material mod. Before publishing, test a copy from a clean location so a file left in your work folder cannot hide a missing dependency.
