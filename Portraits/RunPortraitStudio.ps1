param(
    [string]$Godot,
    [string[]]$GodotArguments = @()
)

$ErrorActionPreference = 'Stop'
if (-not $Godot) {
    $Godot = Get-Command godot, godot4 -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty Source
}
if (-not $Godot) {
    $downloads = Join-Path $env:USERPROFILE 'Downloads'
    $Godot = Get-ChildItem -LiteralPath $downloads -Recurse -File -Filter 'Godot_v4*_console.exe' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Godot) {
    throw 'Godot 4.7 is required. Pass the path to its console executable with -Godot.'
}

$repo = Split-Path -Parent $PSScriptRoot
$studio = Join-Path $repo 'tmp/portrait-studio'
$assets = Join-Path $repo 'Art/Characters'
New-Item -ItemType Directory -Force -Path (Join-Path $studio 'Portraits'), (Join-Path $studio 'Art/Characters') | Out-Null

Get-ChildItem -LiteralPath $PSScriptRoot -File |
    Where-Object { $_.Extension -in '.gd', '.gdshader', '.tscn', '.uid', '.png', '.import' } |
    Copy-Item -Destination (Join-Path $studio 'Portraits') -Force
Get-ChildItem -LiteralPath $assets -File |
    Where-Object { $_.Name -like 'defaultmale.glb*' -or $_.Name -like 'rnr *.glb*' } |
    Copy-Item -Destination (Join-Path $studio 'Art/Characters') -Force
Get-ChildItem -LiteralPath $assets -Directory |
    Where-Object { $_.Name -like 'young_*_male' -or $_.Name -like 'old_*_male' } |
    Copy-Item -Destination (Join-Path $studio 'Art/Characters') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'standalone.godot.txt') -Destination (Join-Path $studio 'project.godot') -Force

& $Godot --headless --path $studio --import
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $Godot --path $studio @GodotArguments
exit $LASTEXITCODE
