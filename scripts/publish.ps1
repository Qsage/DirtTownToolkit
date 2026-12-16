#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
$stage = $null
try {
    $version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].Version
    $root = Join-Path (Get-Location) 'dist'
    $zip = Join-Path $root "DirtTownToolkit-$version-win-x64.zip"
    $wiki = Join-Path $root "DirtTownToolkit-$version-wiki.zip"
    $checksums = Join-Path $root 'SHA256SUMS.txt'
    foreach ($file in @($zip,$wiki,$checksums)) {
        if (Test-Path $file) { throw "Move the existing output before publishing again: $file" }
    }
    & "$PSScriptRoot/docs.ps1"
    & "$PSScriptRoot/check.ps1"
    $stage = Join-Path $root ([guid]::NewGuid().ToString('N'))
    $app = Join-Path $stage 'app'
    $cli = Join-Path $app 'cli'
    dotnet publish src/DirtTown.Toolkit.App -c Release -r win-x64 --self-contained false -p:UseAppHost=true -p:DebugType=none -m:1 -p:UseSharedCompilation=false -o $app
    if ($LASTEXITCODE -ne 0) { throw 'GUI publish failed' }
    dotnet publish src/DirtTown.Cli -c Release --no-self-contained -p:DebugType=none -m:1 -p:UseSharedCompilation=false -o $cli
    if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed' }
    Copy-Item LICENSE,CHANGELOG.md -Destination $app
    New-Item -ItemType Directory -Path "$app/docs" | Out-Null
    Copy-Item docs/ThirdPartyNotices.md,docs/LICENSE-*.txt -Destination "$app/docs"
    New-Item -ItemType Directory -Path "$app/examples/demo" -Force | Out-Null
    Copy-Item examples/demo/demo.json,examples/demo/heightmap.png,examples/demo/mask.png -Destination "$app/examples/demo"
    foreach ($file in @('DirtTown.Toolkit.App.exe','mission-materials.toml','Guide.html','cli/DirtTown.Cli.dll','docs/LICENSE-Tomlyn.txt','docs/LICENSE-DotNet.txt')) {
        if (!(Test-Path "$app/$file" -PathType Leaf)) { throw "Missing $file" }
    }
    if (Get-ChildItem $app -Recurse | Where-Object { $_.Name -in @('BrushLibrary','brushes.toml','materials.toml','data.pack') }) {
        throw 'Private game files detected in the release'
    }
    $tool = "$cli/DirtTown.Cli.dll"
    $sample = "$app/examples/demo/demo.json"
    dotnet $tool validate --project $sample
    if ($LASTEXITCODE -ne 0) { throw 'Demo validation failed' }
    $output = dotnet $tool generate --project $sample --output "$stage/test"
    if ($LASTEXITCODE -ne 0) { throw 'Demo generation failed' }
    $result = $output | ConvertFrom-Json
    if ($result.Stamps -le 0 -or $result.Reports.Count -ne 3 -or ($result.Reports | Where-Object { $_.Target -ne $_.Covered -or $_.Spill -ne 0 })) { throw 'Demo coverage failed' }
    $report = dotnet $tool optimize --source $result.TomlPath --output "$stage/test/optimized.toml" --rename
    if ($LASTEXITCODE -ne 0 -or ($report | ConvertFrom-Json).Points -ne $result.Stamps) { throw 'Demo optimization failed' }
    Write-Host "Demo passed with $($result.Stamps) stamps in $($result.Batches) batches."
    [IO.Compression.ZipFile]::CreateFromDirectory($app, $zip)
    [IO.Compression.ZipFile]::CreateFromDirectory("$root/wiki", $wiki)
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($zip))" | Set-Content $checksums -Encoding ascii
    Get-Content $checksums
} finally {
    if ($stage -and (Test-Path $stage)) { Remove-Item -LiteralPath $stage -Recurse -Force }
    Pop-Location
}
