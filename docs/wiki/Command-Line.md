# Command line

The Windows ZIP includes the console program in `cli`. Open PowerShell in the extracted Toolkit directory. The .NET 10 Desktop Runtime also supplies the runtime for these commands.

## Check the demo

```powershell
$cli = ".\cli\DirtTown.Cli.dll"
dotnet $cli validate --project .\examples\demo\demo.json
```

Validation checks project structure, active input files, PNG headers, brush catalogs and material dependencies. Generation performs full PNG decoding. A warning about an external material calls for an in-game check.

## Generate a site

```powershell
dotnet $cli generate --project .\examples\demo\demo.json --output .\export
```

The result is `export\toolkit_demo\toolkit_demo.toml` and its heightmap. Use a new parent directory for another run. To bypass Hybrid, texture brushes and Radius First, append `--disc-fallback` to both validation and generation.

## Optimize an existing TOML

```powershell
$site = ".\export\toolkit_demo"
dotnet $cli optimize --source "$site\toolkit_demo.toml" --output "$site\demo_opt.toml" --batch 1024 --rename
```

Omit `--rename` to keep the internal map name. Add `--no-sculpt` to restrict batching to paint. The destination must be a new file in an existing folder.

## Run from source

```powershell
dotnet run --project src/DirtTown.Cli -c Release -- validate --project examples/demo/demo.json
```

For **generate** and **optimize**, the CLI writes the JSON result to standard output and progress to standard error. To keep a report, append `> report.json` in PowerShell. Check `$LASTEXITCODE` before using the result. Exit code 0 means success, 1 means an error and 2 means cancellation. Use Ctrl+C to request cancellation.
