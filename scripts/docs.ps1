#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].Version
    $pages = @('Home','Getting-Started','Map-Generator','Brushes-and-Geology','Material-Editor','Mission-Editor','Task-Reference','Map-Optimizer','Command-Line','Troubleshooting')
    $wiki = Join-Path (Get-Location) 'dist/wiki'
    New-Item -ItemType Directory -Path $wiki -Force | Out-Null
    if (Get-ChildItem $wiki -Force | Where-Object { $_.Name -notin @($pages.ForEach({ "$_.md" })) + @('_Sidebar.md') }) { throw 'Unexpected content in dist/wiki. Move the folder before rebuilding.' }
    $nav = @()
    $chapters = @()
    $sidebar = @('**DirtTown Toolkit**','')
    foreach ($page in $pages) {
        $md = (Get-Content "docs/wiki/$page.md" -Raw -Encoding utf8).Replace("`r`n","`n")
        $title = ($md -split "`n")[0].Substring(2)
        if ($page -eq 'Home') { $title = 'Overview' }
        $sidebar += "- [[$title|$page]]"
        $nav += "<a href='#$page'>$title</a>"
        $body = (ConvertFrom-Markdown -InputObject $md).Html
        foreach ($target in $pages) {
            $body = $body.Replace("href=`"$target.md`"", "href=`"#$target`"")
            $md = $md.Replace("]($target.md)","]($target)")
        }
        if ($md -match '\]\([^)]+\.md\)') { throw "Unresolved internal link in $page" }
        $body = $body -replace ' id="[^"]+"',''
        $chapters += "<article id='$page'>$body</article>"
        Set-Content "$wiki/$page.md" -Value $md.TrimEnd() -Encoding utf8NoBOM
    }
    Set-Content "$wiki/_Sidebar.md" -Value $sidebar -Encoding utf8NoBOM
    $icon = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path docs/assets/toolkit.png).Path))
    $html = (Get-Content scripts/guide-template.html -Raw -Encoding utf8).Replace('{{ICON}}',$icon).Replace('{{VERSION}}',$version).Replace('{{NAV}}',($nav -join "`n")).Replace('{{CONTENT}}',($chapters -join "`n"))
    [IO.File]::WriteAllText((Join-Path (Get-Location) 'docs/Guide.html'),$html.Replace("`r`n","`n"))
} finally {
    Pop-Location
}
