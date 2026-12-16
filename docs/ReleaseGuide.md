# Release guide

## Build and check

Use the .NET 10 SDK. The desktop UI runs on Windows. The packaging and documentation scripts use PowerShell 7.

```powershell
pwsh -NoProfile -File scripts/check.ps1
pwsh -NoProfile -File scripts/publish.ps1
```

Publishing runs the checks again. Use a clean output directory. The script refuses existing artifacts and creates a framework-dependent Windows x64 ZIP, Wiki files and a SHA-256 checksum for the Windows ZIP in `dist`. The Windows ZIP contains the GUI, CLI, demo, offline guide and notices. No code-signing certificate is used.

## Edit documentation

Edit the pages in `docs/wiki`. Keep internal links relative, for example `[Map Generator](Map-Generator.md)`. To update the bundled offline guide, run the following from the repository root and commit the generated HTML along with the Markdown changes.

```powershell
pwsh -NoProfile -File scripts/docs.ps1
```

The same command exports a GitHub Wiki tree to `dist/wiki`, including Home and the sidebar. The repository documentation works even when GitHub Wiki is disabled.

## Publish manually

1. Set the release version in `Directory.Build.props` and update the changelog. If you use a different owner or repository name, update the release links in README.md.
2. Run the checks and publish script in a fresh checkout. Upload the repository contents, including hidden configuration files. Keep build outputs, local calibration masks, original game assets and user projects out of the repository.
3. Extract the Windows ZIP in a fresh folder on Windows x64. Launch the EXE, open F1, generate the demo, verify the material and mission editors, save and reopen a project, and optimize a copy. Test a site and mod with the target game build.
4. Create a GitHub Release with the matching tag, for example `v0.5.0`. Attach the win-x64 ZIP and SHA256SUMS.txt. GitHub provides source archives automatically.
5. Optionally initialize the repository Wiki by creating its Home page. Clone the separate Wiki repository, copy the generated Markdown files into its root, review the diff and commit. The template below assumes a new Wiki containing only the initial Home page.

```powershell
git clone https://github.com/Qsage/DirtTownToolkit.wiki.git ../DirtTownToolkit.wiki
Copy-Item -Path ./dist/wiki/*.md -Destination ../DirtTownToolkit.wiki/
git -C ../DirtTownToolkit.wiki add -- '*.md'
git -C ../DirtTownToolkit.wiki diff --cached --stat
git -C ../DirtTownToolkit.wiki commit -m "Publish Toolkit user guide"
git -C ../DirtTownToolkit.wiki push
```

GitHub Actions runs the Windows checks for pushes and pull requests. Publishing the release and Wiki remains a manual choice.
