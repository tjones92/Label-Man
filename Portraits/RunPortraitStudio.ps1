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
New-Item -ItemType Directory -Force -Path (Join-Path $studio 'Portraits/Paint'), (Join-Path $studio 'Art/Characters') | Out-Null

# Drop copies of files that have since been renamed or removed here.
foreach ($folder in 'Portraits', 'Portraits/Paint') {
    $origin = Join-Path $repo $folder
    Get-ChildItem -LiteralPath (Join-Path $studio $folder) -File |
        Where-Object { -not (Test-Path -LiteralPath (Join-Path $origin $_.Name)) } |
        Remove-Item
}

Get-ChildItem -LiteralPath $PSScriptRoot -File |
    Where-Object { $_.Extension -in '.gd', '.gdshader', '.gdshaderinc', '.tscn', '.uid' } |
    Copy-Item -Destination (Join-Path $studio 'Portraits') -Force
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Paint') -File |
    Copy-Item -Destination (Join-Path $studio 'Portraits/Paint') -Force
Get-ChildItem -LiteralPath $assets -File -Filter 'defaultmale.glb*' |
    Copy-Item -Destination (Join-Path $studio 'Art/Characters') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'standalone.godot.txt') -Destination (Join-Path $studio 'project.godot') -Force

& $Godot --headless --path $studio --import
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $Godot --path $studio @GodotArguments
exit $LASTEXITCODE
