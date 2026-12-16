$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet build DirtTownToolkit.slnx -c Release -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
    $checks = @(Get-ChildItem tests -Recurse -Filter '*.Checks.csproj' | Sort-Object Name)
    if ($checks.Count -lt 7) { throw 'Expected at least seven check projects' }
    foreach ($project in $checks) {
        $dll = Join-Path $project.DirectoryName "bin/Release/net10.0/$($project.BaseName).dll"
        dotnet $dll
        if ($LASTEXITCODE -ne 0) { throw "Checks failed in $($project.Name)" }
    }
    Write-Host "All $($checks.Count) check projects passed."
} finally {
    Pop-Location
}
